using AAHBRANT.SST.Application.IntegracaoGsupri;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AAHBRANT.SST.Api.Controllers;

// "EPI a caminho" na aba Estoque: pedidos em aberto do G-NESIS lidos pelo Worker. Somente leitura.
[ApiController]
[Route("api/integracoes/gnesis/pedidos")]
public class PedidosGNesisController(IPedidosGNesisService service) : ControllerBase
{
    [Authorize(Policy = "epi:ver")]
    [HttpGet("obra/{obraId:guid}")]
    public async Task<IActionResult> ListarPorObra(Guid obraId, CancellationToken ct)
    {
        try { return Ok(await service.ListarPorObraAsync(obraId, ct)); }
        catch (KeyNotFoundException ex) { return NotFound(new { erro = ex.Message }); }
    }
}
