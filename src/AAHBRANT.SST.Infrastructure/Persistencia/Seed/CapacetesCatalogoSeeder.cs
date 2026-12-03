using AAHBRANT.SST.Application.CatalogosEpi;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AAHBRANT.SST.Infrastructure.Persistencia.Seed;

// Pedido do usuário (03/12/2026): todo item do catálogo de EPI chamado "Capacete <cor>" passa a usar a foto
// padrão daquela cor (modelo com a logo AAHBRANT), em todas as obras, inclusive os itens antigos
// compartilhados (ObraId nulo). Roda a cada subida da API e só grava o que ainda não está igual à foto padrão,
// então itens novos de obras criadas depois (cadastrados antes de a regra existir) também se acertam sozinhos.
public static class CapacetesCatalogoSeeder
{
    public static async Task ExecutarAsync(IServiceProvider services)
    {
        using var escopo = services.CreateScope();
        var db = escopo.ServiceProvider.GetRequiredService<SstDbContext>();

        var itens = await db.CatalogoEpis.IgnoreQueryFilters()
            .Where(e => EF.Functions.Like(e.Nome, "%capacete%"))
            .ToListAsync();

        var alterados = 0;
        foreach (var item in itens)
            if (CapacetePadrao.AplicarFoto(item)) alterados++;

        if (alterados > 0) await db.SaveChangesAsync();
    }
}
