using Microsoft.EntityFrameworkCore;
using SabemiTec.Api.Data;
using SabemiTec.Api.Dtos;
using SabemiTec.Api.Models;
using System.Text.Json;

namespace SabemiTec.Api.Services;

/// <inheritdoc cref="IWebhookPagamentoService" />
public class WebhookPagamentoService : IWebhookPagamentoService
{
    private readonly AppDbContext _db;
    private readonly PaymentProcessingQueue _queue;
    private readonly ILogger<WebhookPagamentoService> _logger;

    public WebhookPagamentoService(AppDbContext db, PaymentProcessingQueue queue, ILogger<WebhookPagamentoService> logger)
    {
        _db = db;
        _queue = queue;
        _logger = logger;
    }

    public async Task<ResultadoRecebimentoWebhook> ReceberAsync(WebhookPagamentoRequest request, CancellationToken ct)
    {
        // 1) Checagem de idempotência "otimista": evita processar de novo em requests
        //    concorrentes/reenvios normais. A garantia final, contra corrida real
        //    (duas requisições simultâneas com o mesmo id_transacao), vem do índice
        //    único no banco — ver captura de DbUpdateException abaixo.
        var existente = await _db.RawEventLogs
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.IdTransacao == request.IdTransacao, ct);

        if (existente is not null)
        {
            _logger.LogInformation(
                "Evento {IdTransacao} já havia sido recebido (idempotência). Status: {Status}",
                request.IdTransacao, existente.StatusProcessamento);

            return new ResultadoRecebimentoWebhook(
                EventoNovo: false,
                IdTransacao: existente.IdTransacao,
                StatusProcessamento: existente.StatusProcessamento.ToString(),
                Mensagem: "Evento já recebido anteriormente; nenhuma ação adicional foi tomada.");
        }

        var evento = new RawEventLog
        {
            IdTransacao = request.IdTransacao,
            IdContrato = request.IdContrato,
            Valor = request.Valor,
            DataPagamento = request.DataPagamento,
            StatusBanco = request.Status,
            PayloadJson = JsonSerializer.Serialize(request),
            RecebidoEm = DateTime.UtcNow,
            StatusProcessamento = StatusProcessamento.Pendente
        };

        _db.RawEventLogs.Add(evento);

        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (IsUniqueConstraintViolation(ex))
        {
            // Duas requisições concorrentes chegaram com o mesmo id_transacao antes da
            // checagem acima detectar; o índice único no banco é quem garante que só
            // uma delas vence. A outra cai aqui e responde de forma idempotente.
            _logger.LogWarning("Corrida detectada para id_transacao {IdTransacao}: evento já existia no banco.", request.IdTransacao);

            return new ResultadoRecebimentoWebhook(
                EventoNovo: false,
                IdTransacao: request.IdTransacao,
                StatusProcessamento: null,
                Mensagem: "Evento já recebido anteriormente (concorrência detectada).");
        }

        _queue.Enqueue(evento.Id);

        return new ResultadoRecebimentoWebhook(
            EventoNovo: true,
            IdTransacao: evento.IdTransacao,
            StatusProcessamento: evento.StatusProcessamento.ToString(),
            Mensagem: "Evento recebido e enfileirado para processamento.");
    }

    private static bool IsUniqueConstraintViolation(DbUpdateException ex)
    {
        var mensagem = ex.InnerException?.Message ?? string.Empty;
        return mensagem.Contains("UQ_LogEventosBrutos_IdTransacao", StringComparison.OrdinalIgnoreCase)
            || mensagem.Contains("duplicate", StringComparison.OrdinalIgnoreCase)
            || mensagem.Contains("unique", StringComparison.OrdinalIgnoreCase);
    }
}
