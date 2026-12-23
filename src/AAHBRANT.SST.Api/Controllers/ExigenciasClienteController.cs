using AAHBRANT.SST.Api.Autorizacao;
using AAHBRANT.SST.Application.ExigenciasCliente;
using AAHBRANT.SST.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AAHBRANT.SST.Api.Controllers;

// Exigências de SSMA da InterCement (22/12/2026). Usa as permissões de Não Conformidade de propósito: é o
// mesmo público (técnico, engenheiro, QSMS) e um código novo ficaria travado até alguém marcar na matriz.
[ApiController]
[Route("api/exigencias-cliente")]
public class ExigenciasClienteController(IMediator mediator) : ControllerBase
{
    public record AtivacaoBody(bool Ativa, DateTime? Desde);

    [Authorize(Policy = "organizacional:editar")]
    [HttpPut("obras/{obraId:guid}/ativacao")]
    public async Task<IActionResult> Ativacao(Guid obraId, AtivacaoBody body, CancellationToken ct)
    {
        await mediator.Send(new DefinirExigenciasInterCementCommand(obraId, body.Ativa, body.Desde), ct);
        return NoContent();
    }

    [Authorize(Policy = "nc:ver")]
    [HttpGet("infracoes")]
    public async Task<IActionResult> Infracoes(CancellationToken ct) => Ok(await mediator.Send(new ListarInfracoesClienteQuery(), ct));

    [Authorize(Policy = "nc:ver")]
    [HttpGet("obras/{obraId:guid}/documentos")]
    public async Task<IActionResult> Documentos(Guid obraId, CancellationToken ct) => Ok(await mediator.Send(new ListarDocumentosExigenciaQuery(obraId), ct));

    [Authorize(Policy = "nc:criar")]
    [HttpPost("obras/{obraId:guid}/documentos")]
    [RequestSizeLimit(22_000_000)]
    public async Task<IActionResult> CriarDocumento(Guid obraId, [FromForm] DocumentoBody b, CancellationToken ct)
        => Ok(new { id = await mediator.Send(await b.ParaComando(null, obraId, ct), ct) });

    [Authorize(Policy = "nc:editar")]
    [HttpPut("obras/{obraId:guid}/documentos/{id:guid}")]
    [RequestSizeLimit(22_000_000)]
    public async Task<IActionResult> EditarDocumento(Guid obraId, Guid id, [FromForm] DocumentoBody b, CancellationToken ct)
        => Ok(new { id = await mediator.Send(await b.ParaComando(id, obraId, ct), ct) });

    [Authorize(Policy = PoliticasAutorizacao.SomenteAdministrador)]
    [HttpDelete("documentos/{id:guid}")]
    public async Task<IActionResult> ExcluirDocumento(Guid id, CancellationToken ct)
    {
        await mediator.Send(new ExcluirDocumentoExigenciaCommand(id), ct);
        return NoContent();
    }

    [Authorize(Policy = "nc:ver")]
    [HttpGet("documentos/{id:guid}/arquivo")]
    public Task<IActionResult> ArquivoDocumento(Guid id, CancellationToken ct) => Baixar(id, false, ct);

    [Authorize(Policy = "nc:ver")]
    [HttpGet("obras/{obraId:guid}/competencias")]
    public async Task<IActionResult> Competencias(Guid obraId, CancellationToken ct) => Ok(await mediator.Send(new ListarCompetenciasExigenciaQuery(obraId), ct));

    public record CompetenciaBody(SituacaoBancoDoc Situacao, DateTime? DataEnvio, string? MotivoReprovacao, string? Observacoes);

    [Authorize(Policy = "nc:editar")]
    [HttpPut("obras/{obraId:guid}/competencias/{ano:int}/{mes:int}")]
    public async Task<IActionResult> AtualizarCompetencia(Guid obraId, int ano, int mes, CompetenciaBody b, CancellationToken ct)
    {
        await mediator.Send(new AtualizarCompetenciaExigenciaCommand(obraId, ano, mes, b.Situacao, b.DataEnvio, b.MotivoReprovacao, b.Observacoes), ct);
        return NoContent();
    }

    [Authorize(Policy = "nc:ver")]
    [HttpGet("obras/{obraId:guid}/desvios")]
    public async Task<IActionResult> Desvios(Guid obraId, CancellationToken ct) => Ok(await mediator.Send(new ListarDesviosExigenciaQuery(obraId), ct));

    [Authorize(Policy = "nc:criar")]
    [HttpPost("obras/{obraId:guid}/desvios")]
    [RequestSizeLimit(22_000_000)]
    public async Task<IActionResult> CriarDesvio(Guid obraId, [FromForm] DesvioBody b, CancellationToken ct)
        => Ok(new { id = await mediator.Send(await b.ParaComando(null, obraId, ct), ct) });

    [Authorize(Policy = "nc:editar")]
    [HttpPut("obras/{obraId:guid}/desvios/{id:guid}")]
    [RequestSizeLimit(22_000_000)]
    public async Task<IActionResult> EditarDesvio(Guid obraId, Guid id, [FromForm] DesvioBody b, CancellationToken ct)
        => Ok(new { id = await mediator.Send(await b.ParaComando(id, obraId, ct), ct) });

    [Authorize(Policy = PoliticasAutorizacao.SomenteAdministrador)]
    [HttpDelete("desvios/{id:guid}")]
    public async Task<IActionResult> ExcluirDesvio(Guid id, CancellationToken ct)
    {
        await mediator.Send(new ExcluirDesvioExigenciaCommand(id), ct);
        return NoContent();
    }

    [Authorize(Policy = "nc:ver")]
    [HttpGet("desvios/{id:guid}/evidencia")]
    public Task<IActionResult> ArquivoDesvio(Guid id, CancellationToken ct) => Baixar(id, true, ct);

    private async Task<IActionResult> Baixar(Guid id, bool desvio, CancellationToken ct)
    {
        var a = await mediator.Send(new ObterArquivoExigenciaQuery(id, desvio), ct);
        return a is null ? NotFound() : File(a.Conteudo, a.ContentType, a.Nome);
    }

    private static async Task<ArquivoExigencia?> LerAsync(IFormFile? f, CancellationToken ct)
    {
        if (f is null) return null;
        await using var m = new MemoryStream();
        await f.CopyToAsync(m, ct);
        return new ArquivoExigencia(f.FileName, f.ContentType, m.ToArray());
    }

    public class DocumentoBody
    {
        public TipoDocumentoExigencia Tipo { get; set; }
        public string? Titulo { get; set; }
        public string? Numero { get; set; }
        public string? ResponsavelTecnico { get; set; }
        public DateTime? DataEmissao { get; set; }
        public DateTime? DataValidade { get; set; }
        public SituacaoBancoDoc Situacao { get; set; } = SituacaoBancoDoc.NaoEnviado;
        public DateTime? DataEnvio { get; set; }
        public string? MotivoReprovacao { get; set; }
        public string? Observacoes { get; set; }
        public IFormFile? Arquivo { get; set; }

        internal async Task<SalvarDocumentoExigenciaCommand> ParaComando(Guid? id, Guid obraId, CancellationToken ct) => new(id, obraId, Tipo,
            Titulo ?? "", Numero, ResponsavelTecnico, DataEmissao, DataValidade, Situacao, DataEnvio, MotivoReprovacao, Observacoes, await LerAsync(Arquivo, ct));
    }

    public class DesvioBody
    {
        public OrigemDesvioCliente Origem { get; set; }
        public string? Codigo { get; set; }
        public NivelDesvioCliente? NivelComite { get; set; }
        public DateTime DataConstatacao { get; set; }
        public string? Local { get; set; }
        public string? Descricao { get; set; }
        public string? MedidaImediata { get; set; }
        public DateTime? DataNotificacao { get; set; }
        public DateTime? DataDefesa { get; set; }
        public string? Defesa { get; set; }
        public ResultadoDesvioCliente Resultado { get; set; } = ResultadoDesvioCliente.EmAnalise;
        public DateTime? DataComunicacao { get; set; }
        public string? ComunicadoA { get; set; }
        public IFormFile? Evidencia { get; set; }

        internal async Task<SalvarDesvioExigenciaCommand> ParaComando(Guid? id, Guid obraId, CancellationToken ct) => new(id, obraId, Origem,
            Codigo ?? "", NivelComite, DataConstatacao, Local, Descricao ?? "", MedidaImediata, DataNotificacao, DataDefesa, Defesa, Resultado,
            DataComunicacao, ComunicadoA, await LerAsync(Evidencia, ct));
    }
}
