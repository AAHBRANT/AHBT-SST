using AAHBRANT.SST.Api.Autorizacao;
using AAHBRANT.SST.Application.Funcoes;
using AAHBRANT.SST.Application.Funcoes.Commands;
using AAHBRANT.SST.Application.Funcoes.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AAHBRANT.SST.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class FuncoesController : ControllerBase
{
    private readonly IMediator _mediator;

    public FuncoesController(IMediator mediator) => _mediator = mediator;

    [Authorize(Policy = "organizacional:ver")]
    [HttpGet]
    public async Task<IActionResult> Listar(CancellationToken ct)
        => Ok(await _mediator.Send(new ListarFuncoesQuery(), ct));

    [Authorize(Policy = "organizacional:ver")]
    [HttpGet("duplicadas")]
    public async Task<IActionResult> ListarDuplicadas(CancellationToken ct)
        => Ok(await _mediator.Send(new ListarFuncoesDuplicadasQuery(), ct));

    [Authorize(Policy = "organizacional:excluir")]
    [HttpPost("duplicadas/mesclar")]
    public async Task<IActionResult> MesclarDuplicada(MesclarFuncaoDuplicadaCommand command, CancellationToken ct)
    {
        await _mediator.Send(command, ct);
        return NoContent();
    }

    [Authorize(Policy = "organizacional:ver")]
    [HttpGet("orfas")]
    public async Task<IActionResult> ListarOrfas(CancellationToken ct)
        => Ok(await _mediator.Send(new ListarFuncoesOrfasQuery(), ct));

    [Authorize(Policy = "organizacional:excluir")]
    [HttpPost("orfas/excluir")]
    public async Task<IActionResult> ExcluirOrfas(ExcluirFuncoesOrfasCommand command, CancellationToken ct)
        => Ok(new { quantidadeExcluida = await _mediator.Send(command, ct) });

    // Diagnóstico/correção de emergência (22/09) — ver comentário em
    // ListarFuncoesInativasComTrabalhadorQuery/ReativarFuncaoCommand.
    [Authorize(Policy = "organizacional:ver")]
    [HttpGet("inativas-com-trabalhador")]
    public async Task<IActionResult> ListarInativasComTrabalhador(CancellationToken ct)
        => Ok(await _mediator.Send(new ListarFuncoesInativasComTrabalhadorQuery(), ct));

    [Authorize(Policy = "organizacional:editar")]
    [HttpPost("{id:guid}/reativar")]
    public async Task<IActionResult> Reativar(Guid id, CancellationToken ct)
    {
        await _mediator.Send(new ReativarFuncaoCommand(id), ct);
        return NoContent();
    }

    // Pedido do usuário (22/09): visão ampla pra revisão manual — ver comentário em
    // ListarFuncoesSemTrabalhadorQuery.
    [Authorize(Policy = "organizacional:ver")]
    [HttpGet("sem-trabalhador")]
    public async Task<IActionResult> ListarSemTrabalhador(CancellationToken ct)
        => Ok(await _mediator.Send(new ListarFuncoesSemTrabalhadorQuery(), ct));

    // Cor do capacete por função (padrão AAHBRANT): a sugestão sai do nome da função; quem grava é o aplicar,
    // depois da conferência na tela. Mesma autorização de editar função.
    [Authorize(Policy = "organizacional:editar")]
    [HttpGet("cor-capacete/sugestoes")]
    public async Task<IActionResult> ListarSugestoesCorCapacete(CancellationToken ct)
        => Ok(await _mediator.Send(new ListarSugestoesCorCapaceteQuery(), ct));

    [Authorize(Policy = "organizacional:editar")]
    [HttpPost("cor-capacete/aplicar")]
    public async Task<IActionResult> AplicarCorCapacete([FromBody] List<AplicarCorCapaceteItem> itens, CancellationToken ct)
    {
        await _mediator.Send(new AplicarCorCapaceteFuncoesCommand(itens ?? new List<AplicarCorCapaceteItem>()), ct);
        return NoContent();
    }

    [Authorize(Policy = "organizacional:ver")]
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> ObterPorId(Guid id, CancellationToken ct)
    {
        var funcao = await _mediator.Send(new ObterFuncaoPorIdQuery(id), ct);
        return funcao is null ? NotFound() : Ok(funcao);
    }

    [Authorize(Policy = "organizacional:criar")]
    [HttpPost]
    public async Task<IActionResult> Criar(CriarFuncaoCommand command, CancellationToken ct)
    {
        var id = await _mediator.Send(command, ct);
        return CreatedAtAction(nameof(ObterPorId), new { id }, new { id });
    }

    [Authorize(Policy = "organizacional:editar")]
    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Atualizar(Guid id, AtualizarFuncaoCommand command, CancellationToken ct)
    {
        if (id != command.Id) return BadRequest("Id da rota difere do corpo da requisição.");
        await _mediator.Send(command, ct);
        return NoContent();
    }

    [Authorize(Policy = PoliticasAutorizacao.SomenteAdministrador)]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Excluir(Guid id, CancellationToken ct)
    {
        await _mediator.Send(new ExcluirFuncaoCommand(id), ct);
        return NoContent();
    }

    // Capacetes sugeridos pela cor da função, para o técnico/engenheiro de segurança aprovar ou recusar (03/12/2026).
    [Authorize(Policy = "organizacional:ver")]
    [HttpGet("capacetes-sugeridos")]
    public async Task<IActionResult> ListarCapacetesSugeridos([FromQuery] Guid obraId, CancellationToken ct)
        => Ok(await _mediator.Send(new ListarCapacetesSugeridosQuery(obraId), ct));

    [Authorize(Policy = "organizacional:editar")]
    [HttpPost("{id:guid}/capacete-sugerido/aprovar")]
    public async Task<IActionResult> AprovarCapacete(Guid id, DecidirCapaceteRequest request, CancellationToken ct)
    {
        await _mediator.Send(new AprovarCapaceteFuncaoCommand(request.ObraId, id, request.CatalogoEpiId), ct);
        return NoContent();
    }

    [Authorize(Policy = "organizacional:editar")]
    [HttpPost("{id:guid}/capacete-sugerido/recusar")]
    public async Task<IActionResult> RecusarCapacete(Guid id, DecidirCapaceteRequest request, CancellationToken ct)
    {
        await _mediator.Send(new RecusarCapaceteFuncaoCommand(request.ObraId, id, request.CatalogoEpiId), ct);
        return NoContent();
    }

    [Authorize(Policy = "organizacional:ver")]
    [HttpGet("{id:guid}/epis")]
    public async Task<IActionResult> ListarEpis(Guid id, [FromQuery] Guid? obraId, CancellationToken ct)
        => Ok(await _mediator.Send(new ListarEpisPorFuncaoQuery(id, obraId), ct));

    [Authorize(Policy = "organizacional:editar")]
    [HttpPut("{id:guid}/epis")]
    public async Task<IActionResult> DefinirEpis(Guid id, DefinirEpisRequest request, CancellationToken ct)
    {
        await _mediator.Send(new DefinirMatrizEpiFuncaoCommand(id, request.CatalogoEpiIds, request.ObraId), ct);
        return NoContent();
    }

    [Authorize(Policy = "organizacional:ver")]
    [HttpGet("{id:guid}/uniformes")]
    public async Task<IActionResult> ListarUniformes(Guid id, CancellationToken ct)
        => Ok(await _mediator.Send(new ListarUniformesPorFuncaoQuery(id), ct));

    [Authorize(Policy = "organizacional:editar")]
    [HttpPut("{id:guid}/uniformes")]
    public async Task<IActionResult> DefinirUniformes(Guid id, DefinirUniformesRequest request, CancellationToken ct)
    {
        await _mediator.Send(new DefinirMatrizUniformeFuncaoCommand(id, request.CatalogoUniformeIds), ct);
        return NoContent();
    }

    [Authorize(Policy = "organizacional:ver")]
    [HttpGet("{id:guid}/treinamentos-obrigatorios")]
    public async Task<IActionResult> ListarTreinamentosObrigatorios(Guid id, CancellationToken ct)
        => Ok(await _mediator.Send(new ListarTreinamentosObrigatoriosPorFuncaoQuery(id), ct));

    [Authorize(Policy = "organizacional:editar")]
    [HttpPut("{id:guid}/treinamentos-obrigatorios")]
    public async Task<IActionResult> DefinirTreinamentosObrigatorios(Guid id, DefinirTreinamentosObrigatoriosRequest request, CancellationToken ct)
    {
        await _mediator.Send(new DefinirMatrizTreinamentoFuncaoCommand(id, request.CursoTreinamentoIds), ct);
        return NoContent();
    }
}

public record DecidirCapaceteRequest(Guid ObraId, Guid CatalogoEpiId);
public record DefinirEpisRequest(List<Guid> CatalogoEpiIds, Guid? ObraId = null);
public record DefinirTreinamentosObrigatoriosRequest(List<Guid> CursoTreinamentoIds);
public record DefinirUniformesRequest(List<Guid> CatalogoUniformeIds);
