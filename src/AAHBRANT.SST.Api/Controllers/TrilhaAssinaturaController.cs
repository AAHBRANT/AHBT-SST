using AAHBRANT.SST.Application.Assinatura;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace AAHBRANT.SST.Api.Controllers;

// Trilha de assinatura dos avisos de WhatsApp (09/12/2026). A leitura respeita o escopo por obra (filtro global).
[ApiController]
[Authorize]
public class TrilhaAssinaturaController : ControllerBase
{
    private readonly IMediator _mediator;

    public TrilhaAssinaturaController(IMediator mediator) => _mediator = mediator;

    [HttpGet("api/assinaturas/trilha/{entidadeTipo}/{entidadeId:guid}")]
    public async Task<IActionResult> Obter(string entidadeTipo, Guid entidadeId, CancellationToken ct)
        => Ok(await _mediator.Send(new ObterTrilhaAssinaturaQuery(entidadeTipo, entidadeId), ct));

    [Authorize(Policy = "organizacional:editar")]
    [HttpPost("api/assinaturas/trilha/envios/{rastreioId:guid}/reenviar")]
    public async Task<IActionResult> Reenviar(Guid rastreioId, CancellationToken ct)
        => Ok(new { enviados = await _mediator.Send(new ReenviarAvisoAssinaturaCommand(rastreioId), ct) });

    // Botão "Enviar para assinatura no WhatsApp" (10/12/2026): quem pode receber e o envio.
    [HttpGet("api/assinaturas/whatsapp/{entidadeTipo}/{entidadeId:guid}/contatos")]
    public async Task<IActionResult> ContatosWhatsApp(string entidadeTipo, Guid entidadeId, CancellationToken ct)
        => Ok(await _mediator.Send(new ListarContatosAssinaturaWhatsAppQuery(entidadeTipo, entidadeId), ct));

    [Authorize(Policy = "acidente:editar")]
    [HttpPost("api/assinaturas/whatsapp/{entidadeTipo}/{entidadeId:guid}/enviar")]
    public async Task<IActionResult> EnviarWhatsApp(string entidadeTipo, Guid entidadeId, [FromBody] EnviarAssinaturaWhatsAppBody body, CancellationToken ct)
        => Ok(new { enviados = await _mediator.Send(new EnviarAssinaturaWhatsAppCommand(entidadeTipo, entidadeId, body.ContatoIds ?? new()), ct) });

    public record EnviarAssinaturaWhatsAppBody(List<Guid>? ContatoIds);

    // Chamado pela tela quando a pessoa chega pelo botão do WhatsApp (?wa=token). Sem login: o token já é
    // aleatório e só marca "abriu o link"; sempre 204 para não revelar se o token existe.
    [AllowAnonymous]
    [EnableRateLimiting("publico")]
    [HttpPost("api/whatsapp/clique/{token}")]
    public async Task<IActionResult> Clique(string token, CancellationToken ct)
    {
        await _mediator.Send(new RegistrarCliqueWhatsAppCommand(token), ct);
        return NoContent();
    }
}
