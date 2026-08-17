using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SabemiTec.Api.Data;
using SabemiTec.Api.Models;

namespace SabemiTec.Api.Controllers;

/// <summary>
/// Endpoints de leitura que alimentam o dashboard administrativo. Não passam pelo
/// ApiKeyMiddleware (esse só protege /webhooks) — num cenário real, esta API
/// exigiria autenticação de usuário (JWT/cookie) em vez da chave do banco parceiro.
/// </summary>
[ApiController]
[Route("api/pagamentos")]
public class PagamentosController : ControllerBase
{
    private readonly AppDbContext _db;

    public PagamentosController(AppDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    public async Task<IActionResult> Listar(
        [FromQuery] string? status,
        [FromQuery] string? idContrato,
        [FromQuery] int pagina = 1,
        [FromQuery] int tamanhoPagina = 50,
        CancellationToken ct = default)
    {
        pagina = Math.Max(pagina, 1);
        tamanhoPagina = Math.Clamp(tamanhoPagina, 1, 200);

        var query = _db.RawEventLogs.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(status))
        {
            if (!Enum.TryParse<StatusProcessamento>(status, ignoreCase: true, out var statusEnum))
            {
                return BadRequest(new { erro = "status inválido. Use Pendente, Sucesso ou Erro." });
            }

            query = query.Where(e => e.StatusProcessamento == statusEnum);
        }

        if (!string.IsNullOrWhiteSpace(idContrato))
        {
            query = query.Where(e => e.IdContrato.Contains(idContrato));
        }

        var total = await query.CountAsync(ct);

        var itens = await query
            .OrderByDescending(e => e.RecebidoEm)
            .Skip((pagina - 1) * tamanhoPagina)
            .Take(tamanhoPagina)
            .Select(e => new PagamentoResponse(
                e.Id,
                e.IdTransacao,
                e.IdContrato,
                e.Valor,
                e.DataPagamento,
                e.StatusBanco,
                e.StatusProcessamento.ToString(),
                e.MensagemErro,
                e.RecebidoEm,
                e.ProcessadoEm))
            .ToListAsync(ct);

        return Ok(new
        {
            total,
            pagina,
            tamanhoPagina,
            itens
        });
    }
}

public record PagamentoResponse(
    int Id,
    string IdTransacao,
    string IdContrato,
    decimal Valor,
    DateTime DataPagamento,
    string StatusBanco,
    string StatusProcessamento,
    string? MensagemErro,
    DateTime RecebidoEm,
    DateTime? ProcessadoEm);
