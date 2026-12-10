using AAHBRANT.SST.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.Contratos.Queries;

public record ListarContratosPorEmpresaQuery(Guid EmpresaId) : IRequest<List<ContratoDto>>;

public class ListarContratosPorEmpresaQueryHandler : IRequestHandler<ListarContratosPorEmpresaQuery, List<ContratoDto>>
{
    private readonly IAppDbContext _db;
    public ListarContratosPorEmpresaQueryHandler(IAppDbContext db) => _db = db;

    public async Task<List<ContratoDto>> Handle(ListarContratosPorEmpresaQuery request, CancellationToken ct)
    {
        // O nome da obra vem à parte, sem o filtro global da Obra: com `c.Obra!.Nome` o INNER JOIN com obra inativada
        // fazia o contrato sumir. O contrato continua filtrado pelo escopo do usuário; só o nome é lido sem filtro.
        var contratos = await _db.Contratos
            .Where(c => c.EmpresaId == request.EmpresaId)
            .OrderByDescending(c => c.DataInicioVigencia)
            .Select(c => new
            {
                c.Id, c.EmpresaId, c.ObraId, c.NumeroContrato, c.DataInicioVigencia, c.DataFimVigencia, c.Status,
                OrigemGJuri = c.GJuriContratoId != null, TemArquivo = c.Arquivo != null,
            })
            .ToListAsync(ct);

        var obraIds = contratos.Select(c => c.ObraId).Distinct().ToList();
        var nomesDasObras = await _db.Obras.IgnoreQueryFilters().AsNoTracking()
            .Where(o => obraIds.Contains(o.Id))
            .Select(o => new { o.Id, o.Nome })
            .ToDictionaryAsync(o => o.Id, o => o.Nome, ct);

        return contratos.Select(c => new ContratoDto(
                c.Id, c.EmpresaId, c.ObraId, nomesDasObras.GetValueOrDefault(c.ObraId, string.Empty), c.NumeroContrato,
                c.DataInicioVigencia, c.DataFimVigencia, c.Status.ToString(), c.OrigemGJuri, c.TemArquivo))
            .ToList();
    }
}
