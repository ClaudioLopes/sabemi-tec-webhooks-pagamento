using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SabemiTec.Api.Data;
using SabemiTec.Api.Dtos;
using SabemiTec.Api.Models;
using SabemiTec.Api.Services;
using System.Text.Json;

namespace SabemiTec.Api.Controllers;

[ApiController]
[Route("webhooks")]
public class WebhooksController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly PaymentProcessingQueue _queue;
    private readonly ILogger<WebhooksController> _logger;

    public WebhooksController(AppDbContext db, PaymentProcessingQueue queue, ILogger<WebhooksController> logger)
    {
        _db = db;
        _queue = queue;
        _logger = logger;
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

            return Ok(new
            {
                mensagem = "Evento já recebido anteriormente; nenhuma ação adicional foi tomada.",
                idTransacao = existente.IdTransacao,
                statusProcessamento = existente.StatusProcessamento.ToString()
            });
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
            return Ok(new
            {
                mensagem = "Evento já recebido anteriormente (concorrência detectada).",
                idTransacao = request.IdTransacao
            });
        }

        _queue.Enqueue(evento.Id);

        // 202 Accepted: o banco parceiro recebe confirmação imediata de recebimento;
        // o processamento da regra de negócio continua em background.
        return Accepted(new
        {
            mensagem = "Evento recebido e enfileirado para processamento.",
            idTransacao = evento.IdTransacao,
            statusProcessamento = evento.StatusProcessamento.ToString()
        });
    }

    private static bool IsUniqueConstraintViolation(DbUpdateException ex)
    {
        var mensagem = ex.InnerException?.Message ?? string.Empty;
        return mensagem.Contains("UQ_LogEventosBrutos_IdTransacao", StringComparison.OrdinalIgnoreCase)
            || mensagem.Contains("duplicate", StringComparison.OrdinalIgnoreCase)
            || mensagem.Contains("unique", StringComparison.OrdinalIgnoreCase);
    }
}
