using SabemiTec.Api.Models;

namespace SabemiTec.Api.Services;

/// <summary>Resultado da validação da regra de negócio aplicada a um evento de pagamento.</summary>
public record ResultadoValidacao(bool Valido, string? Mensagem)
{
    public static readonly ResultadoValidacao Sucesso = new(true, null);

    public static ResultadoValidacao Falha(string mensagem) => new(false, mensagem);
}

/// <summary>
/// Regra de negócio pura (sem I/O) que decide se um evento de pagamento recebido é
/// válido. Extraída como abstração própria para ser testável isoladamente (testes
/// unitários) e injetável por interface (DIP) no worker que a consome.
/// </summary>
public interface IRegraNegocioPagamentoValidator
{
    ResultadoValidacao Validar(RawEventLog evento);
}
