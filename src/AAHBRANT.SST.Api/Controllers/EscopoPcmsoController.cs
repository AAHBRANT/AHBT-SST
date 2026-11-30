using AAHBRANT.SST.Api.Autorizacao;
using AAHBRANT.SST.Application.EscopoPcmso;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AAHBRANT.SST.Api.Controllers;

// Escopo para o médico elaborar o PCMSO (21/10), montado a partir do PGR vigente da obra.
[ApiController]
[Route("api/escopo-pcmso")]
public class EscopoPcmsoController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly IUsuarioAtualResolver _usuarioAtual;

    public EscopoPcmsoController(IMediator mediator, IUsuarioAtualResolver usuarioAtual)
    {
        _mediator = mediator;
        _usuarioAtual = usuarioAtual;
    }

    [Authorize(Policy = "pcmso:ver")]
    [HttpGet("obras/{obraId:guid}")]
    public async Task<IActionResult> Obter(Guid obraId, CancellationToken ct)
    {
        var escopo = await _mediator.Send(new ObterEscopoPcmsoQuery(obraId), ct);
        return escopo is null ? NotFound() : Ok(escopo);
    }

    [Authorize(Policy = "pcmso:ver")]
    [HttpGet("obras/{obraId:guid}/pdf")]
    public async Task<IActionResult> Pdf(Guid obraId, CancellationToken ct)
    {
        var pdf = await _mediator.Send(new ExportarEscopoPcmsoPdfQuery(obraId), ct);
        return pdf is null ? NotFound() : File(pdf, "application/pdf", $"escopo-pcmso-{obraId}.pdf");
    }

    [Authorize(Policy = "pcmso:editar")]
    [HttpPost("obras/{obraId:guid}/enviar")]
    public async Task<IActionResult> Enviar(Guid obraId, EnviarEscopoPcmsoRequest corpo, CancellationToken ct)
    {
        await _mediator.Send(new EnviarEscopoPcmsoCommand(obraId, corpo.EmailMedico, corpo.NomeMedico, corpo.Mensagem,
            User.FindFirst("name")?.Value), ct);
        return NoContent();
    }

    // Aba "PGR × PCMSO" do PCMSO (30/11/2026): mudanças da última revisão do PGR, parecer da IA e divergências de hoje.
    // Substitui o antigo "comparativo" (sub-aba removida de Saúde Ocupacional).
    [Authorize(Policy = "pcmso:ver")]
    [HttpGet("obras/{obraId:guid}/impacto-pgr")]
    public async Task<IActionResult> ImpactoPgr(Guid obraId, CancellationToken ct)
    {
        var dto = await _mediator.Send(new ObterImpactoPcmsoObraQuery(obraId), ct);
        return dto is null ? NotFound() : Ok(dto);
    }

    // Coluna "Em relação ao PGR" da lista de PCMSOs e obras com PGR vigente sem PCMSO.
    [Authorize(Policy = "pcmso:ver")]
    [HttpGet("impactos-pgr")]
    public async Task<IActionResult> SituacoesImpactoPgr(CancellationToken ct)
        => Ok(await _mediator.Send(new ListarSituacoesImpactoPcmsoQuery(), ct));

    [Authorize(Policy = "pcmso:ver")]
    [HttpPost("impactos-pgr/{id:guid}/parecer-ia")]
    public async Task<IActionResult> GerarParecerIa(Guid id, CancellationToken ct)
        => Ok(await _mediator.Send(new GerarParecerIaImpactoPcmsoCommand(id), ct));

    // Só o Engenheiro de Segurança confirma que a revisão do PGR não afeta o PCMSO.
    [Authorize(Policy = PoliticasAutorizacao.SomenteEngenheiroSeguranca)]
    [HttpPost("impactos-pgr/{id:guid}/confirmar-sem-impacto")]
    public async Task<IActionResult> ConfirmarSemImpacto(Guid id, ConfirmarSemImpactoRequest corpo, CancellationToken ct)
    {
        var usuarioId = await _usuarioAtual.ObterIdAsync(User, ct);
        await _mediator.Send(new ConfirmarSemImpactoPcmsoCommand(id, corpo.Justificativa, usuarioId, User.FindFirst("name")?.Value), ct);
        return NoContent();
    }

    [Authorize(Policy = "pcmso:editar")]
    [HttpPost("impactos-pgr/{id:guid}/enviar")]
    public async Task<IActionResult> EnviarMudancas(Guid id, EnviarEscopoPcmsoRequest corpo, CancellationToken ct)
    {
        await _mediator.Send(new EnviarMudancasPcmsoMedicoCommand(id, corpo.EmailMedico, corpo.NomeMedico, corpo.Mensagem,
            User.FindFirst("name")?.Value), ct);
        return NoContent();
    }

    // Rascunho do PCMSO a partir do PGR vigente: só funções e riscos, sem exames. Recusa se já houver PCMSO ativo.
    [Authorize(Policy = "pcmso:criar")]
    [HttpPost("obras/{obraId:guid}/rascunho")]
    public async Task<IActionResult> CriarRascunho(Guid obraId, CancellationToken ct)
        => Ok(new { id = await _mediator.Send(new CriarRascunhoPcmsoDoPgrCommand(obraId), ct) });
}

public class EnviarEscopoPcmsoRequest
{
    public string EmailMedico { get; set; } = string.Empty;
    public string? NomeMedico { get; set; }
    public string? Mensagem { get; set; }
}

public class ConfirmarSemImpactoRequest
{
    public string Justificativa { get; set; } = string.Empty;
}
