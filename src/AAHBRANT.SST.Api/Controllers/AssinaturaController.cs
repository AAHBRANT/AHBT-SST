using AAHBRANT.SST.Application.Assinatura;
using AAHBRANT.SST.Application.Assinatura.Commands;
using AAHBRANT.SST.Application.Assinatura.Queries;
using AAHBRANT.SST.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace AAHBRANT.SST.Api.Controllers;

// Motor de Assinatura Eletrônica (docs/Motor-Assinatura-Eletronica.md §3/§5) — controller genérico,
// não específico de nenhum módulo: EntidadeTipo/EntidadeId identificam o documento de origem (ex.:
// "Dds"). A tela de quiosque (AssinarDdsPage.tsx) é a primeira consumidora, mas o mesmo controller
// serve Treinamento/EPI/APR/PT/Inspeções quando entrarem no motor.
[ApiController]
[Route("api/documentos")]
public class AssinaturaController : ControllerBase
{
    private readonly IMediator _mediator;

    public AssinaturaController(IMediator mediator) => _mediator = mediator;

    [Authorize(Policy = "assinatura:ver")]
    [HttpGet]
    public async Task<IActionResult> Obter([FromQuery] string entidadeTipo, [FromQuery] Guid entidadeId, CancellationToken ct)
    {
        var documento = await _mediator.Send(new ObterDocumentoQuery(entidadeTipo, entidadeId), ct);
        return documento is null ? NotFound() : Ok(documento);
    }

    // Sub-rota (não o [HttpGet] raiz acima, que já é usado por Obter com entidadeTipo/entidadeId
    // obrigatórios) — painel administrativo (docs/Motor-Assinatura-Eletronica.md §5, etapa 12).
    [Authorize(Policy = "assinatura:ver")]
    [HttpGet("listar")]
    public async Task<IActionResult> Listar(
        [FromQuery] string? entidadeTipo,
        [FromQuery] StatusDocumentoAssinatura? status,
        [FromQuery] DateTime? dataInicio,
        [FromQuery] DateTime? dataFim,
        CancellationToken ct)
    {
        var documentos = await _mediator.Send(new ListarDocumentosAssinaturaQuery(entidadeTipo, status, dataInicio, dataFim), ct);
        return Ok(documentos);
    }

    [Authorize(Policy = "assinatura:assinar")]
    [HttpPost]
    public async Task<IActionResult> Criar(CriarDocumentoAssinaturaCommand command, CancellationToken ct)
    {
        var id = await _mediator.Send(command, ct);
        return Ok(new { id });
    }

    // Assinatura em um clique do usuário logado (ex.: entregador de EPI assinando com a própria
    // sessão, sem crachá/PIN) — sem corpo de requisição, o TrabalhadorId é resolvido no handler a
    // partir do claim "oid" (mesmo padrão de VinculoAzureAdMiddleware/PermissaoAuthorizationHandler;
    // em dev com Entra ID desligado o claim não existe e o handler falha com mensagem amigável).
    [Authorize(Policy = "assinatura:assinar")]
    [HttpPost("{id:guid}/assinar/sessao")]
    public async Task<IActionResult> AssinarComSessaoLogada(Guid id, [FromBody] AssinarSessaoRequestBody? body, CancellationToken ct)
    {
        var azureAdObjectId = User.FindFirst("oid")?.Value ?? User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        var signatario = await _mediator.Send(new RegistrarAssinaturaSessaoLogadaCommand(id, azureAdObjectId, ObterIpCliente(), body?.Localizacao?.ParaDominio()), ct);
        return Ok(signatario);
    }

    // Geolocalização declarada pelo aparelho no momento da assinatura (log de assinaturas). Opcional:
    // clientes antigos não enviam e o log mostra "não informada".
    public record LocalizacaoAssinaturaBody(StatusLocalizacaoAssinatura Status, double? Latitude = null, double? Longitude = null, double? PrecisaoMetros = null)
    {
        public LocalizacaoAssinatura ParaDominio() => new(Status, Latitude, Longitude, PrecisaoMetros);
    }

    public record AssinarSessaoRequestBody(LocalizacaoAssinaturaBody? Localizacao = null);

    // Desafio + AssinaturaLeitura: leitura assinada pelo agente (o segredo não vem mais do navegador). Agentes
    // ainda não atualizados mandam SegredoDispositivo sem os dois (ver FutronicAutenticacaoStrategy).
    public record AutenticarBiometriaLocalRequestBody(Guid DispositivoId, string? SegredoDispositivo, Guid TrabalhadorId, double Score,
        byte[]? ImagemDigital = null, LocalizacaoAssinaturaBody? Localizacao = null, string? Desafio = null, string? AssinaturaLeitura = null);

    [Authorize(Policy = "assinatura:assinar")]
    [HttpPost("{id:guid}/autenticacao/biometria-local")]
    public async Task<ActionResult<DocumentoSignatarioDto>> AutenticarBiometriaLocal(Guid id, AutenticarBiometriaLocalRequestBody body, CancellationToken ct)
    {
        var resultado = await _mediator.Send(
            new RegistrarAssinaturaBiometriaLocalCommand(id, body.DispositivoId, body.SegredoDispositivo ?? string.Empty, body.TrabalhadorId, body.Score, ObterIpCliente(), body.ImagemDigital,
                body.Localizacao?.ParaDominio(), body.Desafio, body.AssinaturaLeitura), ct);
        return Ok(resultado);
    }

    public class AutenticarFacialRequestBody
    {
        public Guid ObraId { get; set; }
        public IFormFile Foto { get; set; } = null!;
        // Geolocalização (campos de formulário, mesmo padrão de "metadados" das fotos de DDS).
        public StatusLocalizacaoAssinatura? LocalizacaoStatus { get; set; }
        public double? Latitude { get; set; }
        public double? Longitude { get; set; }
        public double? PrecisaoMetros { get; set; }
        // Hora em que o aparelho tirou a foto (ISO 8601). Faz diferença quando a foto ficou na fila offline.
        public DateTime? CapturadaEm { get; set; }
    }

    [Authorize(Policy = "assinatura:assinar")]
    [HttpPost("{id:guid}/autenticacao/facial")]
    [RequestSizeLimit(6_000_000)]
    public async Task<ActionResult<DocumentoSignatarioDto>> AutenticarFacial(Guid id, [FromForm] AutenticarFacialRequestBody body, CancellationToken ct)
    {
        await using var stream = new MemoryStream();
        await body.Foto.CopyToAsync(stream, ct);
        try
        {
            var resultado = await _mediator.Send(
                new RegistrarAssinaturaFacialCommand(id, body.ObraId, stream.ToArray(), body.Foto.ContentType, ObterIpCliente(),
                    body.LocalizacaoStatus is { } status ? new LocalizacaoAssinatura(status, body.Latitude, body.Longitude, body.PrecisaoMetros) : null,
                    body.CapturadaEm), ct);
            return Ok(resultado);
        }
        catch (RejeicaoFacialException ex)
        {
            return BadRequest(new { erro = ex.Message, motivo = ex.Motivo.ToString() });
        }
    }

    // Fim do login (10/12/2026): técnico/engenheiro de segurança assina por facial EPI, devolução, uniforme, DDS
    // semanal (campo em "papelDdsSemanal"), inspeção e ocorrência. A obra do grupo de rostos sai do documento.
    public class AutenticarResponsavelFacialRequestBody
    {
        public IFormFile Foto { get; set; } = null!;
        public PapelAssinatura? PapelDdsSemanal { get; set; }
        public StatusLocalizacaoAssinatura? LocalizacaoStatus { get; set; }
        public double? Latitude { get; set; }
        public double? Longitude { get; set; }
        public double? PrecisaoMetros { get; set; }
        public DateTime? CapturadaEm { get; set; }
    }

    [Authorize(Policy = "assinatura:assinar")]
    [HttpPost("{id:guid}/responsavel/facial")]
    [RequestSizeLimit(6_000_000)]
    public async Task<ActionResult<DocumentoSignatarioDto>> AutenticarResponsavelFacial(Guid id, [FromForm] AutenticarResponsavelFacialRequestBody body, CancellationToken ct)
    {
        await using var stream = new MemoryStream();
        await body.Foto.CopyToAsync(stream, ct);
        try
        {
            var resultado = await _mediator.Send(
                new RegistrarAssinaturaResponsavelFacialCommand(id, stream.ToArray(), body.Foto.ContentType, body.PapelDdsSemanal, ObterIpCliente(),
                    body.LocalizacaoStatus is { } status ? new LocalizacaoAssinatura(status, body.Latitude, body.Longitude, body.PrecisaoMetros) : null,
                    body.CapturadaEm), ct);
            return Ok(resultado);
        }
        catch (RejeicaoFacialException ex)
        {
            return BadRequest(new { erro = ex.Message, motivo = ex.Motivo.ToString() });
        }
    }

    // Assinatura do técnico na Ordem de Serviço (16/11/2026): só biometria, em rotas próprias. O papel é fixo no
    // servidor (o corpo não aceita "papel") e quem pode assinar vem da regra da OS (instrutor da integração, ou técnico/
    // engenheiro de segurança da obra da OS). Mesmo corpo da biometria local comum.
    [Authorize(Policy = "assinatura:assinar")]
    [HttpPost("{id:guid}/tecnico-os/biometria-local")]
    public async Task<ActionResult<DocumentoSignatarioDto>> AutenticarTecnicoOsBiometriaLocal(Guid id, AutenticarBiometriaLocalRequestBody body, CancellationToken ct)
    {
        var resultado = await _mediator.Send(
            new RegistrarAssinaturaTecnicoOsBiometriaLocalCommand(id, body.DispositivoId, body.SegredoDispositivo ?? string.Empty, body.TrabalhadorId, body.Score, ObterIpCliente(), body.ImagemDigital,
                body.Localizacao?.ParaDominio(), body.Desafio, body.AssinaturaLeitura), ct);
        return Ok(resultado);
    }

    // Facial: a obra do grupo de rostos é a da OS (não vem do corpo), por isso não há "obraId" aqui.
    public class AutenticarTecnicoOsFacialRequestBody
    {
        public IFormFile Foto { get; set; } = null!;
        public StatusLocalizacaoAssinatura? LocalizacaoStatus { get; set; }
        public double? Latitude { get; set; }
        public double? Longitude { get; set; }
        public double? PrecisaoMetros { get; set; }
        public DateTime? CapturadaEm { get; set; }
    }

    [Authorize(Policy = "assinatura:assinar")]
    [HttpPost("{id:guid}/tecnico-os/facial")]
    [RequestSizeLimit(6_000_000)]
    public async Task<ActionResult<DocumentoSignatarioDto>> AutenticarTecnicoOsFacial(Guid id, [FromForm] AutenticarTecnicoOsFacialRequestBody body, CancellationToken ct)
    {
        await using var stream = new MemoryStream();
        await body.Foto.CopyToAsync(stream, ct);
        try
        {
            var resultado = await _mediator.Send(
                new RegistrarAssinaturaTecnicoOsFacialCommand(id, stream.ToArray(), body.Foto.ContentType, ObterIpCliente(),
                    body.LocalizacaoStatus is { } status ? new LocalizacaoAssinatura(status, body.Latitude, body.Longitude, body.PrecisaoMetros) : null,
                    body.CapturadaEm), ct);
            return Ok(resultado);
        }
        catch (RejeicaoFacialException ex)
        {
            return BadRequest(new { erro = ex.Message, motivo = ex.Motivo.ToString() });
        }
    }

    // IP para o audit trail jurídico do Cofre de Assinaturas — nunca aceito do corpo da requisição
    // (evidência não pode ser controlada pelo cliente). Não lê X-Forwarded-For na mão: o primeiro
    // valor do cabeçalho é controlado pelo cliente. O UseForwardedHeaders (Program.cs) já aplica o
    // IP acrescentado pelo ingress em RemoteIpAddress.
    private string? ObterIpCliente()
        => HttpContext.Connection.RemoteIpAddress?.ToString();

    public record ListarRegistrosTravadosRequestBody(string EntidadeTipo, List<Guid> Ids);

    // Quais registros da lista já estão travados pela assinatura (a tela esconde editar/excluir deles). Só
    // devolve ids que o próprio chamador mandou: não expõe nada além de "travado ou não".
    [Authorize]
    [HttpPost("registros-travados")]
    public async Task<ActionResult<List<Guid>>> ListarRegistrosTravados(ListarRegistrosTravadosRequestBody body, CancellationToken ct)
        => Ok(await _mediator.Send(new ListarRegistrosTravadosQuery(body.EntidadeTipo, body.Ids ?? new List<Guid>()), ct));

    public record ListarSituacaoEntregasEpiRequestBody(List<Guid> Ids);

    // Para cada entrega de EPI da lista: quem assinou como técnico (entregador) e como funcionário (recebedor).
    // A tela mostra "Falta técnico" / "Falta funcionário" e o selo "Assinado".
    // Qualquer usuário autenticado (o handler já restringe às entregas que ele enxerga). Policy em vez de
    // [Authorize] puro para não quebrar em dev sem Entra ID (ver NovidadesController).
    [Authorize(Policy = AAHBRANT.SST.Api.Autorizacao.PoliticasAutorizacao.QualquerUsuarioAutenticado)]
    [HttpPost("situacao-entregas-epi")]
    public async Task<ActionResult<List<SituacaoAssinaturaEntregaEpiDto>>> ListarSituacaoEntregasEpi(ListarSituacaoEntregasEpiRequestBody body, CancellationToken ct)
        => Ok(await _mediator.Send(new ListarSituacaoAssinaturaEntregasEpiQuery(body.Ids ?? new List<Guid>()), ct));

    [Authorize(Policy = "assinatura:finalizar")]
    [HttpPost("{id:guid}/finalizar")]
    public async Task<IActionResult> Finalizar(Guid id, CancellationToken ct)
    {
        var documento = await _mediator.Send(new FinalizarDocumentoCommand(id), ct);
        return Ok(documento);
    }

    [Authorize(Policy = "assinatura:ver")]
    [HttpGet("{id:guid}/integridade")]
    public async Task<IActionResult> VerificarIntegridade(Guid id, CancellationToken ct)
    {
        var verificacao = await _mediator.Send(new VerificarIntegridadeQuery(id), ct);
        return Ok(verificacao);
    }

    [Authorize(Policy = "assinatura:ver")]
    [HttpGet("signatarios/{signatarioId:guid}/foto")]
    public async Task<IActionResult> ObterFotoEvidencia(Guid signatarioId, CancellationToken ct)
    {
        var foto = await _mediator.Send(new ObterFotoEvidenciaAssinaturaQuery(signatarioId), ct);
        return foto is null ? NotFound() : File(foto.Conteudo, foto.ContentType, foto.NomeArquivo);
    }

    [Authorize(Policy = "assinatura:ver")]
    [HttpGet("{id:guid}/pdf")]
    public async Task<IActionResult> ObterPdf(Guid id, CancellationToken ct)
    {
        var pdf = await _mediator.Send(new ObterPdfDocumentoQuery(id), ct);
        if (pdf is null) return NotFound();
        return File(pdf, "application/pdf", $"comprovante-assinatura-{id}.pdf");
    }
}

