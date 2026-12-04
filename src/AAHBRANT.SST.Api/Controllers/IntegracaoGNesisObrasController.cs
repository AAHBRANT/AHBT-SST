using AAHBRANT.SST.Api.Autorizacao;
using AAHBRANT.SST.Application.IntegracaoGsupri;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Api.Controllers;

// Obras novas do G-NESIS aguardando decisão (Administração > Integrações). Mesma autorização do G-SUPRI.
[ApiController]
[Route("api/integracoes/gnesis/obras")]
[Authorize(Policy = PoliticasAutorizacao.SomenteAdministrador)]
public class IntegracaoGNesisObrasController(IObrasGNesisService service) : ControllerBase
{
    [HttpGet]
    public Task<IActionResult> Listar([FromQuery] string? decisao, CancellationToken ct)
        => Executar(async () => Ok(await service.ListarAsync(decisao, ct)));

    [HttpPost("{id:guid}/ativar")]
    public Task<IActionResult> Ativar(Guid id, CancellationToken ct)
        => Executar(async () => Ok(await service.AtivarAsync(id, ct)));

    [HttpPost("{id:guid}/nao-e-obra")]
    public Task<IActionResult> NaoEhObra(Guid id, CancellationToken ct)
        => Executar(async () => Ok(await service.MarcarNaoEhObraAsync(id, ct)));

    [HttpPost("{id:guid}/desfazer")]
    public Task<IActionResult> Desfazer(Guid id, CancellationToken ct)
        => Executar(async () => Ok(await service.DesfazerAsync(id, ct)));

    private async Task<IActionResult> Executar(Func<Task<IActionResult>> acao)
    {
        try { return await acao(); }
        catch (KeyNotFoundException ex) { return NotFound(new { erro = ex.Message }); }
        catch (ConflitoGsupriException ex) { return Conflict(new { erro = ex.Message }); }
        catch (InvalidOperationException ex) { return BadRequest(new { erro = ex.Message }); }
        catch (DbUpdateConcurrencyException) { return Conflict(new { erro = "Atualização simultânea. Recarregue a lista e tente de novo." }); }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException sql && sql.Number is 2601 or 2627 or 1205)
        { return Conflict(new { erro = "Já existe uma obra com este código ou houve atualização simultânea. Nada foi criado; recarregue a lista." }); }
    }
}
