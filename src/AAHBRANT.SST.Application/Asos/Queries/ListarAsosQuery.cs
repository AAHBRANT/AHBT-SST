using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Application.Common.Seguranca;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.Asos.Queries;

public record ListarAsosQuery(Guid? TrabalhadorId = null, Guid? ObraId = null) : IRequest<List<AsoDto>>;

public class ListarAsosQueryHandler : IRequestHandler<ListarAsosQuery, List<AsoDto>>
{
    private readonly IAppDbContext _db;
    private readonly IPermissaoUsuarioAtual? _permissoes;

    public ListarAsosQueryHandler(IAppDbContext db, IPermissaoUsuarioAtual? permissoes = null)
    {
        _db = db;
        _permissoes = permissoes;
    }

    public async Task<List<AsoDto>> Handle(ListarAsosQuery request, CancellationToken ct)
    {
        var query = _db.Asos.AsNoTracking().NoEscopoDoTrabalhador(_db, a => a.TrabalhadorId);

        if (request.TrabalhadorId.HasValue)
            query = query.Where(a => a.TrabalhadorId == request.TrabalhadorId.Value);

        // Filtro por obra via Trabalhador.ObraId — usado pelo Dashboard (que hoje filtra a empresa
        // inteira e recorta no cliente); permite trazer só a obra selecionada direto do servidor.
        if (request.ObraId.HasValue)
            query = query.Where(a => a.Trabalhador != null && a.Trabalhador.ObraId == request.ObraId.Value);

        var asos = await query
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
            .ToListAsync(ct);

        await AsoClinico.OcultarSemPermissaoAsync(_db, _permissoes, asos, ct);

        // Vigente por pessoa e ordem sem empate: validade mais distante primeiro e, no empate, o vigente antes do
        // superado e depois o Id — o resultado nunca depende da ordem em que o banco devolveu as linhas.
        AsoVigente.Marcar(asos);
        return asos
            .OrderByDescending(a => a.DataValidade.Date)
            .ThenBy(a => AsoVigente.Resumo(a), AsoVigente.Comparador)
            .ToList();
    }
}
