using System.Text.Json.Serialization;

namespace SabemiTec.Api.Dtos;

/// <summary>
/// Formato do JSON enviado pelo banco parceiro para POST /webhooks/pagamento.
/// </summary>
public class WebhookPagamentoRequest
{
    [JsonPropertyName("id_transacao")]
    public string IdTransacao { get; set; } = string.Empty;

    [JsonPropertyName("id_contrato")]
    public string IdContrato { get; set; } = string.Empty;

    [JsonPropertyName("valor")]
    public decimal Valor { get; set; }

    [JsonPropertyName("data_pagamento")]
    public DateTime DataPagamento { get; set; }

    [JsonPropertyName("status")]
    public string Status { get; set; } = string.Empty;
}
