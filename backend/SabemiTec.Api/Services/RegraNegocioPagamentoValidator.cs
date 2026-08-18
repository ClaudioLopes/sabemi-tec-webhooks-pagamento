using SabemiTec.Api.Models;

namespace SabemiTec.Api.Services;

/// <inheritdoc cref="IRegraNegocioPagamentoValidator" />
public class RegraNegocioPagamentoValidator : IRegraNegocioPagamentoValidator
{
    private static readonly string[] StatusBancoReconhecidos =
    {
        "PAGO", "CONFIRMADO", "LIQUIDADO", "FALHOU", "CANCELADO", "PENDENTE"
    };

    public ResultadoValidacao Validar(RawEventLog evento)
    {
        if (evento.Valor <= 0)
        {
            return ResultadoValidacao.Falha("Valor do pagamento deve ser maior que zero.");
        }

        if (string.IsNullOrWhiteSpace(evento.IdContrato))
        {
            return ResultadoValidacao.Falha("id_contrato não informado.");
        }

        if (evento.DataPagamento > DateTime.UtcNow.AddDays(1))
        {
            return ResultadoValidacao.Falha("data_pagamento não pode estar no futuro.");
        }

        if (!StatusBancoReconhecidos.Contains(evento.StatusBanco?.ToUpperInvariant()))
        {
            return ResultadoValidacao.Falha($"Status '{evento.StatusBanco}' não é reconhecido pelo sistema.");
        }

        return ResultadoValidacao.Sucesso;
    }
}
