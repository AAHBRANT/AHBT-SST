using AAHBRANT.SST.Application.Inspecoes.Adesivo;
using AAHBRANT.SST.Application.Inspecoes.EnvioEmail;
using AAHBRANT.SST.Api.Autorizacao;
using AAHBRANT.SST.Application.Inspecoes.Commands;
using AAHBRANT.SST.Application.Inspecoes.Queries;
using AAHBRANT.SST.Application.NaoConformidades.Commands;
using AAHBRANT.SST.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AAHBRANT.SST.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class InspecoesController : ControllerBase
{
    private readonly IMediator _mediator;

    public InspecoesController(IMediator mediator) => _mediator = mediator;

    [Authorize(Policy = "inspecao:ver")]
    [HttpGet]
    public async Task<IActionResult> Listar([FromQuery] Guid? obraId, CancellationToken ct)
        => Ok(await _mediator.Send(new ListarInspecoesQuery(obraId), ct));

    [Authorize(Policy = "inspecao:ver")]
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> ObterDetalhe(Guid id, CancellationToken ct)
    {
        var detalhe = await _mediator.Send(new ObterInspecaoDetalheQuery(id), ct);
        return detalhe is null ? NotFound() : Ok(detalhe);
    }

    [Authorize(Policy = "inspecao:criar")]
    [HttpPost]
    public async Task<IActionResult> Criar(CriarInspecaoCommand command, CancellationToken ct)
    {
        var criada = await _mediator.Send(command, ct);
        return CreatedAtAction(nameof(ObterDetalhe), new { id = criada.Id },
            new { id = criada.Id, numeroDocumento = criada.NumeroDocumento, versoesRespostas = criada.VersoesRespostas });
    }

    [Authorize(Policy = "inspecao:responder")]
    [HttpPut("{id:guid}/responsavel")]
    public async Task<IActionResult> AlterarResponsavel(Guid id, AlterarResponsavelInspecaoRequestBody body, CancellationToken ct)
    {
        await _mediator.Send(new AlterarResponsavelInspecaoCommand(id, body.ResponsavelUsuarioId), ct);
        return NoContent();
    }

    [Authorize(Policy = "inspecao:responder")]
    [HttpPost("respostas/{respostaId:guid}")]
    public async Task<IActionResult> ResponderItem(Guid respostaId, ResponderItemInspecaoRequestBody body, CancellationToken ct)
    {
        var versao = await _mediator.Send(new ResponderItemInspecaoCommand(
            respostaId, body.StatusItem, body.Observacao, body.ResponsavelUsuarioId, body.Prazo,
            body.DescricaoPersonalizada, body.Local, body.PlanoDeAcao, body.VersaoEsperada), ct);
        return Ok(new { versaoResposta = versao });
    }

    [Authorize(Policy = "inspecao:responder")]
    [HttpPost("respostas/{respostaId:guid}/foto")]
    [RequestSizeLimit(6_000_000)]
    public async Task<IActionResult> AnexarFoto(Guid respostaId, [FromForm] AnexarFotoItemInspecaoRequestBody body, CancellationToken ct)
    {
        await using var stream = new MemoryStream();
        await body.Foto.CopyToAsync(stream, ct);

        var versao = await _mediator.Send(new AnexarFotoItemInspecaoCommand(respostaId, stream.ToArray(), body.Foto.ContentType, body.Metadados, body.VersaoEsperada), ct);
        return Ok(new { versaoResposta = versao });
    }

    [Authorize(Policy = "inspecao:ver")]
    [HttpGet("respostas/{respostaId:guid}/foto")]
    public async Task<IActionResult> ObterFoto(Guid respostaId, CancellationToken ct)
    {
        var foto = await _mediator.Send(new ObterFotoItemInspecaoQuery(respostaId), ct);
        return foto is null ? NotFound() : File(foto.Conteudo, foto.ContentType, foto.NomeArquivo);
    }

    // Fotos extras do item (2ª foto do item, 30/10/2026) — ver FotosAdicionaisItemInspecaoCommands.
    [Authorize(Policy = "inspecao:responder")]
    [HttpPost("respostas/{respostaId:guid}/fotos-adicionais/{ordem:int}")]
    [RequestSizeLimit(6_000_000)]
    public async Task<IActionResult> AnexarFotoAdicional(Guid respostaId, int ordem, [FromForm] AnexarFotoItemInspecaoRequestBody body, CancellationToken ct)
    {
        await using var stream = new MemoryStream();
        await body.Foto.CopyToAsync(stream, ct);
        var id = await _mediator.Send(new AnexarFotoAdicionalItemInspecaoCommand(respostaId, ordem, stream.ToArray(), body.Foto.ContentType, body.Metadados), ct);
        return Ok(new { id });
    }

    [Authorize(Policy = "inspecao:ver")]
    [HttpGet("fotos-adicionais/{fotoId:guid}")]
    public async Task<IActionResult> ObterFotoAdicional(Guid fotoId, CancellationToken ct)
    {
        var foto = await _mediator.Send(new ObterFotoAdicionalItemInspecaoQuery(fotoId), ct);
        return foto is null ? NotFound() : File(foto.Conteudo, foto.ContentType, foto.NomeArquivo);
    }

    [Authorize(Policy = "inspecao:responder")]
    [HttpDelete("fotos-adicionais/{fotoId:guid}")]
    public async Task<IActionResult> RemoverFotoAdicional(Guid fotoId, CancellationToken ct)
    {
        await _mediator.Send(new RemoverFotoAdicionalItemInspecaoCommand(fotoId), ct);
        return NoContent();
    }

    // Evidência posterior ("depois de resolvido") — par dos dois endpoints acima, pedido "Patrulha
    // de Segurança do Trabalho" (planilha do usuário, 31/08).
    [Authorize(Policy = "inspecao:responder")]
    [HttpPost("respostas/{respostaId:guid}/foto-depois")]
    [RequestSizeLimit(6_000_000)]
    public async Task<IActionResult> AnexarFotoDepois(Guid respostaId, [FromForm] AnexarFotoItemInspecaoRequestBody body, CancellationToken ct)
    {
        await using var stream = new MemoryStream();
        await body.Foto.CopyToAsync(stream, ct);

        var versao = await _mediator.Send(new AnexarFotoDepoisItemInspecaoCommand(respostaId, stream.ToArray(), body.Foto.ContentType, body.Metadados, body.VersaoEsperada), ct);
        return Ok(new { versaoResposta = versao });
    }

    [Authorize(Policy = "inspecao:ver")]
    [HttpGet("respostas/{respostaId:guid}/foto-depois")]
    public async Task<IActionResult> ObterFotoDepois(Guid respostaId, CancellationToken ct)
    {
        var foto = await _mediator.Send(new ObterFotoDepoisItemInspecaoQuery(respostaId), ct);
        return foto is null ? NotFound() : File(foto.Conteudo, foto.ContentType, foto.NomeArquivo);
    }

    [Authorize(Policy = "inspecao:encerrar")]
    [HttpPost("{id:guid}/encerrar")]
    public async Task<IActionResult> Encerrar(Guid id, CancellationToken ct)
    {
        await _mediator.Send(new EncerrarInspecaoCommand(id), ct);
        // Fim do login (10/12/2026): a inspeção não se assina mais sozinha; fica aguardando a facial do técnico/engenheiro.
        // Se não puder (outro usuário, função fora de Técnico/Engenheiro de Segurança), fica aguardando.
        var azureAdObjectId = User.FindFirst("oid")?.Value ?? User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        var assinatura = await _mediator.Send(new AssinarInspecaoAoFinalizarCommand(id, azureAdObjectId), ct);
        return Ok(assinatura);
    }

    // Volta uma inspeção "Aguardando assinatura" (ainda sem assinatura) para "Em andamento".
    [Authorize(Policy = "inspecao:encerrar")]
    [HttpPost("{id:guid}/reabrir")]
    public async Task<IActionResult> Reabrir(Guid id, CancellationToken ct)
    {
        await _mediator.Send(new ReabrirInspecaoCommand(id), ct);
        return NoContent();
    }

    [Authorize(Policy = "inspecao:ver")]
    [HttpGet("{id:guid}/pdf")]
    public async Task<IActionResult> ExportarPdf(Guid id, CancellationToken ct)
    {
        var pdf = await _mediator.Send(new ExportarInspecaoPdfQuery(id), ct);
        return pdf is null ? NotFound() : File(pdf, "application/pdf", $"inspecao-{id}.pdf");
    }

    // Adesivo de inspeção (LIBERADO / INSPECIONADO / NÃO LIBERADO) do objeto físico da inspeção. Mesma policy de
    // ver a inspeção; o escopo por obra vem do filtro global (inspeção de outra obra => 404).
    [Authorize(Policy = "inspecao:ver")]
    [HttpGet("{id:guid}/adesivo")]
    public async Task<IActionResult> ObterAdesivo(Guid id, CancellationToken ct)
    {
        var info = await _mediator.Send(new ObterAdesivoInspecaoQuery(id), ct);
        return info is null ? NotFound() : Ok(info);
    }

    [Authorize(Policy = "inspecao:ver")]
    [HttpPost("{id:guid}/adesivo")]
    public async Task<IActionResult> GerarAdesivo(Guid id, GerarAdesivoRequestBody? body, CancellationToken ct)
    {
        var formato = FormatoAdesivo.A4;
        if (!string.IsNullOrWhiteSpace(body?.Formato)
            && !Enum.TryParse(body.Formato.Trim(), ignoreCase: true, out formato))
            return BadRequest(new { erro = "Formato inválido: use A4 ou Etiqueta." });

        var resultado = await _mediator.Send(new GerarAdesivoInspecaoCommand(id, formato, body?.Posicao), ct);
        if (resultado.NaoEncontrada) return NotFound();
        if (resultado.Motivo is not null) return Conflict(new { erro = resultado.Motivo });
        return File(resultado.Pdf!, "application/pdf", $"adesivo-inspecao-{id}.pdf");
    }

    // Envio do relatório por e-mail (03/11/2026): contatos salvos (obra + meus) e histórico de envios.
    [Authorize(Policy = "inspecao:ver")]
    [HttpGet("{id:guid}/envio-email")]
    public async Task<IActionResult> ObterEnvioEmail(Guid id, CancellationToken ct)
    {
        var painel = await _mediator.Send(new ObterEnvioEmailInspecaoQuery(id, ObjectIdUsuario()), ct);
        return painel is null ? NotFound() : Ok(painel);
    }

    [Authorize(Policy = "inspecao:ver")]
    [HttpPost("{id:guid}/enviar-email")]
    public async Task<IActionResult> EnviarEmail(Guid id, EnviarEmailInspecaoRequestBody body, CancellationToken ct)
        => Ok(await _mediator.Send(new EnviarEmailInspecaoCommand(id, body.Emails ?? new(), body.Mensagem,
            body.SalvarEmails ?? new(), body.SalvarNaObra, ObjectIdUsuario(), User.FindFirst("name")?.Value), ct));

    [Authorize(Policy = "inspecao:ver")]
    [HttpDelete("contatos-email/{contatoId:guid}")]
    public async Task<IActionResult> RemoverContatoEmail(Guid contatoId, CancellationToken ct)
    {
        await _mediator.Send(new RemoverContatoEmailCommand(contatoId, ObjectIdUsuario()), ct);
        return NoContent();
    }

    private string? ObjectIdUsuario() =>
        User.FindFirst("oid")?.Value ?? User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;

    // Procedimento de Inspeção Técnica de Campo (§6.2) — gerar ocorrência a partir de um item do
    // checklist marcado como não conforme. Fica em InspecoesController (não em
    // NaoConformidadesController) porque a origem é sempre "um item de UMA inspeção" — mesmo
    // agrupamento de rota de ResponderItem/AnexarFoto/ObterFoto acima.
    [Authorize(Policy = "nc:criar")]
    [HttpPost("respostas/{respostaId:guid}/gerar-ocorrencia")]
    public async Task<IActionResult> GerarOcorrencia(Guid respostaId, GerarOcorrenciaRequestBody body, CancellationToken ct)
    {
        var id = await _mediator.Send(new CriarNaoConformidadeDeItemCommand(
            respostaId, body.RequisitoRelacionado, body.Local, body.RiscoId, body.ResponsavelUsuarioId, body.Prazo), ct);
        return Ok(new { id });
    }

    // Exclusao definitiva e privilegio de Administrador (pedido do usuario, 23/09). Recusada
    // enquanto a inspecao tiver nao conformidade gerada — ver ExcluirInspecaoCommand.
    [Authorize(Policy = PoliticasAutorizacao.SomenteAdministrador)]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Excluir(Guid id, CancellationToken ct)
    {
        await _mediator.Send(new ExcluirInspecaoCommand(id), ct);
        return NoContent();
    }
}

// formato: "A4" (grade 2x4, só a posição escolhida é impressa) ou "Etiqueta"; posicao 1..8 só vale no A4.
public record GerarAdesivoRequestBody(string? Formato, int? Posicao);

public record EnviarEmailInspecaoRequestBody(List<string>? Emails, string? Mensagem, List<string>? SalvarEmails, bool SalvarNaObra);

public record AlterarResponsavelInspecaoRequestBody(Guid ResponsavelUsuarioId);

public record ResponderItemInspecaoRequestBody(
    StatusItemChecklist StatusItem,
    string? Observacao,
    Guid? ResponsavelUsuarioId,
    DateTime? Prazo,
    string? DescricaoPersonalizada,
    string? Local,
    string? PlanoDeAcao,
    string? VersaoEsperada = null);

public record GerarOcorrenciaRequestBody(
    string? RequisitoRelacionado,
    string? Local,
    Guid? RiscoId,
    Guid? ResponsavelUsuarioId,
    DateTime? Prazo);

public class AnexarFotoItemInspecaoRequestBody
{
    public string? VersaoEsperada { get; set; }
    public string? Metadados { get; set; }
    public IFormFile Foto { get; set; } = null!;
}
