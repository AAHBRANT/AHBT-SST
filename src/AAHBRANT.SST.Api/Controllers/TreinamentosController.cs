using AAHBRANT.SST.Application.Treinamentos.Commands;
using AAHBRANT.SST.Application.Treinamentos.NumeroCertificadoIa;
using AAHBRANT.SST.Application.Treinamentos.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using AAHBRANT.SST.Api.Autorizacao;

namespace AAHBRANT.SST.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class TreinamentosController : ControllerBase
{
    private readonly IMediator _mediator;

    public TreinamentosController(IMediator mediator) => _mediator = mediator;

    [Authorize(Policy = "treinamento:ver")]
    [HttpGet]
    public async Task<IActionResult> Listar([FromQuery] Guid? trabalhadorId, [FromQuery] Guid? obraId, CancellationToken ct)
        => Ok(await _mediator.Send(new ListarTreinamentosQuery(trabalhadorId, obraId), ct));

    // Lista central da sub-aba "Certificados" (22/09) — já traz trabalhador, função, obra e curso
    // resolvidos, para o técnico lançar e conferir certificados sem entrar perfil por perfil.
    [Authorize(Policy = "treinamento:ver")]
    [HttpGet("certificados")]
    public async Task<IActionResult> ListarCertificados(
        [FromQuery] Guid? obraId,
        [FromQuery] Guid? cursoTreinamentoId,
        [FromQuery] Guid? trabalhadorId,
        CancellationToken ct)
        => Ok(await _mediator.Send(new ListarCertificadosTreinamentoQuery(obraId, cursoTreinamentoId, trabalhadorId), ct));

    [Authorize(Policy = "treinamento:ver")]
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> ObterPorId(Guid id, CancellationToken ct)
    {
        var treinamento = await _mediator.Send(new ObterTreinamentoPorIdQuery(id), ct);
        return treinamento is null ? NotFound() : Ok(treinamento);
    }

    [Authorize(Policy = "treinamento:criar")]
    [HttpPost]
    public async Task<IActionResult> Criar(CriarTreinamentoCommand command, CancellationToken ct)
    {
        var id = await _mediator.Send(command, ct);
        return CreatedAtAction(nameof(ObterPorId), new { id }, new { id });
    }

    [Authorize(Policy = "treinamento:editar")]
    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Atualizar(Guid id, AtualizarTreinamentoCommand command, CancellationToken ct)
    {
        if (id != command.Id) return BadRequest("Id da rota difere do corpo da requisição.");
        await _mediator.Send(command, ct);
        return NoContent();
    }

    // Exclusao definitiva e privilegio de Administrador (pedido do usuario, 23/09): quem tem
    // permissao de editar corrige o registro, mas nao o apaga. Ver PoliticasAutorizacao.
    [Authorize(Policy = PoliticasAutorizacao.SomenteAdministrador)]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Excluir(Guid id, CancellationToken ct)
    {
        await _mediator.Send(new ExcluirTreinamentoCommand(id), ct);
        return NoContent();
    }

    [Authorize(Policy = "treinamento:ver")]
    [HttpGet("{id:guid}/certificado/pdf")]
    public async Task<IActionResult> ExportarCertificado(Guid id, CancellationToken ct)
    {
        var pdf = await _mediator.Send(new ExportarCertificadoTreinamentoQuery(id), ct);
        return pdf is null ? NotFound() : File(pdf, "application/pdf", $"certificado-treinamento-{id}.pdf");
    }

    // Certificado digitalizado (22/09): PDF original ou foto do papel, para o lançamento retroativo
    // de treinamentos feitos antes de a obra entrar no sistema. Um arquivo por treinamento — reenviar
    // substitui o anterior. Mesmo padrão multipart de SessoesTreinamentoController.AnexarFotoEvidencia.
    [Authorize(Policy = "treinamento:editar")]
    [HttpPost("{id:guid}/certificado/arquivo")]
    [RequestSizeLimit(12 * 1024 * 1024)]
    public async Task<IActionResult> AnexarArquivoCertificado(Guid id, [FromForm] AnexarArquivoCertificadoRequestBody body, CancellationToken ct)
    {
        using var stream = new MemoryStream();
        await body.Arquivo.CopyToAsync(stream, ct);
        var arquivoId = await _mediator.Send(new AnexarArquivoCertificadoTreinamentoCommand(
            id, body.Arquivo.FileName, stream.ToArray(), body.Arquivo.ContentType, body.Rotacao), ct);
        return Ok(new { id = arquivoId });
    }

    // Certificado lido pela IA (07/11/2026): devolve os dados e quanto girar. Nada é gravado.
    [Authorize(Policy = "treinamento:editar")]
    [HttpPost("certificado/ler")]
    [RequestSizeLimit(12 * 1024 * 1024)]
    public async Task<IActionResult> LerCertificado([FromForm] LerCertificadoRequestBody body, CancellationToken ct)
    {
        using var stream = new MemoryStream();
        await body.Arquivo.CopyToAsync(stream, ct);
        return Ok(await _mediator.Send(new AAHBRANT.SST.Application.Treinamentos.LeituraCertificado.LerCertificadoTreinamentoQuery(
            body.TrabalhadorId, stream.ToArray(), body.Arquivo.ContentType), ct));
    }

    // "Corrigir imagem com IA" para certificado já anexado (07/11/2026). Devolve os graus girados (0 = já estava em pé).
    [Authorize(Policy = "treinamento:editar")]
    [HttpPost("{id:guid}/certificado/arquivo/corrigir")]
    public async Task<IActionResult> CorrigirArquivoCertificado(Guid id, CancellationToken ct)
        => Ok(new { rotacao = await _mediator.Send(
            new AAHBRANT.SST.Application.Treinamentos.LeituraCertificado.CorrigirArquivoCertificadoTreinamentoCommand(id), ct) });

    // inline=true abre o arquivo no visualizador do navegador (o técnico só quer conferir); sem o
    // parâmetro, o navegador baixa.
    [Authorize(Policy = "treinamento:ver")]
    [HttpGet("{id:guid}/certificado/arquivo")]
    public async Task<IActionResult> ObterArquivoCertificado(Guid id, [FromQuery] bool inline, CancellationToken ct)
    {
        var arquivo = await _mediator.Send(new ObterArquivoCertificadoTreinamentoQuery(id), ct);
        if (arquivo is null) return NotFound();
        return inline
            ? File(arquivo.Conteudo, arquivo.ContentType)
            : File(arquivo.Conteudo, arquivo.ContentType, arquivo.NomeArquivo);
    }

    [Authorize(Policy = "treinamento:editar")]
    [HttpDelete("{id:guid}/certificado/arquivo")]
    public async Task<IActionResult> RemoverArquivoCertificado(Guid id, CancellationToken ct)
    {
        await _mediator.Send(new RemoverArquivoCertificadoTreinamentoCommand(id), ct);
        return NoContent();
    }

    // ---- Certificados sem número: a IA relê o arquivo e sugere o número (18/12/2026) ----

    [Authorize(Policy = "treinamento:ver")]
    [HttpGet("certificados-sem-numero")]
    public async Task<IActionResult> ListarCertificadosSemNumero([FromQuery] Guid? obraId, CancellationToken ct)
        => Ok(await _mediator.Send(new ListarCertificadosSemNumeroQuery(obraId), ct));

    [Authorize(Policy = "treinamento:ver")]
    [HttpGet("certificados-sem-numero/resumo")]
    public async Task<IActionResult> ResumoCertificadosSemNumero(CancellationToken ct)
        => Ok(await _mediator.Send(new ObterResumoCertificadosSemNumeroQuery(), ct));

    [Authorize(Policy = "treinamento:editar")]
    [HttpPost("{id:guid}/certificado/numero/ler")]
    public async Task<IActionResult> LerNumeroCertificado(Guid id, CancellationToken ct)
    {
        var leitura = await _mediator.Send(new LerNumeroCertificadoComIaCommand(id), ct);
        return leitura is null ? NoContent() : Ok(leitura);
    }

    [Authorize(Policy = "treinamento:editar")]
    [HttpPost("certificados-sem-numero/confirmar")]
    public async Task<IActionResult> ConfirmarNumerosCertificado(ConfirmarNumerosCertificadoCommand command, CancellationToken ct)
        => Ok(new { gravados = await _mediator.Send(command, ct) });

    [Authorize(Policy = "treinamento:editar")]
    [HttpPost("{id:guid}/certificado/numero/deixar-sem")]
    public async Task<IActionResult> DeixarCertificadoSemNumero(Guid id, CancellationToken ct)
    {
        await _mediator.Send(new DeixarCertificadoSemNumeroCommand(id), ct);
        return NoContent();
    }

    [Authorize(Policy = "treinamento:editar")]
    [HttpPut("certificados-sem-numero/releitura-automatica")]
    public async Task<IActionResult> DefinirReleituraAutomatica(DefinirReleituraAutomaticaCertificadoCommand command, CancellationToken ct)
    {
        await _mediator.Send(command, ct);
        return NoContent();
    }
}

public class AnexarArquivoCertificadoRequestBody
{
    public IFormFile Arquivo { get; set; } = null!;
    // Graus (0/90/180/270) indicados pela leitura da IA; o servidor gira antes de guardar.
    public int Rotacao { get; set; }
}

public class LerCertificadoRequestBody
{
    public IFormFile Arquivo { get; set; } = null!;
    public Guid TrabalhadorId { get; set; }
}
