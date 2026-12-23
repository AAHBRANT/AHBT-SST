using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Application.Obras.Paralisacao;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.Obras.Queries;

public record ObterObraPorIdQuery(Guid Id) : IRequest<ObraDto?>;

public class ObterObraPorIdQueryHandler : IRequestHandler<ObterObraPorIdQuery, ObraDto?>
{
    private readonly IAppDbContext _db;

    public ObterObraPorIdQueryHandler(IAppDbContext db) => _db = db;

    public async Task<ObraDto?> Handle(ObterObraPorIdQuery request, CancellationToken ct)
    {
        var obra = await _db.Obras
            .Where(o => o.Id == request.Id)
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
            .FirstOrDefaultAsync(ct);
        if (obra is not null) await PreenchimentoParalisacaoObra.PreencherAsync(_db, new[] { obra }, ct);
        return obra;
    }
}
