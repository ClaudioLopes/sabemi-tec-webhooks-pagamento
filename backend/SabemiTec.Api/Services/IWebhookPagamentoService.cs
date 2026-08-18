using SabemiTec.Api.Dtos;

namespace SabemiTec.Api.Services;

/// <summary>Resultado do recebimento de uma notificação de pagamento.</summary>
public record ResultadoRecebimentoWebhook(bool EventoNovo, string IdTransacao, string? StatusProcessamento, string Mensagem);

/// <summary>
/// Encapsula a regra de recebimento do webhook: idempotência, persistência do log
/// bruto e enfileiramento para processamento em background. Extraído do controller
/// para deixar a camada HTTP fina (só validação de entrada e mapeamento de status
/// code) e a lógica de aplicação testável/injetável por interface.
/// </summary>
public interface IWebhookPagamentoService
{
    Task<ResultadoRecebimentoWebhook> ReceberAsync(WebhookPagamentoRequest request, CancellationToken ct);
}
