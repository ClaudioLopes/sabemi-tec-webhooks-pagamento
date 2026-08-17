using Microsoft.EntityFrameworkCore;
using SabemiTec.Api.Data;
using SabemiTec.Api.Models;

namespace SabemiTec.Api.Services;

/// <summary>
/// Worker em background que consome a fila de eventos recebidos e executa a regra de
/// negócio "pesada" (aqui simulada com um delay de 2s), sem bloquear a resposta HTTP
/// do endpoint de webhook. Ao final, atualiza o log do evento e, se válido, a foto de
/// status do contrato.
/// </summary>
public class PaymentProcessingBackgroundService : BackgroundService
{
    private static readonly string[] StatusBancoReconhecidos =
    {
        "PAGO", "CONFIRMADO", "LIQUIDADO", "FALHOU", "CANCELADO", "PENDENTE"
    };

    private readonly PaymentProcessingQueue _queue;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<PaymentProcessingBackgroundService> _logger;

    public PaymentProcessingBackgroundService(
        PaymentProcessingQueue queue,
        IServiceScopeFactory scopeFactory,
        ILogger<PaymentProcessingBackgroundService> logger)
    {
        _queue = queue;
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Ao subir, reenfileira qualquer evento que ficou "Pendente" de uma execução
        // anterior (ex.: processo reiniciado antes de terminar de processar).
        await ReenfileirarPendentesAsync(stoppingToken);

        await foreach (var rawEventLogId in _queue.Reader.ReadAllAsync(stoppingToken))
        {
            try
            {
                await ProcessarAsync(rawEventLogId, stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "Falha inesperada ao processar evento {Id}", rawEventLogId);
            }
        }
    }

    private async Task ReenfileirarPendentesAsync(CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var pendentes = await db.RawEventLogs
            .Where(e => e.StatusProcessamento == StatusProcessamento.Pendente)
            .Select(e => e.Id)
            .ToListAsync(ct);

        foreach (var id in pendentes)
        {
            _queue.Enqueue(id);
        }

        if (pendentes.Count > 0)
        {
            _logger.LogInformation("Reenfileirados {Count} eventos pendentes de uma execução anterior.", pendentes.Count);
        }
    }

    private async Task ProcessarAsync(int rawEventLogId, CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var evento = await db.RawEventLogs.FirstOrDefaultAsync(e => e.Id == rawEventLogId, ct);
        if (evento is null)
        {
            _logger.LogWarning("Evento {Id} não encontrado ao processar (removido?).", rawEventLogId);
            return;
        }

        // Simula processamento pesado da regra de negócio (ex.: baixa de parcela,
        // cálculo atuarial, chamada a outro sistema interno, etc.)
        await Task.Delay(TimeSpan.FromSeconds(2), ct);

        var (valido, mensagemErro) = ValidarRegraDeNegocio(evento);

        if (valido)
        {
            evento.StatusProcessamento = StatusProcessamento.Sucesso;
            evento.MensagemErro = null;

            var contrato = await db.ContratoStatus.FirstOrDefaultAsync(c => c.IdContrato == evento.IdContrato, ct);
            if (contrato is null)
            {
                contrato = new ContratoStatus { IdContrato = evento.IdContrato };
                db.ContratoStatus.Add(contrato);
            }

            contrato.UltimoStatusBanco = evento.StatusBanco;
            contrato.UltimoValor = evento.Valor;
            contrato.UltimaDataPagamento = evento.DataPagamento;
            contrato.UltimaTransacaoId = evento.IdTransacao;
            contrato.AtualizadoEm = DateTime.UtcNow;
        }
        else
        {
            evento.StatusProcessamento = StatusProcessamento.Erro;
            evento.MensagemErro = mensagemErro;
            _logger.LogWarning("Evento {IdTransacao} falhou na validação: {Motivo}", evento.IdTransacao, mensagemErro);
        }

        evento.ProcessadoEm = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Regras de validação de negócio aplicadas de forma assíncrona (depois do 202
    /// já ter sido respondido ao banco). Falhas aqui são o que aparece como "Erro"
    /// no dashboard, com destaque visual.
    /// </summary>
    private static (bool valido, string? mensagem) ValidarRegraDeNegocio(RawEventLog evento)
    {
        if (evento.Valor <= 0)
        {
            return (false, "Valor do pagamento deve ser maior que zero.");
        }

        if (string.IsNullOrWhiteSpace(evento.IdContrato))
        {
            return (false, "id_contrato não informado.");
        }

        if (evento.DataPagamento > DateTime.UtcNow.AddDays(1))
        {
            return (false, "data_pagamento não pode estar no futuro.");
        }

        if (!StatusBancoReconhecidos.Contains(evento.StatusBanco?.ToUpperInvariant()))
        {
            return (false, $"Status '{evento.StatusBanco}' não é reconhecido pelo sistema.");
        }

        return (true, null);
    }
}
