using SabemiTec.Api.Models;
using SabemiTec.Api.Services;

namespace SabemiTec.Api.UnitTests;

/// <summary>
/// Testes unitários puros: sem HTTP, sem banco, sem DI — só a regra de negócio
/// isolada. Complementam (não substituem) os testes de integração de
/// SabemiTec.Api.Tests, que exercitam a mesma regra fim a fim através da API.
/// </summary>
public class RegraNegocioPagamentoValidatorTests
{
    private readonly RegraNegocioPagamentoValidator _validator = new();

    private static RawEventLog EventoValido(Action<RawEventLog>? ajuste = null)
    {
        var evento = new RawEventLog
        {
            IdTransacao = "TX-UNIT-1",
            IdContrato = "CT-UNIT-1",
            Valor = 100m,
            DataPagamento = DateTime.UtcNow,
            StatusBanco = "PAGO"
        };

        ajuste?.Invoke(evento);
        return evento;
    }

    [Fact]
    public void Evento_com_todos_os_campos_validos_deve_passar()
    {
        var resultado = _validator.Validar(EventoValido());

        Assert.True(resultado.Valido);
        Assert.Null(resultado.Mensagem);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-0.01)]
    [InlineData(-100)]
    public void Valor_menor_ou_igual_a_zero_deve_falhar(decimal valor)
    {
        var resultado = _validator.Validar(EventoValido(e => e.Valor = valor));

        Assert.False(resultado.Valido);
        Assert.Equal("Valor do pagamento deve ser maior que zero.", resultado.Mensagem);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void IdContrato_vazio_ou_so_espacos_deve_falhar(string idContrato)
    {
        var resultado = _validator.Validar(EventoValido(e => e.IdContrato = idContrato));

        Assert.False(resultado.Valido);
        Assert.Equal("id_contrato não informado.", resultado.Mensagem);
    }

    [Fact]
    public void Data_pagamento_no_futuro_deve_falhar()
    {
        var resultado = _validator.Validar(EventoValido(e => e.DataPagamento = DateTime.UtcNow.AddDays(5)));

        Assert.False(resultado.Valido);
        Assert.Equal("data_pagamento não pode estar no futuro.", resultado.Mensagem);
    }

    [Fact]
    public void Data_pagamento_dentro_da_tolerancia_de_um_dia_deve_passar()
    {
        // O validador tolera até 1 dia no futuro (fuso horário / relógio ligeiramente
        // adiantado do banco parceiro), então isso não deve ser tratado como erro.
        var resultado = _validator.Validar(EventoValido(e => e.DataPagamento = DateTime.UtcNow.AddHours(12)));

        Assert.True(resultado.Valido);
    }

    [Fact]
    public void Status_de_banco_desconhecido_deve_falhar()
    {
        var resultado = _validator.Validar(EventoValido(e => e.StatusBanco = "EM_ANALISE"));

        Assert.False(resultado.Valido);
        Assert.Equal("Status 'EM_ANALISE' não é reconhecido pelo sistema.", resultado.Mensagem);
    }

    [Theory]
    [InlineData("PAGO")]
    [InlineData("CONFIRMADO")]
    [InlineData("LIQUIDADO")]
    [InlineData("FALHOU")]
    [InlineData("CANCELADO")]
    [InlineData("PENDENTE")]
    [InlineData("pago")]
    [InlineData("Cancelado")]
    public void Status_de_banco_reconhecido_deve_passar_independente_de_maiusculas(string status)
    {
        var resultado = _validator.Validar(EventoValido(e => e.StatusBanco = status));

        Assert.True(resultado.Valido);
    }

    [Fact]
    public void Um_pagamento_marcado_como_FALHOU_pelo_banco_nao_e_erro_de_validacao_nosso()
    {
        // FALHOU é um status reconhecido: o banco informou que o pagamento falhou,
        // mas isso não é uma falha de validação da nossa regra — é processado com
        // sucesso e reflete o status real informado.
        var resultado = _validator.Validar(EventoValido(e => e.StatusBanco = "FALHOU"));

        Assert.True(resultado.Valido);
    }
}
