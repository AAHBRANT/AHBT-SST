using System.Security.Claims;
using AAHBRANT.SST.Api.Autorizacao;
using AAHBRANT.SST.Application.Usuarios;
using AAHBRANT.SST.Application.Usuarios.Commands;
using AAHBRANT.SST.Application.Usuarios.Queries;
using AAHBRANT.SST.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AAHBRANT.SST.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class UsuariosController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly IConfiguration _configuracao;

    public UsuariosController(IMediator mediator, IConfiguration configuracao)
    {
        _mediator = mediator;
        _configuracao = configuracao;
    }

    // "Quem sou eu": nome, se é Administrador e os códigos de permissão de quem está logado. A tela
    // usa isto para não oferecer ação que o servidor vai recusar — hoje, o botão de excluir
    // registro. A identidade sai do claim do token, nunca de parâmetro da requisição.
    [Authorize(Policy = PoliticasAutorizacao.QualquerUsuarioAutenticado)]
    [HttpGet("eu")]
    public async Task<ActionResult<UsuarioLogadoDto>> Eu(CancellationToken ct)
    {
        var azureAdObjectId = User.FindFirst("oid")?.Value ?? User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        var nomeToken = User.FindFirst("name")?.Value ?? User.FindFirst(ClaimTypes.Name)?.Value;
        var emailToken = User.FindFirst("preferred_username")?.Value
            ?? User.FindFirst("upn")?.Value
            ?? User.FindFirst(ClaimTypes.Upn)?.Value
            ?? User.FindFirst(ClaimTypes.Email)?.Value;
        // Mesma flag de PermissaoAuthorizationHandler e EscopoPorObraMiddleware: com o Entra ID
        // desligado (desenvolvimento), o servidor não checa nada e a tela precisa saber disso.
        var autenticacaoHabilitada = !string.IsNullOrWhiteSpace(_configuracao["AzureAd:TenantId"]);
        return Ok(await _mediator.Send(new ObterUsuarioLogadoQuery(azureAdObjectId, autenticacaoHabilitada, nomeToken, emailToken), ct));
    }

    // Lista mínima (id + nome) de usuários ativos para seletores de responsável — ex.: aviso da inspeção
    // periódica. Liberada a qualquer usuário autenticado: quem cadastra EPC/veículo não tem "usuario:ver".
    [Authorize(Policy = PoliticasAutorizacao.QualquerUsuarioAutenticado)]
    [HttpGet("opcoes")]
    public async Task<ActionResult> Opcoes(CancellationToken ct)
    {
        var usuarios = await _mediator.Send(new ListarUsuariosQuery(StatusUsuario.Ativo), ct);
        return Ok(usuarios.Select(u => new { u.Id, u.Nome }));
    }

    [Authorize(Policy = "usuario:ver")]
    [HttpGet]
    public async Task<ActionResult<List<UsuarioDto>>> Listar([FromQuery] StatusUsuario? status)
    {
        var resultado = await _mediator.Send(new ListarUsuariosQuery(status));
        return Ok(resultado);
    }

    [Authorize(Policy = "usuario:ver")]
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<UsuarioDto>> ObterPorId(Guid id)
    {
        var resultado = await _mediator.Send(new ObterUsuarioPorIdQuery(id));
        return resultado is null ? NotFound() : Ok(resultado);
    }

    [Authorize(Policy = "usuario:criar")]
    [HttpPost]
    public async Task<ActionResult<Guid>> Criar(CriarUsuarioCommand command)
    {
        var id = await _mediator.Send(command);
        return CreatedAtAction(nameof(ObterPorId), new { id }, id);
    }

    // Usuário que não é funcionário (PJ): cria o cadastro de prestador, fora do efetivo, e já vincula o usuário a ele.
    public record CriarPrestadorRequest(string Cpf, Guid ObraId, Guid FuncaoId);

    [Authorize(Policy = "usuario:editar")]
    [HttpPost("{id:guid}/prestador")]
    public async Task<IActionResult> CriarPrestador(Guid id, CriarPrestadorRequest corpo, CancellationToken ct)
        => Ok(new { trabalhadorId = await _mediator.Send(new CriarPrestadorUsuarioCommand(id, corpo.Cpf, corpo.ObraId, corpo.FuncaoId), ct) });

    [Authorize(Policy = "usuario:editar")]
    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Atualizar(Guid id, AtualizarUsuarioCommand command)
    {
        if (id != command.Id) return BadRequest();
        await _mediator.Send(command);
        return NoContent();
    }

    [Authorize(Policy = PoliticasAutorizacao.SomenteAdministrador)]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Excluir(Guid id)
    {
        await _mediator.Send(new ExcluirUsuarioCommand(id));
        return NoContent();
    }

    [Authorize(Policy = "usuario:editar")]
    [HttpPost("perfis-obra")]
    public async Task<ActionResult<Guid>> AtribuirPerfilObra(AtribuirPerfilObraCommand command)
    {
        // Identidade de quem concede vem sempre do token — qualquer valor enviado no corpo é descartado.
        var solicitante = User.FindFirst("oid")?.Value ?? User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        var autenticacaoHabilitada = !string.IsNullOrWhiteSpace(_configuracao["AzureAd:TenantId"]);
        var id = await _mediator.Send(command with
        {
            SolicitanteAzureAdObjectId = solicitante,
            AutenticacaoHabilitada = autenticacaoHabilitada
        });
        return Ok(id);
    }

    [Authorize(Policy = "usuario:excluir")]
    [HttpDelete("perfis-obra/{id:guid}")]
    public async Task<IActionResult> RemoverPerfilObra(Guid id)
    {
        await _mediator.Send(new RemoverPerfilObraCommand(id));
        return NoContent();
    }
}
