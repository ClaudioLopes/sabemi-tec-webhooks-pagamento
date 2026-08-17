using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SabemiTec.Api.Data;

namespace SabemiTec.Api.Controllers;

[ApiController]
[Route("api/contratos")]
public class ContratosController : ControllerBase
{
    private readonly AppDbContext _db;

    public ContratosController(AppDbContext db)
    {
        _db = db;
    }

    /// <summary>Estado consolidado mais recente de um contrato (só reflete pagamentos processados com sucesso).</summary>
    [HttpGet("{idContrato}/status")]
    public async Task<IActionResult> ObterStatus(string idContrato, CancellationToken ct)
    {
        var contrato = await _db.ContratoStatus
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.IdContrato == idContrato, ct);

        if (contrato is null)
        {
            return NotFound(new { erro = "Contrato não encontrado ou ainda sem pagamentos processados com sucesso." });
        }

        return Ok(contrato);
    }
}
