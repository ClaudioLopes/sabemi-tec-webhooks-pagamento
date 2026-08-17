namespace SabemiTec.Api.Models;

/// <summary>
/// Foto do estado mais recente de um contrato (seguro ou empréstimo), atualizada somente
/// quando um evento de pagamento é processado com sucesso pela regra de negócio.
/// </summary>
public class ContratoStatus
{
    public string IdContrato { get; set; } = string.Empty;

    public string UltimoStatusBanco { get; set; } = string.Empty;

    public decimal UltimoValor { get; set; }

    public DateTime UltimaDataPagamento { get; set; }

    public string UltimaTransacaoId { get; set; } = string.Empty;

    public DateTime AtualizadoEm { get; set; }
}
