# Sabemi TEC — Webhooks de Pagamento

Serviço que recebe webhooks de pagamento de um banco parceiro, garante idempotência,
processa a regra de negócio em background e expõe um painel administrativo para
acompanhar o status dos eventos.

- **Backend**: .NET 8 Web API + EF Core (Migrations) + SQL Server + Swagger/OpenAPI
- **Frontend**: React 19 (Vite)
- **Banco**: SQL Server (via Docker)
- **Arquitetura**: camadas explícitas (Controller → Service → Data) com inversão de
  dependência — ver [Arquitetura e decisões](#arquitetura-e-decisões)
- **Testes**: 27 no total — 18 unitários (regra de negócio isolada) + 9 de
  integração (`WebApplicationFactory`, SQLite in-memory)
- **CI**: GitHub Actions builda e roda todos os testes a cada push/PR
- **Infra**: Docker Compose sobe banco + backend + frontend com um único comando

## Arquitetura

```mermaid
sequenceDiagram
    participant Banco as Banco parceiro
    participant API as POST /webhooks/pagamento
    participant DB as SQL Server
    participant Worker as BackgroundService (fila em memória)
    participant Dash as Dashboard (React)

    Banco->>API: JSON + header X-Api-Key
    API->>API: valida ApiKey e id_transacao/id_contrato
    API->>DB: já existe esse id_transacao?
    alt evento novo
        API->>DB: grava LogEventosBrutos (Pendente)
        API-->>Banco: 202 Accepted (resposta imediata)
        API->>Worker: enfileira evento
        Worker->>Worker: Task.Delay(2s) simulando regra pesada
        Worker->>DB: valida regra de negócio
        Worker->>DB: atualiza StatusProcessamento (Sucesso/Erro)
        Worker->>DB: se sucesso, atualiza StatusContrato
    else evento repetido
        API-->>Banco: 200 OK (idempotente, nada reprocessado)
    end
    Dash->>API: GET /api/pagamentos (polling 5s / refresh manual)
    API-->>Dash: lista com filtros por status e id_contrato
```

## Requisitos do enunciado — status

| Requisito | Status | Onde |
|---|---|---|
| `POST /webhooks/pagamento` recebendo os campos pedidos | ✅ | [`WebhooksController`](backend/SabemiTec.Api/Controllers/WebhooksController.cs) |
| Segurança via header (ApiKey) | ✅ | [`ApiKeyMiddleware`](backend/SabemiTec.Api/Middleware/ApiKeyMiddleware.cs) |
| Idempotência (mesmo `id_transacao` não reprocessa) | ✅ | checagem otimista + índice único + `DbUpdateException` para corrida concorrente |
| Persistência: log bruto + status do contrato | ✅ | tabelas `LogEventosBrutos` e `StatusContrato` |
| Resposta rápida + processamento pesado em background | ✅ | `202 Accepted` imediato, `Task.Delay(2s)` num `BackgroundService` |
| Dashboard com refresh | ✅ | polling de 5s + botão manual |
| Filtro por status e por id do contrato | ✅ | [`FiltrosBar`](frontend/src/components/FiltrosBar.jsx) |
| Alerta visual em evento com erro | ✅ | linha destacada + badge + tooltip com a mensagem |

## Como rodar

### Opção 1 — Docker Compose (recomendado, sobe tudo de uma vez)

```bash
cp .env.example .env
# edite o .env se quiser trocar a senha do SQL Server / ApiKey / portas
docker compose up -d --build
```

Isso sobe três containers: `sqlserver` (porta 1433), `backend` (porta 5080) e
`frontend` (porta 5173, servido via nginx). O backend só inicia depois do SQL
Server responder ao healthcheck; a UI abre em `http://localhost:5173`.

### Opção 2 — Rodando localmente (sem Docker no backend/frontend)

**1. Banco de dados** (ainda via Docker, só o SQL Server):

```bash
docker compose up -d sqlserver
```

**2. Backend**:

```bash
cd backend/SabemiTec.Api
dotnet restore
dotnet build
dotnet run
```

A API sobe em `http://localhost:5080`. No primeiro start, aplica as EF Core
Migrations automaticamente (`Database.Migrate()` — ver pasta `Migrations/`). Usa os
defaults de `appsettings.json` (senha e ApiKey de desenvolvimento local, iguais aos
do `.env.example`) — troque-os antes de qualquer uso real.

**3. Frontend**:

```bash
cd frontend
cp .env.example .env
npm install
npm run dev
```

Abre em `http://localhost:5173`.

## Documentação interativa da API (Swagger)

Com o backend rodando, acesse `http://localhost:5080/swagger`. Lá dá para
inspecionar os três endpoints, ver o schema dos DTOs e disparar requisições
autenticadas direto pela UI (botão "Authorize", cole a ApiKey).

## Testes automatizados

```bash
cd backend
dotnet test          # roda os dois projetos (unitários + integração), 27 testes
```

**Unitários** (`SabemiTec.Api.UnitTests`, 18 testes) — sem HTTP, sem banco, sem DI:
testam `RegraNegocioPagamentoValidator` isolada (limites de valor, `id_contrato`
vazio, data no futuro e sua tolerância de 1 dia, os 6 status reconhecidos
case-insensitive, status desconhecido). Rodam em ~200ms.

**Integração** (`SabemiTec.Api.Tests`, 9 testes) — sobe a API inteira em memória
(`WebApplicationFactory`) trocando o EF Core para SQLite in-memory (para não
depender de Docker/SQL Server disponível). Cobrem:

- **Idempotência**: reenvio do mesmo `id_transacao` não gera novo registro; 10
  requisições concorrentes com o mesmo `id_transacao` também resultam em exatamente
  um registro (exercita o índice único do banco, não só a checagem otimista).
- **Segurança**: 401 sem `X-Api-Key`, 401 com chave errada, 202 com chave certa;
  endpoints do dashboard não exigem a chave.
- **Regra de negócio em background**: pagamento válido processa com sucesso e
  atualiza `StatusContrato`; valor inválido e status de banco desconhecido são
  marcados como `Erro` com a mensagem certa — usando polling (não `Task.Delay`
  fixo) para aguardar o processamento assíncrono de forma não frágil.

Os dois projetos rodam a cada push/PR via GitHub Actions (`.github/workflows/ci.yml`),
junto com build + lint do frontend.

## Testando o webhook manualmente

Enviar um pagamento novo:

```bash
curl -i -X POST http://localhost:5080/webhooks/pagamento \
  -H "Content-Type: application/json" \
  -H "X-Api-Key: troque-esta-chave-em-producao" \
  -d '{
    "id_transacao": "TX-0001",
    "id_contrato": "CT-1024",
    "valor": 350.90,
    "data_pagamento": "2026-08-15T10:30:00Z",
    "status": "PAGO"
  }'
```

Espera-se `202 Accepted`. Depois de ~2s, `GET /api/pagamentos` deve mostrar esse
evento com `statusProcessamento: "Sucesso"`.

**Testando idempotência** — repita exatamente a mesma requisição acima. A segunda
(e quaisquer seguintes) deve responder `200 OK` com a mensagem "Evento já recebido
anteriormente", sem gerar um novo registro nem reprocessar.

**Testando a segurança** — remova o header `X-Api-Key` ou mande um valor errado:

```bash
curl -i -X POST http://localhost:5080/webhooks/pagamento \
  -H "Content-Type: application/json" \
  -d '{"id_transacao": "TX-0002", "id_contrato": "CT-1024", "valor": 100, "data_pagamento": "2026-08-15T10:30:00Z", "status": "PAGO"}'
```

Espera-se `401 Unauthorized`.

**Testando falha de validação** (para ver o alerta de erro no dashboard) — valor
inválido:

```bash
curl -i -X POST http://localhost:5080/webhooks/pagamento \
  -H "Content-Type: application/json" \
  -H "X-Api-Key: troque-esta-chave-em-producao" \
  -d '{
    "id_transacao": "TX-0003",
    "id_contrato": "CT-1024",
    "valor": -10,
    "data_pagamento": "2026-08-15T10:30:00Z",
    "status": "PAGO"
  }'
```

O evento é aceito (`202`, porque a validação estrutural do JSON passou), mas depois
de ~2s aparece no dashboard com `statusProcessamento: "Erro"` e a mensagem "Valor do
pagamento deve ser maior que zero." — com destaque visual em vermelho na tabela.

## Endpoints

| Método | Rota | Descrição | Autenticação |
|---|---|---|---|
| POST | `/webhooks/pagamento` | Recebe notificação do banco | Header `X-Api-Key` |
| GET | `/api/pagamentos?status=&idContrato=` | Lista pagamentos (filtros opcionais) | — |
| GET | `/api/contratos/{idContrato}/status` | Último status conhecido de um contrato | — |
| GET | `/swagger` | Documentação interativa (OpenAPI) | — |

## Arquitetura e decisões

- **Camadas e inversão de dependência**: `WebhooksController` e
  `PaymentProcessingBackgroundService` não falam mais direto com `AppDbContext` —
  dependem de `IWebhookPagamentoService` e `IRegraNegocioPagamentoValidator`,
  injetadas por interface. O controller vira só validação de entrada + mapeamento
  de status HTTP; a regra de negócio (`RegraNegocioPagamentoValidator`) é uma
  classe pura, sem I/O, isolada especificamente para ser testável sem subir
  nenhuma infraestrutura (são os 18 testes unitários).
- **Idempotência**: `id_transacao` tem índice único na tabela `LogEventosBrutos`.
  O controller primeiro checa se o evento já existe (resposta rápida no caminho
  feliz) e, além disso, captura `DbUpdateException` de violação da constraint única
  — isso cobre o caso de duas requisições concorrentes chegarem com o mesmo
  `id_transacao` ao mesmo tempo (coberto por teste de integração com 10 requisições
  simultâneas). Reenvios do banco sempre respondem `200 OK` sem reprocessar nada.
- **Segurança**: middleware simples (`ApiKeyMiddleware`) que exige o header
  `X-Api-Key` em qualquer rota sob `/webhooks`, validando contra o valor configurado
  em `Security:ApiKey`. Só protege os webhooks — os endpoints do dashboard
  (`/api/*`) não usam essa chave porque, num cenário real, o dashboard teria login
  de usuário, não a chave do banco parceiro.
- **Resiliência / resposta rápida**: o endpoint `POST /webhooks/pagamento` grava o
  evento bruto e responde `202 Accepted` imediatamente. O processamento pesado da
  regra de negócio (simulado com `Task.Delay(2s)`) roda num `BackgroundService` que
  consome uma fila em memória (`System.Threading.Channels`). Ao subir, o worker
  reenfileira qualquer evento que tenha ficado "Pendente" de uma execução anterior.
  Isso é uma fila in-process — numa arquitetura real de produção, seria substituída
  por uma fila durável (RabbitMQ, Azure Service Bus, SQS etc.), já que hoje um crash
  do processo entre o enfileiramento e o processamento perde apenas o "gatilho" (o
  evento continua salvo como Pendente e é reenfileirado no próximo start).
- **Persistência**: duas tabelas — `LogEventosBrutos` (todo evento recebido, com
  payload bruto em JSON para auditoria) e `StatusContrato` (foto do estado mais
  recente de cada contrato, atualizada só quando o processamento é bem-sucedido).
- **Schema do banco via EF Core Migrations** (`Migrations/InitialCreate`), aplicadas
  automaticamente no startup quando o provider é SQL Server. Os testes de
  integração usam SQLite in-memory, onde as migrations (escritas visando o SQL
  Server) não se aplicam da mesma forma — nesse caso o `Program.cs` cai para
  `EnsureCreated()` a partir do model, mantendo os dois caminhos simples e corretos.
- **Configuração/segredos**: `appsettings.json` mantém defaults de conveniência só
  para `dotnet run` local direto contra o SQL Server do `docker compose up -d
  sqlserver`. No fluxo containerizado (`docker compose up`), a senha do banco e a
  ApiKey vêm de variáveis de ambiente lidas de um `.env` (gitignorado — veja
  `.env.example`), injetadas no container via `ConnectionStrings__DefaultConnection`
  e `Security__ApiKey`. Numa entrega real, nenhum dos dois caminhos teria um valor
  padrão — viriam de um secret manager (Azure Key Vault, AWS Secrets Manager etc.).
- **Validação de negócio** (o que gera "Erro" no dashboard): valor <= 0, contrato
  vazio, data de pagamento no futuro, ou status enviado pelo banco fora da lista
  reconhecida (`PAGO`, `CONFIRMADO`, `LIQUIDADO`, `FALHOU`, `CANCELADO`,
  `PENDENTE`). Um pagamento que o banco marca como `FALHOU` não é um erro de
  validação nosso — é processado com sucesso e o `StatusContrato` reflete o status
  real informado pelo banco.

## Estrutura de pastas

```
.github/workflows/ci.yml   build + testes (backend e frontend) a cada push/PR
backend/
  SabemiTec.slnx   solução unindo os 3 projetos abaixo
  SabemiTec.Api/
    Controllers/     WebhooksController, PagamentosController, ContratosController
    Data/            AppDbContext
    Dtos/            WebhookPagamentoRequest
    Middleware/      ApiKeyMiddleware
    Migrations/      EF Core Migrations (InitialCreate)
    Models/          RawEventLog, ContratoStatus
    Services/        IWebhookPagamentoService, IRegraNegocioPagamentoValidator,
                      PaymentProcessingQueue, PaymentProcessingBackgroundService
    Dockerfile
  SabemiTec.Api.Tests/          testes de integração (WebApplicationFactory + SQLite)
    CustomWebApplicationFactory.cs
    WebhookSegurancaTests.cs
    WebhookIdempotenciaTests.cs
    ProcessamentoBackgroundTests.cs
  SabemiTec.Api.UnitTests/      testes unitários puros
    RegraNegocioPagamentoValidatorTests.cs
frontend/
  src/api/         cliente HTTP para a API
  src/components/  FiltrosBar, PagamentosTable, StatusBadge
  src/App.jsx      orquestra estado, filtros e polling de 5s
  Dockerfile
  nginx.conf
docker-compose.yml  sqlserver + backend + frontend
.env.example         variáveis de ambiente para o docker compose
```

## Limitações conhecidas / o que eu deixaria explícito numa entrega real

- A fila em memória é aceitável para o escopo do teste, mas numa arquitetura de
  produção real eu trocaria por uma fila durável (RabbitMQ, Azure Service Bus etc.),
  já que hoje um crash do processo entre enfileirar e processar depende do
  reenfileiramento no próximo start para não perder o evento.
- O dashboard usa polling (5s) em vez de SignalR/WebSockets para "tempo real" — está
  dentro do que o enunciado permite ("tempo real ou via refresh"), mas é uma
  simplificação deliberada, não uma limitação técnica.
- Não consegui, neste ambiente, terminar de validar visualmente o `docker compose
  up --build` fim a fim (o disco da máquina onde isso foi desenvolvido ficou sem
  espaço livre durante o pull da imagem do SQL Server — problema do ambiente, não
  do compose). O `docker-compose.yml` foi validado com `docker compose config`
  (interpolação de variáveis, dependências entre serviços) e os Dockerfiles seguem
  padrões multi-stage bem estabelecidos, mas vale rodar `docker compose up --build`
  numa máquina com espaço em disco disponível antes de considerar isso 100%
  validado visualmente.

## Roadmap / próximos passos

Coisas que eu não implementei porque fugiriam do escopo de um teste técnico, mas
que seriam o caminho natural de evolução:

- **Cache com Redis** para `GET /api/pagamentos` — hoje cada refresh do dashboard
  bate direto no banco; para um volume maior de eventos, um cache curto (5–10s,
  do tamanho do intervalo de polling) tiraria carga do SQL Server sem impactar a
  atualidade dos dados.
- **Fila durável** (RabbitMQ ou Azure Service Bus) no lugar do `Channel` in-memory
  — já discutido acima, é a mudança mais importante para produção de verdade.
- **Deploy em nuvem** (Azure Container Apps + Azure SQL, ou ECS/RDS na AWS),
  usando as mesmas imagens Docker já prontas aqui.
- **Observabilidade**: logging estruturado (Serilog) e tracing (OpenTelemetry/
  Application Insights) — hoje só tem `ILogger` básico, suficiente para o escopo
  mas não para operar isso em produção com confiança.
- **Autenticação real no dashboard** (JWT/cookie de usuário) — os endpoints
  `/api/*` hoje são públicos de propósito (ver seção de segurança acima), mas isso
  precisaria de login antes de ir para produção.
