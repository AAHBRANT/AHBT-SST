using AAHBRANT.SST.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.Contratos.Queries;

public record ObterContratoDetalheQuery(Guid Id) : IRequest<ContratoDetalheDto?>;

public class ObterContratoDetalheQueryHandler : IRequestHandler<ObterContratoDetalheQuery, ContratoDetalheDto?>
{
    private readonly IAppDbContext _db;
    public ObterContratoDetalheQueryHandler(IAppDbContext db) => _db = db;

    public async Task<ContratoDetalheDto?> Handle(ObterContratoDetalheQuery request, CancellationToken ct)
    {
        var contrato = await _db.Contratos
            .Where(c => c.Id == request.Id)
            .Select(c => new
            {
                c.Id, c.EmpresaId, c.ObraId, c.NumeroContrato,
                c.DataInicioVigencia, c.DataFimVigencia, c.Status, OrigemGJuri = c.GJuriContratoId != null,
            })
            .FirstOrDefaultAsync(ct);
        if (contrato is null) return null;

        // Empresa, obra e função são lidas à parte, sem o filtro global (Ativo/escopo): pela navegação obrigatória o
        // INNER JOIN fazia o contrato (ou a vaga) sumir quando a obra/empresa/função era inativada. O contrato acima
        // continua filtrado pelo escopo do usuário; aqui só se leem os nomes dos ids já vinculados a ele.
        var empresaRazaoSocial = await _db.Empresas.IgnoreQueryFilters().AsNoTracking()
            .Where(e => e.Id == contrato.EmpresaId).Select(e => e.RazaoSocial).FirstOrDefaultAsync(ct) ?? string.Empty;
        var obraNome = await _db.Obras.IgnoreQueryFilters().AsNoTracking()
            .Where(o => o.Id == contrato.ObraId).Select(o => o.Nome).FirstOrDefaultAsync(ct) ?? string.Empty;

        var vagasBrutas = await _db.ContratoVagasFuncao
            .Where(v => v.ContratoId == request.Id)
            .Select(v => new { v.Id, v.FuncaoId, v.QuantidadeVagas, v.QuantidadePreenchidas })
            .ToListAsync(ct);
        var funcaoIds = vagasBrutas.Select(v => v.FuncaoId).Distinct().ToList();
        var nomesDasFuncoes = await _db.Funcoes.IgnoreQueryFilters().AsNoTracking()
            .Where(f => funcaoIds.Contains(f.Id))
            .Select(f => new { f.Id, f.Nome })
            .ToDictionaryAsync(f => f.Id, f => f.Nome, ct);
        var vagas = vagasBrutas
            .Select(v => new VagaFuncaoDto(v.Id, v.FuncaoId, nomesDasFuncoes.GetValueOrDefault(v.FuncaoId, string.Empty), v.QuantidadeVagas, v.QuantidadePreenchidas))
            .OrderBy(v => v.FuncaoNome)
            .ToList();

        var arquivoNome = await _db.ArquivosContrato.Where(a => a.ContratoId == request.Id).Select(a => a.NomeArquivo).FirstOrDefaultAsync(ct);

        return new ContratoDetalheDto(
            contrato.Id, contrato.EmpresaId, empresaRazaoSocial, contrato.ObraId, obraNome,
            contrato.NumeroContrato, contrato.DataInicioVigencia, contrato.DataFimVigencia,
            contrato.Status.ToString(), vagas, contrato.OrigemGJuri, arquivoNome is not null, arquivoNome);
    }
}
