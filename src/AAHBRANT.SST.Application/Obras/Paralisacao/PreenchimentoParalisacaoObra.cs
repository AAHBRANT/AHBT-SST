using AAHBRANT.SST.Application.Common;
using AAHBRANT.SST.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.Obras.Paralisacao;

internal static class PreenchimentoParalisacaoObra
{
    // Uma consulta extra (sem Include) para todas as obras da lista.
    public static async Task PreencherAsync(IAppDbContext db, IReadOnlyCollection<ObraDto> obras, CancellationToken ct)
    {
        if (obras.Count == 0) return;
        var ids = obras.Select(o => o.Id).ToList();
        var periodos = await db.ParalisacoesObra.AsNoTracking().Where(p => ids.Contains(p.ObraId))
            .OrderBy(p => p.DataInicio).ToListAsync(ct);
        var hoje = FusoBrasilia.Hoje();
        var porObra = periodos.ToLookup(p => p.ObraId);
        foreach (var o in obras)
        {
            var lista = porObra[o.Id].ToList();
            o.PeriodosParalisacao = lista.Select(p => new PeriodoParalisacaoDto(p.DataInicio.Date, p.DataRetorno?.Date)).ToList();
            var aberta = lista.FirstOrDefault(p => p.DataRetorno == null)
                ?? lista.FirstOrDefault(p => p.ContemDia(hoje));
            o.ParalisacaoAtual = aberta is null ? null : ParalisacaoObraMapeamento.ParaDto(aberta, hoje);
        }
    }
}
