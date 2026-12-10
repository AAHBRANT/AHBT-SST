using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Application.Common.Seguranca;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.Asos;

// Campos clínicos do ASO (LGPD, dado de saúde — 10/12/2026): só saem preenchidos para quem tem
// aso:ver_clinico NA obra do trabalhador. Quem tem só aso:ver_status continua vendo tipo, datas,
// resultado (Apto/Inapto) e médico, que é o "status" da matriz (docs/RBAC-Matrix.md, módulo ASO).
public static class AsoClinico
{
    public static async Task OcultarSemPermissaoAsync(
        IAppDbContext db, IPermissaoUsuarioAtual? permissoes, IReadOnlyCollection<AsoDto> asos, CancellationToken ct)
    {
        if (asos.Count == 0) return;

        var escopo = await permissoes.EscopoAsync(PermissoesDadoSensivel.AsoVerClinico, ct);
        if (escopo.Global) return;

        var obraPorTrabalhador = new Dictionary<Guid, Guid>();
        if (escopo.TemPermissao)
        {
            // IgnoreQueryFilters: a obra serve só para decidir a permissão; um trabalhador inativado
            // continua com a obra dele, e sem ela o campo ficaria oculto (falha fechada, não vaza).
            var ids = asos.Select(a => a.TrabalhadorId).Distinct().ToList();
            obraPorTrabalhador = await db.Trabalhadores.IgnoreQueryFilters().AsNoTracking()
                .Where(t => ids.Contains(t.Id))
                .Select(t => new { t.Id, t.ObraId })
                .ToDictionaryAsync(t => t.Id, t => t.ObraId, ct);
        }

        foreach (var aso in asos)
        {
            var permitido = obraPorTrabalhador.TryGetValue(aso.TrabalhadorId, out var obraId) && escopo.Permite(obraId);
            if (!permitido) aso.ObservacoesClinicas = null;
        }
    }

    public static async Task<bool> PodeVerAsync(IPermissaoUsuarioAtual? permissoes, Guid obraId, CancellationToken ct)
        => (await permissoes.EscopoAsync(PermissoesDadoSensivel.AsoVerClinico, ct)).Permite(obraId);
}
