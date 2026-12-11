using AAHBRANT.SST.Application.Relatorios;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AAHBRANT.SST.Api.Controllers;

// Itens a regularizar (11/12/2026): a lista do aviso diário para quem está logado. É a tela que o botão
// "Ver no SST" do WhatsApp abre. A leitura respeita o escopo por obra (filtro global).
[ApiController]
[Authorize]
[Route("api/itens-a-regularizar")]
public class ItensARegularizarController : ControllerBase
{
    private readonly IMediator _mediator;

    public ItensARegularizarController(IMediator mediator) => _mediator = mediator;

    [HttpGet]
    public async Task<IActionResult> Listar(CancellationToken ct)
        => Ok(await _mediator.Send(new ListarItensARegularizarQuery(), ct));
}
