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

    [Authorize(Policy = "organizacional:ver")]
    [HttpGet("api/obras/{obraId:guid}/contatos")]
    public async Task<IActionResult> ListarContatos(Guid obraId, CancellationToken ct)
        => Ok(await _mediator.Send(new ListarContatosObraQuery(obraId), ct));

    [Authorize(Policy = "organizacional:ver")]
    [HttpGet("api/obras/{obraId:guid}/contatos/sugestoes")]
    public async Task<IActionResult> ListarSugestoesContatos(Guid obraId, CancellationToken ct)
        => Ok(await _mediator.Send(new ListarSugestoesContatoObraQuery(obraId), ct));

    [Authorize(Policy = "organizacional:editar")]
    [HttpPost("api/obras/{obraId:guid}/contatos")]
    public async Task<IActionResult> CriarContato(Guid obraId, SalvarContatoObraRequestBody body, CancellationToken ct)
        => Ok(await _mediator.Send(body.ParaComando(obraId, null, NomeUsuario()), ct));

    [Authorize(Policy = "organizacional:editar")]
    [HttpPut("api/obras/{obraId:guid}/contatos/{contatoId:guid}")]
    public async Task<IActionResult> AtualizarContato(Guid obraId, Guid contatoId, SalvarContatoObraRequestBody body, CancellationToken ct)
        => Ok(await _mediator.Send(body.ParaComando(obraId, contatoId, NomeUsuario()), ct));

    [Authorize(Policy = "organizacional:editar")]
    [HttpDelete("api/obras/{obraId:guid}/contatos/{contatoId:guid}")]
    public async Task<IActionResult> RemoverContato(Guid obraId, Guid contatoId, CancellationToken ct)
    {
        await _mediator.Send(new RemoverContatoObraCommand(obraId, contatoId), ct);
        return NoContent();
    }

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

public record SalvarContatoObraRequestBody(
    PapelContatoObra Papel,
    string Nome,
    string? Cargo,
    string? WhatsApp,
    string? Email,
    bool RecebeOcorrencias,
    bool RecebeRelatorios,
    bool RecebeDds,
    bool RecebeInspecoes,
    CanalPreferidoContato CanalPreferido,
    string? SubstitutoNome,
    string? SubstitutoWhatsApp,
    string? SubstitutoEmail,
    bool ConsentimentoWhatsApp)
{
    public SalvarContatoObraCommand ParaComando(Guid obraId, Guid? id, string? registradoPor) => new(
        obraId, id, Papel, Nome ?? string.Empty, Cargo, WhatsApp, Email, RecebeOcorrencias, RecebeRelatorios, RecebeDds, RecebeInspecoes,
        CanalPreferido, SubstitutoNome, SubstitutoWhatsApp, SubstitutoEmail, ConsentimentoWhatsApp, registradoPor);
}
