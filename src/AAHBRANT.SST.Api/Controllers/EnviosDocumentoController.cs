using AAHBRANT.SST.Application.EnviosDocumento;
using AAHBRANT.SST.Domain.Entidades;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AAHBRANT.SST.Api.Controllers;

// Contatos fixos da obra e envio manual de documentos (09/12/2026). Fica fora de ObrasController e
// AcidentesController para concentrar o "envio de documentos" (depois: relatórios, DDS, inspeções).
// Escopo por obra: filtro global do SstDbContext em ContatoObra/EnvioDocumento/Obra/Acidente.
[ApiController]
public class EnviosDocumentoController : ControllerBase
{
    private readonly IMediator _mediator;

    public EnviosDocumentoController(IMediator mediator) => _mediator = mediator;

    [Authorize(Policy = "acidente:ver")]
    [HttpGet("api/acidentes/{id:guid}/envios")]
    public async Task<IActionResult> ObterEnvioOcorrencia(Guid id, CancellationToken ct)
    {
        var painel = await _mediator.Send(new ObterEnvioOcorrenciaQuery(id), ct);
        return painel is null ? NotFound() : Ok(painel);
    }

    [Authorize(Policy = "acidente:editar")]
    [HttpPost("api/acidentes/{id:guid}/envios")]
    public async Task<IActionResult> EnviarOcorrencia(Guid id, EnviarOcorrenciaRequestBody body, CancellationToken ct)
        => Ok(await _mediator.Send(new EnviarOcorrenciaCommand(id, body.ContatoIds ?? new(), body.Mensagem,
            User.FindFirst("oid")?.Value ?? User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value,
            NomeUsuario()), ct));

    private string? NomeUsuario() => User.FindFirst("name")?.Value;
}

public record EnviarOcorrenciaRequestBody(List<Guid>? ContatoIds, string? Mensagem);
