using AAHBRANT.SST.Api.Autorizacao;
using AAHBRANT.SST.Application.Relatorios;
using AAHBRANT.SST.Domain.Entidades;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AAHBRANT.SST.Api.Controllers;

// Envios agendados (10/12/2026): liga, desliga e pausa cada envio automático. Só o Administrador.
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

    public record SalvarBody(bool Ligado, DateTime? PausadoDe, DateTime? PausadoAte);

    [HttpPut("{tipo}")]
    public async Task<IActionResult> Salvar(TipoRelatorio tipo, [FromBody] SalvarBody corpo, CancellationToken ct)
    {
        try
        {
            await _mediator.Send(new SalvarEnvioAgendadoCommand(tipo, corpo.Ligado, corpo.PausadoDe, corpo.PausadoAte, NomeUsuario()), ct);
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

    public record TesteBody(Guid UsuarioId);

    // Enviar teste: só para a pessoa escolhida, na hora, sem mudar destinatários.
    [HttpPost("{tipo}/teste")]
    public async Task<IActionResult> EnviarTeste(TipoRelatorio tipo, [FromBody] TesteBody corpo, CancellationToken ct)
    {
        try
        {
            return Ok(new { mensagem = await _mediator.Send(new EnviarTesteEnvioAgendadoCommand(tipo, corpo.UsuarioId), ct) });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { erro = ex.Message });
        }
    }
}
