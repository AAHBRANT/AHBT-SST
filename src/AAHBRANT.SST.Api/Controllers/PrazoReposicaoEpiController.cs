using AAHBRANT.SST.Api.Autorizacao;
using AAHBRANT.SST.Application.EstoquesEpi.Minimo;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AAHBRANT.SST.Api.Controllers;

// Administração > Integrações > Prazo de reposição: padrão usado pelas obras sem histórico no G-NESIS.
[ApiController]
[Route("api/administracao/prazo-reposicao-epi")]
[Authorize(Policy = PoliticasAutorizacao.SomenteAdministrador)]
public class PrazoReposicaoEpiController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Obter(CancellationToken ct)
        => Ok(await mediator.Send(new ObterPrazoReposicaoConfiguracaoQuery(), ct));

    [HttpPut("padrao")]
    public async Task<IActionResult> DefinirPadrao(DefinirPrazoReposicaoPadraoBody body, CancellationToken ct)
    {
        await mediator.Send(new DefinirPrazoReposicaoPadraoCommand(body.Dias), ct);
        return NoContent();
    }
}

public record DefinirPrazoReposicaoPadraoBody(int Dias);
