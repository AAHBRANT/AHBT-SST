using AAHBRANT.SST.Api.Autorizacao;
using AAHBRANT.SST.Application.ExigenciasCliente;
using AAHBRANT.SST.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AAHBRANT.SST.Api.Controllers;

// PFACS da InterCement (30/12/2026). Usa as permissões da APR de propósito: é o mesmo público (o formulário
// substitui a análise de risco da tarefa) e um código novo ficaria travado até alguém marcar na matriz.
[ApiController]
[Route("api/pfacs")]
public class PfacsController(IMediator mediator) : ControllerBase
{
    public record CriarBody(Guid? AtividadeId, string? AtividadeNome, Guid? CopiarDeId);
    public record SalvarBody(string? AtividadeNome, string? Area, string? Equipamento, bool Rotineira, int Revisao, DateTime DataElaboracao,
        DateTime? DataVencimento, ConteudoPfacs Conteudo, string? Versao);
    public record SugestaoBody(List<Guid>? TrabalhadorIds, List<string>? AtividadesCriticas);

    [Authorize(Policy = "apr:ver")]
    [HttpGet("obras/{obraId:guid}")]
    public async Task<IActionResult> Listar(Guid obraId, CancellationToken ct) => Ok(await mediator.Send(new ListarPfacsQuery(obraId), ct));

    [Authorize(Policy = "apr:criar")]
    [HttpPost("obras/{obraId:guid}")]
    public async Task<IActionResult> Criar(Guid obraId, CriarBody b, CancellationToken ct)
        => Ok(new { id = await mediator.Send(new CriarPfacsCommand(obraId, b.AtividadeId, b.AtividadeNome, b.CopiarDeId), ct) });

    [Authorize(Policy = "apr:ver")]
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Obter(Guid id, CancellationToken ct) => Ok(await mediator.Send(new ObterPfacsQuery(id), ct));

    [Authorize(Policy = "apr:editar")]
    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Salvar(Guid id, SalvarBody b, CancellationToken ct)
    {
        await mediator.Send(new SalvarPfacsCommand(id, b.AtividadeNome ?? "", b.Area, b.Equipamento, b.Rotineira, b.Revisao, b.DataElaboracao,
            b.DataVencimento, b.Conteudo, b.Versao ?? ""), ct);
        return NoContent();
    }

    [Authorize(Policy = "apr:editar")]
    [HttpPost("{id:guid}/sugestao")]
    public async Task<IActionResult> Sugerir(Guid id, SugestaoBody b, CancellationToken ct)
        => Ok(await mediator.Send(new SugerirPfacsQuery(id, b.TrabalhadorIds ?? new(), b.AtividadesCriticas ?? new()), ct));

    [Authorize(Policy = PoliticasAutorizacao.SomenteAdministrador)]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Excluir(Guid id, CancellationToken ct)
    {
        await mediator.Send(new ExcluirPfacsCommand(id), ct);
        return NoContent();
    }

    [Authorize(Policy = "apr:editar")]
    [HttpPost("{id:guid}/anexos")]
    [RequestSizeLimit(22_000_000)]
    public async Task<IActionResult> Anexar(Guid id, [FromForm] TipoAnexoPfacs tipo, IFormFile? arquivo, CancellationToken ct)
    {
        ArquivoExigencia? a = null;
        if (arquivo is not null)
        {
            await using var m = new MemoryStream();
            await arquivo.CopyToAsync(m, ct);
            a = new(arquivo.FileName, arquivo.ContentType, m.ToArray());
        }
        return Ok(new { id = await mediator.Send(new AnexarPfacsCommand(id, tipo, a), ct) });
    }

    [Authorize(Policy = PoliticasAutorizacao.SomenteAdministrador)]
    [HttpDelete("{id:guid}/anexos/{anexoId:guid}")]
    public async Task<IActionResult> RemoverAnexo(Guid id, Guid anexoId, CancellationToken ct)
    {
        await mediator.Send(new RemoverAnexoPfacsCommand(id, anexoId), ct);
        return NoContent();
    }

    [Authorize(Policy = "apr:ver")]
    [HttpGet("{id:guid}/anexos/{anexoId:guid}")]
    public async Task<IActionResult> BaixarAnexo(Guid id, Guid anexoId, CancellationToken ct)
    {
        var a = await mediator.Send(new BaixarAnexoPfacsQuery(id, anexoId), ct);
        return File(a.Conteudo, a.ContentType, a.Nome);
    }

    [Authorize(Policy = "apr:ver")]
    [HttpGet("{id:guid}/pdf")]
    public async Task<IActionResult> Pdf(Guid id, CancellationToken ct)
    {
        var a = await mediator.Send(new ExportarPfacsPdfQuery(id), ct);
        return File(a.Conteudo, a.ContentType, a.Nome);
    }
}
