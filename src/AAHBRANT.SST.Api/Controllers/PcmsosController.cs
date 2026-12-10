using AAHBRANT.SST.Api.Autorizacao;
using AAHBRANT.SST.Application.Pcmsos.Commands;
using AAHBRANT.SST.Application.Pcmsos.Queries;
using AAHBRANT.SST.Application.Pcmsos.Revisoes;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace AAHBRANT.SST.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class PcmsosController : ControllerBase
{
    private readonly IMediator _mediator;

    public PcmsosController(IMediator mediator) => _mediator = mediator;

    [Authorize(Policy = "pcmso:ver")]
    [HttpGet]
    public async Task<IActionResult> Listar([FromQuery] Guid? obraId, CancellationToken ct)
        => Ok(await _mediator.Send(new ListarPcmsosQuery(obraId), ct));

    [Authorize(Policy = "pcmso:ver")]
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> ObterPorId(Guid id, CancellationToken ct)
    {
        var pcmso = await _mediator.Send(new ObterPcmsoPorIdQuery(id), ct);
        return pcmso is null ? NotFound() : Ok(pcmso);
    }

    [Authorize(Policy = "pcmso:criar")]
    [HttpPost]
    public async Task<IActionResult> Criar(CriarPcmsoCommand command, CancellationToken ct)
    {
        var id = await _mediator.Send(command, ct);
        return CreatedAtAction(nameof(ObterPorId), new { id }, new { id });
    }

    [Authorize(Policy = "pcmso:editar")]
    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Atualizar(Guid id, AtualizarPcmsoCommand command, CancellationToken ct)
    {
        if (id != command.Id) return BadRequest("Id da rota difere do corpo da requisição.");
        await _mediator.Send(command, ct);
        return NoContent();
    }

    [Authorize(Policy = "pcmso:editar")]
    [HttpPost("{id:guid}/documento")]
    [RequestSizeLimit(21_000_000)]
    public async Task<IActionResult> AnexarDocumento(Guid id, [FromForm] AnexarDocumentoPcmsoRequestBody body, CancellationToken ct)
    {
        await using var stream = new MemoryStream();
        await body.Arquivo.CopyToAsync(stream, ct);

        await _mediator.Send(new AnexarDocumentoPcmsoCommand(id, stream.ToArray(), body.Arquivo.ContentType), ct);
        return NoContent();
    }

    [Authorize(Policy = "pcmso:ver")]
    [HttpGet("{id:guid}/documento")]
    public async Task<IActionResult> ObterDocumento(Guid id, CancellationToken ct)
    {
        var documento = await _mediator.Send(new ObterDocumentoPcmsoQuery(id), ct);
        return documento is null ? NotFound() : File(documento.Conteudo, documento.ContentType);
    }

    [Authorize(Policy = "pcmso:ver")]
    [HttpGet("{id:guid}/revisoes")]
    public async Task<IActionResult> ListarRevisoes(Guid id, CancellationToken ct)
        => Ok(await _mediator.Send(new ListarPcmsoRevisoesQuery(id), ct));

    // "Nova revisão" (10/10/2026): anexa o PDF de uma revisão nova sem apagar o anterior.
    [Authorize(Policy = "pcmso:editar")]
    [HttpPost("{id:guid}/revisoes")]
    [RequestSizeLimit(21_000_000)]
    public async Task<IActionResult> NovaRevisao(Guid id, [FromForm] NovaRevisaoRequestBody body, CancellationToken ct)
    {
        await using var stream = new MemoryStream();
        await body.Arquivo.CopyToAsync(stream, ct);
        var revisaoId = await _mediator.Send(new NovaRevisaoPcmsoCommand(
            id, body.NumeroRevisao, body.DataRevisao, body.Motivo,
            stream.ToArray(), body.Arquivo.ContentType, body.Arquivo.FileName), ct);
        return Ok(new { id = revisaoId });
    }

    [Authorize(Policy = "pcmso:ver")]
    [HttpGet("revisoes/{revisaoId:guid}/documento")]
    public async Task<IActionResult> ObterDocumentoRevisao(Guid revisaoId, CancellationToken ct)
    {
        var documento = await _mediator.Send(new ObterDocumentoRevisaoPcmsoQuery(revisaoId), ct);
        return documento is null ? NotFound() : File(documento.Conteudo, documento.ContentType, documento.NomeArquivo);
    }

    [Authorize(Policy = PoliticasAutorizacao.SomenteAdministrador)]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Excluir(Guid id, CancellationToken ct)
    {
        await _mediator.Send(new ExcluirPcmsoCommand(id), ct);
        return NoContent();
    }
}

public class AnexarDocumentoPcmsoRequestBody
{
    public IFormFile Arquivo { get; set; } = null!;
}
