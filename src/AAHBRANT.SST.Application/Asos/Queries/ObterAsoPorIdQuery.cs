using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Application.Common.Seguranca;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.Asos.Queries;

public record ObterAsoPorIdQuery(Guid Id) : IRequest<AsoDto?>;

public class ObterAsoPorIdQueryHandler : IRequestHandler<ObterAsoPorIdQuery, AsoDto?>
{
    private readonly IAppDbContext _db;
    private readonly IPermissaoUsuarioAtual? _permissoes;

    public ObterAsoPorIdQueryHandler(IAppDbContext db, IPermissaoUsuarioAtual? permissoes = null)
    {
        _db = db;
        _permissoes = permissoes;
    }

    public async Task<AsoDto?> Handle(ObterAsoPorIdQuery request, CancellationToken ct)
    {
        var aso = await _db.Asos
            .Where(a => a.Id == request.Id)
            .NoEscopoDoTrabalhador(_db, a => a.TrabalhadorId)
            .Select(a => new AsoDto
            {
                Id = a.Id,
                TrabalhadorId = a.TrabalhadorId,
                Tipo = a.Tipo,
                DataExame = a.DataExame,
                DataValidade = a.DataValidade,
                ResultadoStatus = a.ResultadoStatus,
                MedicoNome = a.MedicoNome,
                MedicoCrm = a.MedicoCrm,
                ObservacoesClinicas = a.ObservacoesClinicas
            })
            .FirstOrDefaultAsync(ct);

        if (aso is not null)
            await AsoClinico.OcultarSemPermissaoAsync(_db, _permissoes, new[] { aso }, ct);
        return aso;
    }
}
