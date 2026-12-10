using AAHBRANT.SST.Api.Autorizacao;
using AAHBRANT.SST.Application.AcoesPlano.Commands;
using AAHBRANT.SST.Application.Acidentes;
using AAHBRANT.SST.Application.Acidentes.Commands;
using AAHBRANT.SST.Application.Acidentes.RelatoIa;
using AAHBRANT.SST.Application.Acidentes.Queries;
using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Application.SuporteIa;
using AAHBRANT.SST.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace AAHBRANT.SST.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AcidentesController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly ITranscricaoAudioService _transcricao;
    private readonly ILogger<AcidentesController> _logger;
    private readonly IAppDbContext _db;

    // gpt-4o-transcribe aceita até 25 MB por arquivo.
    private const long TamanhoMaximoAudio = 25_000_000;

    public AcidentesController(IMediator mediator, ITranscricaoAudioService transcricao, ILogger<AcidentesController> logger, IAppDbContext db)
    {
        _mediator = mediator;
        _transcricao = transcricao;
        _logger = logger;
        _db = db;
    }

    // Análise preliminar de causas + plano de ação (IA) a partir do formulário já revisado. Nada é
    // gravado aqui: as ações voltam para o técnico revisar e seguem no POST de criação.
    [Authorize(Policy = "acidente:criar")]
    [HttpPost("plano-sugerido")]
    public async Task<IActionResult> PlanoSugerido(PlanoSugeridoOcorrenciaBody body, CancellationToken ct)
        => Ok(await _mediator.Send(new SugerirPlanoAcaoOcorrenciaCommand(
            body.ObraId, body.AtividadeId, body.Tipo, body.Gravidade, body.Descricao,
            body.Lesao, body.Consequencia, body.Atendimento, await UsuarioAtualIdAsync(ct)), ct));

    // Quem está registrando — responsável natural das ações de Técnico de Segurança. Identidade pelo
    // token (oid, depois e-mail), nunca por parâmetro; nulo em desenvolvimento sem Entra ID.
    private async Task<Guid?> UsuarioAtualIdAsync(CancellationToken ct)
    {
        var oid = User.FindFirst("oid")?.Value ?? User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (!string.IsNullOrWhiteSpace(oid))
        {
            var id = await _db.Usuarios.Where(u => u.AzureAdObjectId == oid).Select(u => (Guid?)u.Id).FirstOrDefaultAsync(ct);
            if (id is not null) return id;
        }

        var email = User.FindFirst("preferred_username")?.Value ?? User.FindFirst("email")?.Value;
        return string.IsNullOrWhiteSpace(email)
            ? null
            : await _db.Usuarios.Where(u => u.Email == email).Select(u => (Guid?)u.Id).FirstOrDefaultAsync(ct);
    }

    // Relato da ocorrência escrito pelo técnico → sugestão de preenchimento do formulário (IA).
    // Nada é gravado: o técnico revisa e registra pelo POST normal.
    [Authorize(Policy = "acidente:criar")]
    [HttpPost("relato-texto")]
    public async Task<IActionResult> RelatoTexto(RelatoTextoOcorrenciaBody body, CancellationToken ct)
        => Ok(new
        {
            transcricao = body.Relato,
            sugestao = await _mediator.Send(new ClassificarRelatoOcorrenciaCommand(body.Relato, body.ObraId, body.Complementos), ct),
        });

    // Só transcreve (sem classificar): usado em "Responder por voz" às perguntas da IA — o texto vira
    // complemento do relato na rodada seguinte de relato-texto.
    [Authorize(Policy = "acidente:criar")]
    [HttpPost("transcrever")]
    [RequestSizeLimit(TamanhoMaximoAudio + 1_000_000)]
    public async Task<IActionResult> Transcrever([FromForm] RelatoVozOcorrenciaBody body, CancellationToken ct)
    {
        if (!_transcricao.Configurado)
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { erro = "Transcrição de áudio ainda não está configurada neste ambiente." });
        if (body.Audio is null || body.Audio.Length == 0)
            return BadRequest(new { erro = "Nenhum áudio recebido." });
        if (body.Audio.Length > TamanhoMaximoAudio)
            return BadRequest(new { erro = "Áudio muito longo. Grave até cerca de 10 minutos." });

        await using var stream = body.Audio.OpenReadStream();
        var nomeArquivo = string.IsNullOrWhiteSpace(body.Audio.FileName) ? "resposta.webm" : body.Audio.FileName;
        return Ok(new { transcricao = await _transcricao.TranscreverAsync(stream, nomeArquivo, body.Audio.ContentType, ct) });
    }

    // Relato falado: transcreve o áudio (não é salvo) e sugere o preenchimento. Se a classificação
    // falhar, devolve só a transcrição para o técnico completar o formulário.
    [Authorize(Policy = "acidente:criar")]
    [HttpPost("relato-voz")]
    [RequestSizeLimit(TamanhoMaximoAudio + 1_000_000)]
    public async Task<IActionResult> RelatoVoz([FromForm] RelatoVozOcorrenciaBody body, CancellationToken ct)
    {
        if (!_transcricao.Configurado)
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { erro = "Transcrição de áudio ainda não está configurada neste ambiente." });
        if (body.ObraId == Guid.Empty)
            return BadRequest(new { erro = "Selecione a obra antes de relatar a ocorrência." });
        if (body.Audio is null || body.Audio.Length == 0)
            return BadRequest(new { erro = "Nenhum áudio recebido." });
        if (body.Audio.Length > TamanhoMaximoAudio)
            return BadRequest(new { erro = "Áudio muito longo. Grave até cerca de 10 minutos." });

        await using var stream = body.Audio.OpenReadStream();
        var nomeArquivo = string.IsNullOrWhiteSpace(body.Audio.FileName) ? "relato.webm" : body.Audio.FileName;
        var transcricao = await _transcricao.TranscreverAsync(stream, nomeArquivo, body.Audio.ContentType, ct);
        if (string.IsNullOrWhiteSpace(transcricao))
            return Ok(new { transcricao, sugestao = (RelatoOcorrenciaSugestaoDto?)null });

        RelatoOcorrenciaSugestaoDto? sugestao = null;
        try
        {
            sugestao = await _mediator.Send(new ClassificarRelatoOcorrenciaCommand(transcricao, body.ObraId), ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Relato de ocorrência transcrito, mas a classificação falhou; devolvendo só a transcrição.");
        }

        return Ok(new { transcricao, sugestao });
    }

    [Authorize(Policy = "acidente:ver")]
    [HttpGet]
    public async Task<IActionResult> Listar(
        [FromQuery] TipoOcorrencia? tipo,
        [FromQuery] StatusAcidente? status,
        [FromQuery] Guid? obraId,
        CancellationToken ct)
        => Ok(await _mediator.Send(new ListarAcidentesQuery(tipo, status, obraId), ct));

    [Authorize(Policy = "acidente:ver")]
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> ObterDetalhe(Guid id, CancellationToken ct)
        => Ok(await _mediator.Send(new ObterAcidenteDetalheQuery(id), ct));

    // Reunião de análise pela tela da ocorrência — obrigatória em todo tipo; quem agenda é o
    // organizador no Teams (identidade pelo token, nunca do corpo).
    [Authorize(Policy = "acidente:editar")]
    [HttpPost("{id:guid}/reuniao-analise")]
    public async Task<IActionResult> AgendarReuniao(Guid id, AgendarReuniaoAnaliseBody body, CancellationToken ct)
    {
        await _mediator.Send(new AgendarReuniaoAnaliseCommand(
            id, body.Inicio, body.DuracaoMinutos, body.ParticipantesUsuarioIds ?? new List<Guid>(), await UsuarioAtualIdAsync(ct)), ct);
        return NoContent();
    }

    [Authorize(Policy = "acidente:editar")]
    [HttpPut("{id:guid}/reuniao-analise/horario")]
    public async Task<IActionResult> RemarcarReuniao(Guid id, RemarcarReuniaoAnaliseBody body, CancellationToken ct)
    {
        await _mediator.Send(new RemarcarReuniaoAnaliseCommand(id, body.Inicio, body.DuracaoMinutos), ct);
        return NoContent();
    }

    [Authorize(Policy = "acidente:editar")]
    [HttpPost("{id:guid}/reuniao-analise/teams")]
    public async Task<IActionResult> TentarReuniaoNoTeams(Guid id, CancellationToken ct)
    {
        await _mediator.Send(new TentarReuniaoAnaliseNoTeamsCommand(id), ct);
        return NoContent();
    }

    [Authorize(Policy = "acidente:editar")]
    [HttpPut("{id:guid}/reuniao-analise/realizada")]
    public async Task<IActionResult> RegistrarReuniaoRealizada(Guid id, ReuniaoAnaliseRealizadaBody body, CancellationToken ct)
    {
        await _mediator.Send(new RegistrarReuniaoAnaliseRealizadaCommand(id, body.RealizadaEm, body.Presentes ?? new List<string>(), body.Ata ?? string.Empty), ct);
        return NoContent();
    }

    // Conclusão manual (com descrição) e Reabrir das ações do plano da ocorrência. Quem concluiu vem
    // do token, nunca do corpo.
    [Authorize(Policy = "acidente:editar")]
    [HttpPost("acoes-plano/{acaoId:guid}/concluir")]
    public async Task<IActionResult> ConcluirAcao(Guid acaoId, ConcluirAcaoPlanoBody body, CancellationToken ct)
    {
        await _mediator.Send(new ConcluirAcaoPlanoCommand(acaoId, body.DescricaoConclusao ?? string.Empty, await UsuarioAtualIdAsync(ct)), ct);
        return NoContent();
    }

    // Evidência da ação (08/12/2026): lista inspeções/DDS da obra e vincula o escolhido, concluindo a ação.
    [Authorize(Policy = "acidente:ver")]
    [HttpGet("acoes-plano/{acaoId:guid}/evidencias-disponiveis")]
    public async Task<IActionResult> EvidenciasDisponiveis(Guid acaoId, [FromQuery] string tipo, CancellationToken ct)
        => Ok(await _mediator.Send(new AAHBRANT.SST.Application.AcoesPlano.ListarEvidenciasDisponiveisAcaoPlanoQuery(acaoId, tipo ?? "Inspecao"), ct));

    [Authorize(Policy = "acidente:editar")]
    [HttpPost("acoes-plano/{acaoId:guid}/evidencia")]
    public async Task<IActionResult> VincularEvidencia(Guid acaoId, VincularEvidenciaAcaoPlanoBody body, CancellationToken ct)
    {
        await _mediator.Send(new AAHBRANT.SST.Application.AcoesPlano.VincularEvidenciaAcaoPlanoCommand(
            acaoId, body.InspecaoId, body.DdsId, await UsuarioAtualIdAsync(ct)), ct);
        return NoContent();
    }

    [Authorize(Policy = "acidente:editar")]
    [HttpPut("acoes-plano/{acaoId:guid}/resolucao")]
    public async Task<IActionResult> DefinirResolucaoAcao(Guid acaoId, DefinirResolucaoAcaoPlanoBody body, CancellationToken ct)
    {
        await _mediator.Send(new DefinirResolucaoAcaoPlanoCommand(acaoId, body.TipoResolucao, body.CursoTreinamentoId, body.TipoInspecao, body.CatalogoEpiId, body.TemaInspecaoId), ct);
        return NoContent();
    }

    [Authorize(Policy = "acidente:editar")]
    [HttpPost("acoes-plano/{acaoId:guid}/reabrir")]
    public async Task<IActionResult> ReabrirAcao(Guid acaoId, CancellationToken ct)
    {
        await _mediator.Send(new ReabrirAcaoPlanoCommand(acaoId), ct);
        return NoContent();
    }

    // Reabre de uma vez as ações do plano concluídas sem o fato que as resolve (concluídas à mão por engano).
    [Authorize(Policy = "acidente:editar")]
    [HttpPost("{id:guid}/acoes-plano/reabrir-sem-execucao")]
    public async Task<IActionResult> ReabrirAcoesSemExecucao(Guid id, CancellationToken ct)
        => Ok(new { reabertas = await _mediator.Send(new ReabrirAcoesSemExecucaoCommand(id), ct) });

    // Relatório de Investigação de Ocorrência (PDF) — mesma permissão de quem vê a ocorrência.
    [Authorize(Policy = "acidente:ver")]
    [HttpGet("{id:guid}/pdf")]
    public async Task<IActionResult> ExportarPdf(Guid id, CancellationToken ct)
    {
        var pdf = await _mediator.Send(new ExportarInvestigacaoOcorrenciaPdfQuery(id), ct);
        return File(pdf, "application/pdf", $"investigacao-ocorrencia-{id}.pdf");
    }

    [Authorize(Policy = "acidente:criar")]
    [HttpPost]
    public async Task<IActionResult> Criar(CriarAcidenteCommand command, CancellationToken ct)
    {
        // Quem registra é o responsável pela ação de DDS do dia seguinte — sempre pelo token.
        var id = await _mediator.Send(command with { UsuarioAtualId = await UsuarioAtualIdAsync(ct) }, ct);
        return CreatedAtAction(nameof(ObterDetalhe), new { id }, new { id });
    }

    [Authorize(Policy = "acidente:editar")]
    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Atualizar(Guid id, AtualizarAcidenteRequestBody body, CancellationToken ct)
    {
        await _mediator.Send(new AtualizarAcidenteCommand(
            id, body.Tipo, body.ObraId, body.TrabalhadorId, body.AtividadeId, body.Local, body.Data,
            body.Hora, body.Descricao, body.Lesao, body.Consequencia, body.Atendimento,
            body.HouveAfastamento, body.DiasAfastamento, body.NumeroCat, body.MetodologiaInvestigacao,
            body.Causas, body.Gravidade, body.DiasDebitadosInformados, body.TrabalhadoresIds, body.RegioesCorpo,
            body.PessoasExternas, body.Testemunhas), ct);
        return NoContent();
    }

    // "Revisar registro" (09/12/2026): só administrador e só antes da assinatura (o comando recusa depois).
    [Authorize(Policy = PoliticasAutorizacao.SomenteAdministrador)]
    [HttpPost("{id:guid}/revisar-registro")]
    public async Task<IActionResult> RevisarRegistro(Guid id, RevisarRegistroAcidenteBody body, CancellationToken ct)
    {
        await _mediator.Send(new RevisarRegistroAcidenteCommand(id, body.Descricao, body.ConclusaoInvestigacao, body.Motivo), ct);
        return NoContent();
    }

    [Authorize(Policy = "acidente:ver")]
    [HttpGet("{id:guid}/historico-registro")]
    public async Task<IActionResult> HistoricoRegistro(Guid id, CancellationToken ct)
        => Ok(await _mediator.Send(new ListarHistoricoRegistroAcidenteQuery(id), ct));

    public record RevisarRegistroAcidenteBody(string Descricao, string? ConclusaoInvestigacao, string Motivo);

    [Authorize(Policy = PoliticasAutorizacao.SomenteAdministrador)]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Excluir(Guid id, CancellationToken ct)
    {
        await _mediator.Send(new ExcluirAcidenteCommand(id), ct);
        return NoContent();
    }

    // Corpo opcional: { conclusaoInvestigacao } — obrigatória ao concluir sem ação do plano vinculada.
    [Authorize(Policy = "acidente:avancar_status")]
    [HttpPost("{id:guid}/avancar-status")]
    public async Task<IActionResult> AvancarStatus(Guid id, [FromBody] AvancarStatusAcidenteBody? body, CancellationToken ct)
    {
        await _mediator.Send(new AvancarStatusAcidenteCommand(id, body?.ConclusaoInvestigacao), ct);
        return NoContent();
    }

    // Pausa a investigação à espera do laudo (ex.: óbito) e a retoma depois.
    [Authorize(Policy = "acidente:avancar_status")]
    [HttpPost("{id:guid}/aguardar-laudo")]
    public async Task<IActionResult> AguardarLaudo(Guid id, [FromBody] AguardarLaudoBody? body, CancellationToken ct)
    {
        await _mediator.Send(new AguardarLaudoCommand(id, body?.Observacao), ct);
        return NoContent();
    }

    [Authorize(Policy = "acidente:avancar_status")]
    [HttpPost("{id:guid}/retomar-investigacao")]
    public async Task<IActionResult> RetomarInvestigacao(Guid id, CancellationToken ct)
    {
        await _mediator.Send(new RetomarInvestigacaoCommand(id), ct);
        return NoContent();
    }

    [Authorize(Policy = "acidente:editar")]
    [HttpPut("{id:guid}/providencias-obito")]
    public async Task<IActionResult> AtualizarProvidenciasObito(Guid id, AtualizarProvidenciasObitoBody body, CancellationToken ct)
    {
        await _mediator.Send(new AtualizarProvidenciasObitoCommand(id, body.Itens ?? new List<ProvidenciaObitoEntrada>()), ct);
        return NoContent();
    }

    // CPF e telefone em claro da pessoa externa: permissão própria e cada consulta é auditada.
    // A identidade de quem consultou vem do token.
    [Authorize(Policy = "acidente:ver_dados_pessoais")]
    [HttpGet("{id:guid}/pessoas-externas/{pessoaId:guid}/dados-pessoais")]
    public async Task<IActionResult> ObterDadosPessoaisPessoaExterna(Guid id, Guid pessoaId, CancellationToken ct)
        => Ok(await _mediator.Send(new ObterDadosPessoaisPessoaExternaQuery(id, pessoaId, await UsuarioAtualIdAsync(ct)), ct));

    [Authorize(Policy = "acidente:editar")]
    [HttpPost("{id:guid}/fotos")]
    [RequestSizeLimit(6_000_000)]
    public async Task<IActionResult> AnexarFoto(Guid id, [FromForm] AnexarFotoAcidenteBody body, CancellationToken ct)
    {
        await using var stream = new MemoryStream();
        await body.Foto.CopyToAsync(stream, ct);
        var fotoId = await _mediator.Send(new AnexarFotoAcidenteCommand(id, body.Ordem, stream.ToArray(), body.Foto.ContentType, body.Metadados), ct);
        return Ok(new { id = fotoId });
    }

    [Authorize(Policy = "acidente:ver")]
    [HttpGet("fotos/{fotoId:guid}")]
    public async Task<IActionResult> ObterFoto(Guid fotoId, CancellationToken ct)
    {
        var foto = await _mediator.Send(new ObterFotoAcidenteQuery(fotoId), ct);
        return foto is null ? NotFound() : File(foto.Conteudo, foto.ContentType);
    }

    [Authorize(Policy = "acidente:editar")]
    [HttpDelete("fotos/{fotoId:guid}")]
    public async Task<IActionResult> RemoverFoto(Guid fotoId, CancellationToken ct)
    {
        await _mediator.Send(new RemoverFotoAcidenteCommand(fotoId), ct);
        return NoContent();
    }

    // Documentos anexos da ocorrência (10/12/2026): antes da assinatura anexa/remove; depois só acrescenta com motivo.
    [Authorize(Policy = "acidente:ver")]
    [HttpGet("{id:guid}/documentos")]
    public async Task<IActionResult> ListarDocumentos(Guid id, CancellationToken ct)
        => Ok(await _mediator.Send(new ListarDocumentosAcidenteQuery(id), ct));

    [Authorize(Policy = "acidente:editar")]
    [HttpPost("{id:guid}/documentos")]
    [RequestSizeLimit(22_000_000)]
    [RequestFormLimits(MultipartBodyLengthLimit = 22_000_000)]
    public async Task<IActionResult> AnexarDocumento(Guid id, [FromForm] AnexarDocumentoAcidenteBody body, CancellationToken ct)
    {
        await using var stream = new MemoryStream();
        await body.Arquivo.CopyToAsync(stream, ct);
        var documentoId = await _mediator.Send(new AnexarDocumentoAcidenteCommand(
            id, body.Tipo, body.Arquivo.FileName, body.Arquivo.ContentType, stream.ToArray(), body.Descricao, body.Motivo), ct);
        return Ok(new { id = documentoId });
    }

    [Authorize(Policy = "acidente:ver")]
    [HttpGet("documentos/{documentoId:guid}")]
    public async Task<IActionResult> BaixarDocumento(Guid documentoId, CancellationToken ct)
    {
        var arquivo = await _mediator.Send(new ObterDocumentoAcidenteQuery(documentoId), ct);
        return arquivo is null ? NotFound() : File(arquivo.Conteudo, arquivo.ContentType, arquivo.NomeArquivo);
    }

    [Authorize(Policy = "acidente:editar")]
    [HttpDelete("documentos/{documentoId:guid}")]
    public async Task<IActionResult> RemoverDocumento(Guid documentoId, CancellationToken ct)
    {
        await _mediator.Send(new RemoverDocumentoAcidenteCommand(documentoId), ct);
        return NoContent();
    }

    // Prazo da CAT (09/12/2026): registra a CAT emitida no INSS com o comprovante em PDF.
    [Authorize(Policy = "acidente:editar")]
    [HttpPost("{id:guid}/cat")]
    [RequestSizeLimit(6_000_000)]
    public async Task<IActionResult> RegistrarCat(Guid id, [FromForm] RegistrarCatBody body, CancellationToken ct)
    {
        byte[]? conteudo = null;
        if (body.Comprovante is { Length: > 0 })
        {
            await using var stream = new MemoryStream();
            await body.Comprovante.CopyToAsync(stream, ct);
            conteudo = stream.ToArray();
        }
        await _mediator.Send(new RegistrarCatCommand(id, body.NumeroCat, body.DataEmissao, body.Tipo, body.MotivoAtraso,
            conteudo, body.Comprovante?.ContentType, body.Comprovante?.FileName), ct);
        return NoContent();
    }

    [Authorize(Policy = "acidente:ver")]
    [HttpGet("{id:guid}/cat/comprovante")]
    public async Task<IActionResult> ObterComprovanteCat(Guid id, CancellationToken ct)
    {
        var comprovante = await _mediator.Send(new ObterComprovanteCatQuery(id), ct);
        return comprovante is null ? NotFound() : File(comprovante.Conteudo, comprovante.ContentType, comprovante.NomeArquivo);
    }
}

public class RegistrarCatBody
{
    public string NumeroCat { get; set; } = string.Empty;
    public DateTime DataEmissao { get; set; }
    public TipoCat Tipo { get; set; } = TipoCat.Inicial;
    public string? MotivoAtraso { get; set; }
    public IFormFile? Comprovante { get; set; }
}

public class AnexarFotoAcidenteBody
{
    public IFormFile Foto { get; set; } = null!;
    public int Ordem { get; set; }
    public string? Metadados { get; set; }
}

public record AtualizarAcidenteRequestBody(
    TipoOcorrencia Tipo,
    Guid ObraId,
    Guid? TrabalhadorId,
    Guid? AtividadeId,
    string Local,
    DateTime Data,
    TimeSpan? Hora,
    string Descricao,
    string? Lesao,
    string? Consequencia,
    string? Atendimento,
    bool HouveAfastamento,
    int? DiasAfastamento,
    string? NumeroCat,
    MetodologiaInvestigacao? MetodologiaInvestigacao,
    string? Causas,
    GravidadeAcidente Gravidade,
    int? DiasDebitadosInformados,
    List<Guid>? TrabalhadoresIds = null,
    List<string>? RegioesCorpo = null,
    List<PessoaExternaEntrada>? PessoasExternas = null,
    List<Guid>? Testemunhas = null);

public record AvancarStatusAcidenteBody(string? ConclusaoInvestigacao);

public record AguardarLaudoBody(string? Observacao);

public record AtualizarProvidenciasObitoBody(List<ProvidenciaObitoEntrada>? Itens);

public class RelatoTextoOcorrenciaBody
{
    public Guid ObraId { get; set; }
    public string Relato { get; set; } = string.Empty;
    // Respostas às perguntas da IA (rodada "Completar com as respostas").
    public List<RespostaPerguntaRelato>? Complementos { get; set; }
}

public class RelatoVozOcorrenciaBody
{
    public Guid ObraId { get; set; }
    public IFormFile? Audio { get; set; }
}

public class PlanoSugeridoOcorrenciaBody
{
    public Guid ObraId { get; set; }
    public Guid? AtividadeId { get; set; }
    public TipoOcorrencia Tipo { get; set; }
    public GravidadeAcidente Gravidade { get; set; }
    public string Descricao { get; set; } = string.Empty;
    public string? Lesao { get; set; }
    public string? Consequencia { get; set; }
    public string? Atendimento { get; set; }
}

// Horários em Brasília (sem fuso), igual à reunião criada pelo relato.
public record AgendarReuniaoAnaliseBody(DateTime Inicio, int DuracaoMinutos, List<Guid>? ParticipantesUsuarioIds);

public record RemarcarReuniaoAnaliseBody(DateTime Inicio, int DuracaoMinutos);

public record ReuniaoAnaliseRealizadaBody(DateTime RealizadaEm, List<string>? Presentes, string? Ata);

public record ConcluirAcaoPlanoBody(string? DescricaoConclusao);
public record VincularEvidenciaAcaoPlanoBody(Guid? InspecaoId, Guid? DdsId);

public record DefinirResolucaoAcaoPlanoBody(TipoResolucaoAcaoPlano? TipoResolucao, Guid? CursoTreinamentoId, TipoInspecao? TipoInspecao, Guid? CatalogoEpiId, Guid? TemaInspecaoId = null);

public class AnexarDocumentoAcidenteBody
{
    public IFormFile Arquivo { get; set; } = null!;
    public AAHBRANT.SST.Domain.Enums.TipoDocumentoOcorrencia Tipo { get; set; }
    public string? Descricao { get; set; }
    public string? Motivo { get; set; }
}
