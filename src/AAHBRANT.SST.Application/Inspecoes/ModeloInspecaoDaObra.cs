using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Domain.Entidades;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.Inspecoes;

// Regra única de qual checklist vale na obra (23/12/2026): obra que segue a InterCement usa o modelo dela quando
// existe; sem modelo InterCement para o assunto, ou em qualquer outra obra, vale o geral.
public static class ModeloInspecaoDaObra
{
    public static Task<bool> SegueInterCementAsync(IAppDbContext db, Guid obraId, CancellationToken ct) =>
        db.Obras.AnyAsync(o => o.Id == obraId && o.ExigenciasInterCementDesde != null, ct);

    public static IOrderedQueryable<ChecklistModelo> VigentePrimeiro(this IQueryable<ChecklistModelo> modelos, bool segueInterCement) =>
        modelos.Where(c => !c.AguardandoAprovacao && (segueInterCement || !c.InterCement)).OrderByDescending(c => c.InterCement).ThenByDescending(c => c.Versao);
}
