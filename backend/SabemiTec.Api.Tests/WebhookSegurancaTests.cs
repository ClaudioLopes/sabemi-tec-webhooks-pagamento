using System.Net;
using System.Net.Http.Json;

namespace SabemiTec.Api.Tests;

public class WebhookSegurancaTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly HttpClient _client;

    public WebhookSegurancaTests(CustomWebApplicationFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Sem_header_X_Api_Key_deve_retornar_401()
    {
        var payload = new TestPayload { IdTransacao = Guid.NewGuid().ToString(), IdContrato = "CT-SEC-1", Valor = 100 };

        var resposta = await _client.PostAsJsonAsync("/webhooks/pagamento", payload);

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    [Fact]
    public async Task Com_X_Api_Key_invalida_deve_retornar_401()
    {
        var payload = new TestPayload { IdTransacao = Guid.NewGuid().ToString(), IdContrato = "CT-SEC-2", Valor = 100 };

        using var request = new HttpRequestMessage(HttpMethod.Post, "/webhooks/pagamento")
        {
            Content = JsonContent.Create(payload)
        };
        request.Headers.Add("X-Api-Key", "chave-errada");

        var resposta = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    [Fact]
    public async Task Com_X_Api_Key_valida_deve_aceitar_o_evento()
    {
        var payload = new TestPayload { IdTransacao = Guid.NewGuid().ToString(), IdContrato = "CT-SEC-3", Valor = 100 };

        using var request = new HttpRequestMessage(HttpMethod.Post, "/webhooks/pagamento")
        {
            Content = JsonContent.Create(payload)
        };
        request.Headers.Add("X-Api-Key", CustomWebApplicationFactory.ApiKeyValida);

        var resposta = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Accepted, resposta.StatusCode);
    }

    [Fact]
    public async Task Endpoints_do_dashboard_nao_exigem_X_Api_Key()
    {
        var resposta = await _client.GetAsync("/api/pagamentos");

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
    }
}
