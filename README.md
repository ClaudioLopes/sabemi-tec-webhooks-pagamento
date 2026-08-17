# Sabemi TEC — Avaliação de habilidades técnicas

Serviço que recebe webhooks de pagamento de um banco parceiro, garante idempotência,
processa a regra de negócio em background e expõe um painel administrativo para
acompanhar o status dos eventos.

- **Backend**: .NET 8 Web API + EF Core + SQL Server
- **Frontend**: React (Vite)
- **Banco**: SQL Server (via Docker)

## Aviso importante sobre este pacote

Este projeto foi escrito e revisado manualmente num ambiente sandbox sem acesso a
NuGet, Docker Hub ou MCR (só havia saída liberada para npm e PyPI). Isso significa:

- O **frontend React foi de fato instalado, buildado (`npm run build`) e lintado
  (`npm run lint`) com sucesso** — está verificado.
- O **backend .NET não pôde ser compilado nem executado** nesse ambiente, porque
  `dotnet restore` não conseguiu baixar os pacotes do NuGet (bloqueado na rede do
  sandbox). O código foi escrito com cuidado e revisado linha a linha, usando APIs
  padrão e bem estabelecidas do EF Core 8 / ASP.NET Core 8, mas **o primeiro passo
  que você deve fazer é rodar `dotnet build` na sua máquina** para confirmar que
  compila antes de considerar isso pronto para entrega. Se aparecer algum erro de
  compilação, me avise o texto exato do erro que eu ajusto.

## Arquitetura e decisões

- **Idempotência**: `id_transacao` tem índice único na tabela `LogEventosBrutos`.
  O controller primeiro checa se o evento já existe (resposta rápida no caminho
  feliz) e, além disso, captura `DbUpdateException` de violação da constraint única
  — isso cobre o caso de duas requisições concorrentes chegarem com o mesmo
  `id_transacao` ao mesmo tempo. Reenvios do banco sempre respondem `200 OK` sem
  reprocessar nada.
- **Segurança**: middleware simples (`ApiKeyMiddleware`) que exige o header
  `X-Api-Key` em qualquer rota sob `/webhooks`, validando contra o valor configurado
  em `Security:ApiKey` (appsettings.json). Só protege os webhooks — os endpoints do
  dashboard (`/api/*`) não usam essa chave porque, num cenário real, o dashboard
  teria login de usuário, não a chave do banco parceiro.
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
- **Schema do banco criado via `EnsureCreated()`** no startup, não via EF Core
  Migrations — decisão consciente para reduzir o número de partes móveis num projeto
  que não pôde ser compilado neste ambiente (Migrations dependem do pacote
  `Microsoft.EntityFrameworkCore.Design`, que também não pôde ser restaurado aqui
  para validar). Se quiser migrations "de verdade" para a entrega, rode:
  ```bash
  dotnet tool install --global dotnet-ef
  cd backend/SabemiTec.Api
  dotnet ef migrations add InitialCreate
  dotnet ef database update
  ```
  e troque `db.Database.EnsureCreated()` por `db.Database.Migrate()` em `Program.cs`.
- **Validação de negócio** (o que gera "Erro" no dashboard): valor <= 0, contrato
  vazio, data de pagamento no futuro, ou status enviado pelo banco fora da lista
  reconhecida (`PAGO`, `CONFIRMADO`, `LIQUIDADO`, `FALHOU`, `CANCELADO`,
  `PENDENTE`). Um pagamento que o banco marca como `FALHOU` não é um erro de
  validação nosso — é processado com sucesso e o `StatusContrato` reflete o status
  real informado pelo banco.

## Como rodar

### 1. Banco de dados (SQL Server via Docker)

```bash
docker compose up -d
```

Sobe um SQL Server 2022 em `localhost:1433`, usuário `sa`, senha
`SuaSenhaForte#123` (veja/troque em `docker-compose.yml` e em
`backend/SabemiTec.Api/appsettings.json`, campo `ConnectionStrings:DefaultConnection`
— as duas precisam bater).

### 2. Backend

```bash
cd backend/SabemiTec.Api
dotnet restore
dotnet build
dotnet run
```

A API sobe em `http://localhost:5080` (ver `Properties/launchSettings.json`). No
primeiro start ela cria o schema automaticamente (`EnsureCreated`).

A chave de API para os webhooks está em `appsettings.json` →
`Security:ApiKey` (valor padrão: `troque-esta-chave-em-producao`). Troque antes de
qualquer uso real.

### 3. Frontend

```bash
cd frontend
npm install
npm run dev
```

Abre em `http://localhost:5173`. O endpoint da API é lido de `frontend/.env`
(`VITE_API_URL`, já apontando para `http://localhost:5080`).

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

## Estrutura de pastas

```
backend/SabemiTec.Api/
  Controllers/     WebhooksController, PagamentosController, ContratosController
  Data/            AppDbContext
  Dtos/            WebhookPagamentoRequest
  Middleware/      ApiKeyMiddleware
  Models/          RawEventLog, ContratoStatus
  Services/        PaymentProcessingQueue, PaymentProcessingBackgroundService
frontend/
  src/api/         cliente HTTP para a API
  src/components/  FiltrosBar, PagamentosTable, StatusBadge
  src/App.jsx      orquestra estado, filtros e polling de 5s
docker-compose.yml SQL Server local
```

## O que eu deixaria explícito numa entrega real (e não fingiria estar pronto)

- Não há testes automatizados (unitários/integração) — dado o tempo e a
  impossibilidade de compilar aqui, não seria responsável escrever testes que eu
  também não pude rodar. Se for valorizado na avaliação, o próximo passo natural é
  um teste de integração cobrindo idempotência (`WebApplicationFactory` + SQLite ou
  Testcontainers para SQL Server).
- A fila em memória é aceitável para o escopo do teste, mas eu sinalizaria
  explicitamente ao avaliador que numa arquitetura de produção real trocaria por uma
  fila durável.
- O dashboard usa polling (5s) em vez de algo como SignalR/WebSockets para
  "tempo real" — está dentro do que o enunciado permite ("tempo real ou via
  refresh"), mas é uma simplificação deliberada, não uma limitação técnica.
