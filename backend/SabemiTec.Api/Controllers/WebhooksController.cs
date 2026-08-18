using Microsoft.AspNetCore.Mvc;
using SabemiTec.Api.Dtos;
using SabemiTec.Api.Services;

namespace SabemiTec.Api.Controllers;

[ApiController]
[Route("webhooks")]
public class WebhooksController : ControllerBase
{
    private readonly IWebhookPagamentoService _service;

    public WebhooksController(IWebhookPagamentoService service)
    {
        _service = service;
    }

    /// <summary>
    /// Recebe a notificação de pagamento do banco parceiro. Responde rápido (o
    /// trabalho pesado acontece em background) e é idempotente: reenvios do mesmo
    /// id_transacao não geram novo processamento.
    /// </summary>
    [HttpPost("pagamento")]
    public async Task<IActionResult> ReceberPagamento([FromBody] WebhookPagamentoRequest? request, CancellationToken ct)
    {
        if (request is null || string.IsNullOrWhiteSpace(request.IdTransacao))
        {
            return BadRequest(new { erro = "id_transacao é obrigatório." });
        }

        if (string.IsNullOrWhiteSpace(request.IdContrato))
        {
            return BadRequest(new { erro = "id_contrato é obrigatório." });
        }

        var resultado = await _service.ReceberAsync(request, ct);

        var corpo = new
        {
            mensagem = resultado.Mensagem,
            idTransacao = resultado.IdTransacao,
            statusProcessamento = resultado.StatusProcessamento
        };

        // 202 Accepted para evento novo (processamento segue em background); 200 OK
        // para reenvio idempotente — em ambos os casos o banco parceiro recebe
        // confirmação imediata, sem esperar a regra de negócio pesada.
        return resultado.EventoNovo ? Accepted(corpo) : Ok(corpo);
    }
}
