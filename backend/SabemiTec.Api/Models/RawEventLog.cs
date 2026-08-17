namespace SabemiTec.Api.Models;

/// <summary>
/// Resultado do processamento assíncrono de um evento de webhook pela regra de negócio.
/// </summary>
public enum StatusProcessamento
{
    Pendente,
    Sucesso,
    Erro
}

/// <summary>
/// Log de eventos brutos: cada requisição válida recebida em /webhooks/pagamento gera
/// exatamente um registro aqui (garantido pelo índice único em IdTransacao), que serve
/// tanto de auditoria quanto de "seed" para o worker de processamento em background.
/// </summary>
public class RawEventLog
{
    public int Id { get; set; }

    public string IdTransacao { get; set; } = string.Empty;

    public string IdContrato { get; set; } = string.Empty;

    public decimal Valor { get; set; }

    public DateTime DataPagamento { get; set; }

    /// <summary>Status conforme informado pelo banco no payload (ex: PAGO, FALHOU, CANCELADO).</summary>
    public string StatusBanco { get; set; } = string.Empty;

    /// <summary>Corpo bruto (JSON) recebido, guardado para auditoria/replay.</summary>
    public string PayloadJson { get; set; } = string.Empty;

    public DateTime RecebidoEm { get; set; }

    public DateTime? ProcessadoEm { get; set; }

    public StatusProcessamento StatusProcessamento { get; set; } = StatusProcessamento.Pendente;

    /// <summary>Motivo da falha, preenchido apenas quando StatusProcessamento == Erro.</summary>
    public string? MensagemErro { get; set; }
}
