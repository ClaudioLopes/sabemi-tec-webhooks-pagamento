using System.Net;
using System.Net.Http.Json;

namespace SabemiTec.Api.Tests;

public class WebhookIdempotenciaTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;
    private readonly HttpClient _client;

    public WebhookIdempotenciaTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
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

    [Fact]
    public async Task Reenvio_do_mesmo_id_transacao_nao_deve_gerar_novo_registro()
    {
        var idTransacao = Guid.NewGuid().ToString();
        var payload = new TestPayload { IdTransacao = idTransacao, IdContrato = "CT-IDEMP-1", Valor = 250.50m };

        var primeiraResposta = await _client.SendAsync(NovaRequisicao(payload));
        Assert.Equal(HttpStatusCode.Accepted, primeiraResposta.StatusCode);

        var segundaResposta = await _client.SendAsync(NovaRequisicao(payload));
        Assert.Equal(HttpStatusCode.OK, segundaResposta.StatusCode);

        var terceiraResposta = await _client.SendAsync(NovaRequisicao(payload));
        Assert.Equal(HttpStatusCode.OK, terceiraResposta.StatusCode);

        var listagem = await _client.GetFromJsonAsync<ListagemResponse>(
            $"/api/pagamentos?idContrato=CT-IDEMP-1");

        var ocorrencias = listagem!.Itens.Count(p => p.IdTransacao == idTransacao);
        Assert.Equal(1, ocorrencias);
    }

    [Fact]
    public async Task Requisicoes_concorrentes_com_mesmo_id_transacao_devem_gerar_apenas_um_registro()
    {
        var idTransacao = Guid.NewGuid().ToString();
        var payload = new TestPayload { IdTransacao = idTransacao, IdContrato = "CT-IDEMP-2", Valor = 99.90m };

        var tarefas = Enumerable.Range(0, 10)
            .Select(_ => _client.SendAsync(NovaRequisicao(payload)))
            .ToArray();

        var respostas = await Task.WhenAll(tarefas);

        Assert.All(respostas, r => Assert.True(
            r.StatusCode is HttpStatusCode.Accepted or HttpStatusCode.OK,
            $"Status inesperado: {r.StatusCode}"));

        var listagem = await _client.GetFromJsonAsync<ListagemResponse>(
            $"/api/pagamentos?idContrato=CT-IDEMP-2");

        var ocorrencias = listagem!.Itens.Count(p => p.IdTransacao == idTransacao);
        Assert.Equal(1, ocorrencias);
    }

    private record ListagemResponse(int Total, List<PagamentoItem> Itens);

    private record PagamentoItem(int Id, string IdTransacao, string IdContrato, string StatusProcessamento);
}
