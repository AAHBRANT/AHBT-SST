using AAHBRANT.SST.Api.Autorizacao;
using AAHBRANT.SST.Application.Relatorios;
using AAHBRANT.SST.Domain.Entidades;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AAHBRANT.SST.Api.Controllers;

// Envios automáticos (10/12/2026): liga, desliga, hora, dias, canais, pausas, quem recebe por obra, prévia e teste.
// Só o Administrador.
[ApiController]
[Route("api/envios-agendados")]
[Authorize(Policy = PoliticasAutorizacao.SomenteAdministrador)]
public class EnviosAgendadosController : ControllerBase
{
    private readonly IMediator _mediator;
    public EnviosAgendadosController(IMediator mediator) => _mediator = mediator;

    private string? NomeUsuario() => User.FindFirst("name")?.Value;

    [HttpGet]
    public async Task<IActionResult> Listar(CancellationToken ct) => Ok(await _mediator.Send(new ListarEnviosAgendadosQuery(), ct));

    public record SalvarBody(bool Ligado, DateTime? PausadoDe, DateTime? PausadoAte, string? Horario = null, int? DiasSemana = null,
        int? Canais = null, bool? AvisarFalha = null, int? Opcoes = null);

    [HttpPut("{tipo}")]
    public async Task<IActionResult> Salvar(TipoRelatorio tipo, [FromBody] SalvarBody corpo, CancellationToken ct)
    {
        try
        {
            await _mediator.Send(new SalvarEnvioAgendadoCommand(tipo, corpo.Ligado, corpo.PausadoDe, corpo.PausadoAte, NomeUsuario(),
                corpo.Horario, corpo.DiasSemana, corpo.Canais, corpo.AvisarFalha, corpo.Opcoes), ct);
            return NoContent();
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { erro = ex.Message });
        }
    }

    public record PausarTodosBody(DateTime De, DateTime Ate);

    [HttpPost("pausar-todos")]
    public async Task<IActionResult> PausarTodos([FromBody] PausarTodosBody corpo, CancellationToken ct)
    {
        try
        {
            await _mediator.Send(new PausarTodosEnviosCommand(corpo.De, corpo.Ate, NomeUsuario()), ct);
            return NoContent();
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { erro = ex.Message });
        }
    }

    public record TesteBody(Guid UsuarioId, int? Canal = null);

    // Enviar teste: só para a pessoa escolhida, na hora, sem mudar destinatários.
    [HttpPost("{tipo}/teste")]
    public async Task<IActionResult> EnviarTeste(TipoRelatorio tipo, [FromBody] TesteBody corpo, CancellationToken ct)
    {
        try
        {
            return Ok(new { mensagem = await _mediator.Send(new EnviarTesteEnvioAgendadoCommand(tipo, corpo.UsuarioId, corpo.Canal), ct) });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { erro = ex.Message });
        }
    }

    private async Task<IActionResult> Executar(Func<Task<IActionResult>> acao)
    {
        try { return await acao(); }
        catch (InvalidOperationException ex) { return BadRequest(new { erro = ex.Message }); }
    }

    public record DestinatarioBody(Guid UsuarioId, Guid? ObraId);

    // Quem recebe, por obra (obraId nulo = Todas as obras).
    [HttpPost("{tipo}/destinatarios")]
    public Task<IActionResult> AdicionarDestinatario(TipoRelatorio tipo, [FromBody] DestinatarioBody corpo, CancellationToken ct) =>
        Executar(async () => { await _mediator.Send(new AdicionarDestinatarioEnvioCommand(tipo, corpo.UsuarioId, corpo.ObraId), ct); return NoContent(); });

    [HttpDelete("{tipo}/destinatarios")]
    public Task<IActionResult> RemoverDestinatario(TipoRelatorio tipo, [FromQuery] Guid usuarioId, [FromQuery] Guid? obraId, CancellationToken ct) =>
        Executar(async () => { await _mediator.Send(new RemoverDestinatarioEnvioCommand(tipo, usuarioId, obraId), ct); return NoContent(); });

    [HttpPost("{tipo}/sugerir")]
    public Task<IActionResult> Sugerir(TipoRelatorio tipo, CancellationToken ct) =>
        Executar(async () => Ok(new { criados = await _mediator.Send(new SugerirDestinatariosEnvioCommand(tipo), ct) }));

    public record CopiarBody(TipoRelatorio DeTipo);

    [HttpPost("{tipo}/copiar")]
    public Task<IActionResult> Copiar(TipoRelatorio tipo, [FromBody] CopiarBody corpo, CancellationToken ct) =>
        Executar(async () => Ok(new { criados = await _mediator.Send(new CopiarDestinatariosEnvioCommand(tipo, corpo.DeTipo), ct) }));

    public record PausaObraBody(DateTime Ate, bool TodosEnvios);

    // Pausa por obra: só este envio ou, com todosEnvios, todos.
    [HttpPut("{tipo}/obras/{obraId:guid}/pausa")]
    public Task<IActionResult> PausarObra(TipoRelatorio tipo, Guid obraId, [FromBody] PausaObraBody corpo, CancellationToken ct) =>
        Executar(async () => { await _mediator.Send(new PausarObraEnvioCommand(tipo, obraId, corpo.Ate, corpo.TodosEnvios, NomeUsuario()), ct); return NoContent(); });

    [HttpDelete("{tipo}/obras/{obraId:guid}/pausa")]
    public Task<IActionResult> TirarPausaObra(TipoRelatorio tipo, Guid obraId, [FromQuery] bool todosEnvios, CancellationToken ct) =>
        Executar(async () => { await _mediator.Send(new TirarPausaObraEnvioCommand(tipo, obraId, todosEnvios), ct); return NoContent(); });

    // Ver como chega: a mensagem como a pessoa vai receber, sem enviar nada.
    [HttpGet("{tipo}/previa")]
    public Task<IActionResult> Previa(TipoRelatorio tipo, CancellationToken ct) =>
        Executar(async () => Ok(await _mediator.Send(new PreviaEnvioQuery(tipo), ct)));
}
