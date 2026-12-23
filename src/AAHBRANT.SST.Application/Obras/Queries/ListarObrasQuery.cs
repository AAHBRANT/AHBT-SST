using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Application.Obras.Paralisacao;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.Obras.Queries;

public record ListarObrasQuery : IRequest<List<ObraDto>>;

public class ListarObrasQueryHandler : IRequestHandler<ListarObrasQuery, List<ObraDto>>
{
    private readonly IAppDbContext _db;

    public ListarObrasQueryHandler(IAppDbContext db) => _db = db;

    public async Task<List<ObraDto>> Handle(ListarObrasQuery request, CancellationToken ct)
    {
        var obras = await _db.Obras
            .AsNoTracking()
            .OrderBy(o => o.Nome)
            .Select(o => new ObraDto
            {
                Id = o.Id,
                Codigo = o.Codigo,
                Nome = o.Nome,
                Cliente = o.Cliente,
                Status = o.Status,
                DataInicio = o.DataInicio,
                DataPrevisaoTermino = o.DataPrevisaoTermino,
                DataTerminoReal = o.DataTerminoReal,
                Endereco = o.Endereco,
                Cidade = o.Cidade,
                Uf = o.Uf,
                Cep = o.Cep,
                Cnpj = o.Cnpj,
                Cnae = o.Cnae,
                GrauRisco = o.GrauRisco,
                Cno = o.Cno,
                TemLogo = o.LogoConteudo != null,
                MetodosAssinatura = o.MetodosAutenticacaoHabilitados,
                ExigenciasInterCementDesde = o.ExigenciasInterCementDesde
            })
            .ToListAsync(ct);
        await PreenchimentoParalisacaoObra.PreencherAsync(_db, obras, ct);
        return obras;
    }
}
