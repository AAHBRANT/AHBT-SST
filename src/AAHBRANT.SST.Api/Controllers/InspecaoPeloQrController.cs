using System.Security.Claims;
using AAHBRANT.SST.Application.Inspecoes.Adesivo;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AAHBRANT.SST.Api.Controllers;

// Botão "Realizar inspeção" da página pública do QR: só para o Técnico de Segurança da obra do item.
[ApiController]
[Authorize(Policy = "inspecao:criar")]
[Route("api/inspecao-pelo-qr")]
public class InspecaoPeloQrController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly IWebHostEnvironment _environment;

    public InspecaoPeloQrController(IMediator mediator, IWebHostEnvironment environment)
    {
        _mediator = mediator;
        _environment = environment;
    }

    private string? AzureAdObjectId
    {
        get
        {
            var oid = User.FindFirst("oid")?.Value ?? User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            return string.IsNullOrWhiteSpace(oid) && _environment.IsDevelopment() ? "dev-local-user" : oid;
        }
    }

    [HttpGet("{uid}")]
    public async Task<IActionResult> Pode(string uid, CancellationToken ct)
        => Ok(new { pode = await _mediator.Send(new PodeInspecionarPeloQrQuery(uid, AzureAdObjectId), ct) });

    [HttpPost("{uid}")]
    public async Task<IActionResult> Iniciar(string uid, CancellationToken ct)
        => await _mediator.Send(new IniciarInspecaoPeloQrCommand(uid, AzureAdObjectId), ct) is { } inspecao
            ? Ok(inspecao)
            : StatusCode(StatusCodes.Status403Forbidden, new { erro = "Só o Técnico de Segurança desta obra realiza a inspeção pelo QR Code." });
}
