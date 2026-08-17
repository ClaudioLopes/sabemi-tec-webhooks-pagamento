using System.Text.Json.Serialization;

namespace SabemiTec.Api.Tests;

/// <summary>Espelha o formato do payload que o banco parceiro envia (mesmos nomes de campo do WebhookPagamentoRequest).</summary>
public class TestPayload
{
    [JsonPropertyName("id_transacao")]
    public string IdTransacao { get; set; } = string.Empty;

    [JsonPropertyName("id_contrato")]
    public string IdContrato { get; set; } = string.Empty;

    [JsonPropertyName("valor")]
    public decimal Valor { get; set; }

    [JsonPropertyName("data_pagamento")]
    public DateTime DataPagamento { get; set; } = DateTime.UtcNow;

    [JsonPropertyName("status")]
    public string Status { get; set; } = "PAGO";
}
