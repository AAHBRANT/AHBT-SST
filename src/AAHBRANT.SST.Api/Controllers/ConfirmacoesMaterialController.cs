using System.Security.Claims;
using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Application.IntegracaoGsupri;
using AAHBRANT.SST.Application.SessoesTreinamento;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Api.Controllers;

// Pop-up "Material recebido para confirmar". Mesmo público do pop-up de pendências: Técnico de Segurança e
// Administrador. O escopo por obra é aplicado no serviço, a partir das obras do usuário logado.
[ApiController]
[Route("api/integracoes/gsupri/confirmacoes")]
[Authorize(Policy = "trabalhador:ver")]
public class ConfirmacoesMaterialController(IConfirmacoesMaterialService service, IAppDbContext db, IConfiguration configuracao) : ControllerBase
{
    private bool AutenticacaoHabilitada => !string.IsNullOrWhiteSpace(configuracao["AzureAd:TenantId"]);
    private string? AzureAdObjectId => User.FindFirst("oid")?.Value ?? User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

    private Task<bool> PodeConfirmarAsync(CancellationToken ct) =>
        PerfilTecnicoSeguranca.PodeEditarDadosTreinamentoAsync(db, AzureAdObjectId, AutenticacaoHabilitada, ct);

    [HttpGet]
    public async Task<IActionResult> Listar(CancellationToken ct)
    {
        if (!await PodeConfirmarAsync(ct)) return Ok(new ConfirmacoesMaterialDto([], new Dictionary<string, List<OpcaoGsupriDto>>()));
        return Ok(await service.ListarAsync(ct));
    }

    [HttpPost("confirmar")]
    public Task<IActionResult> Confirmar(ConfirmarMaterialGsupri dados, CancellationToken ct)
        => Executar(ct, async () => Ok(await service.ConfirmarAsync(dados, ct)));

    [HttpPost("nao-e-sst")]
    public Task<IActionResult> NaoEhSst(NaoEhSstMaterialGsupri dados, CancellationToken ct)
        => Executar(ct, async () => Ok(await service.NaoEhSstAsync(dados, ct)));

    private async Task<IActionResult> Executar(CancellationToken ct, Func<Task<IActionResult>> acao)
    {
        if (!await PodeConfirmarAsync(ct)) return StatusCode(403, new { erro = "A confirmação de material é restrita ao técnico de segurança e à administração." });
        try { return await acao(); }
        catch (KeyNotFoundException ex) { return NotFound(new { erro = ex.Message }); }
        catch (ConflitoGsupriException ex) { return Conflict(new { erro = ex.Message }); }
        catch (InvalidOperationException ex) { return BadRequest(new { erro = ex.Message }); }
        catch (DbUpdateConcurrencyException) { return Conflict(new { erro = "Atualização simultânea. Atualize a lista e tente de novo." }); }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException sql && sql.Number is 2601 or 2627 or 1205)
        { return Conflict(new { erro = "Outra pessoa acabou de confirmar este material. Atualize a lista." }); }
    }
}
