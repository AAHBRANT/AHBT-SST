using AAHBRANT.SST.Api.Autorizacao;
using AAHBRANT.SST.Application.ExigenciasCliente;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AAHBRANT.SST.Api.Controllers;

// Direito de Recusa da InterCement (31/12/2026). Usa as permissões da APR pelo mesmo motivo do PFACS: código novo
// ficaria travado até alguém marcar na matriz.
[ApiController]
[Route("api/direito-recusa")]
public class DireitoRecusaController(IMediator mediator) : ControllerBase
{
    public record EditarBody(RegistroDireitoRecusa Registro, string? Versao);
    public record GestaoBody(bool? RiscoProcede, bool? PossivelControlar, string? Recomendacoes, string? Avaliador, DateTime Data, string? Versao);
    public record SstBody(bool? AcaoAdequada, string? Comentarios, string? Avaliador, DateTime Data, string? Versao);
    public record EncerrarBody(bool? RiscoEliminado, bool? AindaExisteRisco, string? Responsavel, DateTime Data, string? Versao);
    public record DivulgarBody(DateTime Data, string? Forma);

    private async Task<IActionResult> Feito(IRequest comando, CancellationToken ct)
    {
        await mediator.Send(comando, ct);
        return NoContent();
    }

    [Authorize(Policy = "apr:ver")]
    [HttpGet("obras/{obraId:guid}")]
    public async Task<IActionResult> Listar(Guid obraId, CancellationToken ct) => Ok(await mediator.Send(new ListarDireitosRecusaQuery(obraId), ct));

    [Authorize(Policy = "apr:criar")]
    [HttpPost("obras/{obraId:guid}")]
    public async Task<IActionResult> Registrar(Guid obraId, RegistroDireitoRecusa registro, CancellationToken ct)
        => Ok(new { id = await mediator.Send(new SalvarDireitoRecusaCommand(null, obraId, registro, null), ct) });

    [Authorize(Policy = "apr:ver")]
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Obter(Guid id, CancellationToken ct) => Ok(await mediator.Send(new ObterDireitoRecusaQuery(id), ct));

    [Authorize(Policy = "apr:editar")]
    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Editar(Guid id, EditarBody b, CancellationToken ct)
    {
        await mediator.Send(new SalvarDireitoRecusaCommand(id, Guid.Empty, b.Registro, b.Versao), ct);
        return NoContent();
    }

    [Authorize(Policy = "apr:editar")]
    [HttpPut("{id:guid}/gestao")]
    public Task<IActionResult> Gestao(Guid id, GestaoBody b, CancellationToken ct)
        => Feito(new AvaliarGestaoDireitoRecusaCommand(id, b.RiscoProcede, b.PossivelControlar, b.Recomendacoes, b.Avaliador, b.Data, b.Versao ?? ""), ct);

    // As duas políticas valem juntas: editar na obra e ser Técnico, Engenheiro de Segurança ou Administrador.
    [Authorize(Policy = "apr:editar")]
    [Authorize(Policy = PoliticasAutorizacao.DecisorDeSugestoes)]
    [HttpPut("{id:guid}/seguranca")]
    public Task<IActionResult> Seguranca(Guid id, SstBody b, CancellationToken ct)
        => Feito(new AvaliarSstDireitoRecusaCommand(id, b.AcaoAdequada, b.Comentarios, b.Avaliador, b.Data, b.Versao ?? ""), ct);

    [Authorize(Policy = "apr:editar")]
    [HttpPut("{id:guid}/encerramento")]
    public Task<IActionResult> Encerrar(Guid id, EncerrarBody b, CancellationToken ct)
        => Feito(new EncerrarDireitoRecusaCommand(id, b.RiscoEliminado, b.AindaExisteRisco, b.Responsavel, b.Data, b.Versao ?? ""), ct);

    [Authorize(Policy = "apr:editar")]
    [HttpPut("{id:guid}/divulgacao")]
    public Task<IActionResult> Divulgar(Guid id, DivulgarBody b, CancellationToken ct) => Feito(new DivulgarDireitoRecusaCommand(id, b.Data, b.Forma), ct);

    [Authorize(Policy = "apr:editar")]
    [HttpPut("{id:guid}/assinado")]
    [RequestSizeLimit(22_000_000)]
    public async Task<IActionResult> Anexar(Guid id, IFormFile? arquivo, CancellationToken ct)
    {
        ArquivoExigencia? a = null;
        if (arquivo is not null)
        {
            await using var m = new MemoryStream();
            await arquivo.CopyToAsync(m, ct);
            a = new(arquivo.FileName, arquivo.ContentType, m.ToArray());
        }
        return await Feito(new AnexarAssinadoDireitoRecusaCommand(id, a), ct);
    }

    [Authorize(Policy = "apr:ver")]
    [HttpGet("{id:guid}/assinado")]
    public async Task<IActionResult> BaixarAssinado(Guid id, CancellationToken ct)
    {
        var a = await mediator.Send(new BaixarAssinadoDireitoRecusaQuery(id), ct);
        return File(a.Conteudo, a.ContentType, a.Nome);
    }

    [Authorize(Policy = PoliticasAutorizacao.SomenteAdministrador)]
    [HttpDelete("{id:guid}")]
    public Task<IActionResult> Excluir(Guid id, CancellationToken ct) => Feito(new ExcluirDireitoRecusaCommand(id), ct);

    [Authorize(Policy = "apr:ver")]
    [HttpGet("{id:guid}/pdf/{tipo}")]
    public async Task<IActionResult> Pdf(Guid id, PdfDireitoRecusa tipo, CancellationToken ct)
    {
        var a = await mediator.Send(new ExportarDireitoRecusaPdfQuery(id, tipo), ct);
        return File(a.Conteudo, a.ContentType, a.Nome);
    }
}
