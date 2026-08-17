using System.Net.Http.Json;

namespace SabemiTec.Api.Tests;

/// <summary>
/// Cobre a regra de negócio validada de forma assíncrona pelo PaymentProcessingBackgroundService
/// (2s de delay simulando processamento pesado). Os testes fazem polling em /api/pagamentos
/// até o evento sair de "Pendente", em vez de Task.Delay fixo, para não serem frágeis.
/// </summary>
public class ProcessamentoBackgroundTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly HttpClient _client;

    public ProcessamentoBackgroundTests(CustomWebApplicationFactory factory)
    {
        _client = factory.CreateClient();
    }

    private HttpRequestMessage NovaRequisicao(TestPayload payload)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/webhooks/pagamento")
        {
            Content = JsonContent.Create(payload)
        };
        request.Headers.Add("X-Api-Key", CustomWebApplicationFactory.ApiKeyValida);
        return request;
    }

    private async Task<PagamentoItem> EsperarProcessamentoAsync(string idTransacao, string idContrato)
    {
        var limite = DateTime.UtcNow.AddSeconds(10);

        while (DateTime.UtcNow < limite)
        {
            var listagem = await _client.GetFromJsonAsync<ListagemResponse>($"/api/pagamentos?idContrato={idContrato}");
            var item = listagem?.Itens.FirstOrDefault(p => p.IdTransacao == idTransacao);

            if (item is not null && item.StatusProcessamento != "Pendente")
            {
                return item;
            }

            await Task.Delay(250);
        }

        throw new TimeoutException($"Evento {idTransacao} continuou Pendente após 10s.");
    }

    [Fact]
    public async Task Pagamento_valido_deve_ser_processado_com_sucesso_e_atualizar_status_do_contrato()
    {
        var idTransacao = Guid.NewGuid().ToString();
        const string idContrato = "CT-PROC-OK";
        var payload = new TestPayload { IdTransacao = idTransacao, IdContrato = idContrato, Valor = 350.90m, Status = "PAGO" };

        var resposta = await _client.SendAsync(NovaRequisicao(payload));
        resposta.EnsureSuccessStatusCode();

        var item = await EsperarProcessamentoAsync(idTransacao, idContrato);

        Assert.Equal("Sucesso", item.StatusProcessamento);
        Assert.Null(item.MensagemErro);

        var statusContrato = await _client.GetFromJsonAsync<StatusContratoResponse>($"/api/contratos/{idContrato}/status");
        Assert.Equal(idTransacao, statusContrato!.UltimaTransacaoId);
    }

    [Fact]
    public async Task Pagamento_com_valor_invalido_deve_ser_marcado_como_erro()
    {
        var idTransacao = Guid.NewGuid().ToString();
        const string idContrato = "CT-PROC-ERRO-VALOR";
        var payload = new TestPayload { IdTransacao = idTransacao, IdContrato = idContrato, Valor = -10, Status = "PAGO" };

        var resposta = await _client.SendAsync(NovaRequisicao(payload));
        resposta.EnsureSuccessStatusCode();

        var item = await EsperarProcessamentoAsync(idTransacao, idContrato);

        Assert.Equal("Erro", item.StatusProcessamento);
        Assert.Contains("maior que zero", item.MensagemErro);
    }

    [Fact]
    public async Task Pagamento_com_status_de_banco_desconhecido_deve_ser_marcado_como_erro()
    {
        var idTransacao = Guid.NewGuid().ToString();
        const string idContrato = "CT-PROC-ERRO-STATUS";
        var payload = new TestPayload { IdTransacao = idTransacao, IdContrato = idContrato, Valor = 100, Status = "STATUS_INEXISTENTE" };

        var resposta = await _client.SendAsync(NovaRequisicao(payload));
        resposta.EnsureSuccessStatusCode();

        var item = await EsperarProcessamentoAsync(idTransacao, idContrato);

        Assert.Equal("Erro", item.StatusProcessamento);
        Assert.Contains("não é reconhecido", item.MensagemErro);
    }

    private record ListagemResponse(int Total, List<PagamentoItem> Itens);

    private record PagamentoItem(int Id, string IdTransacao, string IdContrato, string StatusProcessamento, string? MensagemErro);

    private record StatusContratoResponse(string IdContrato, string UltimaTransacaoId);
}
