using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Domain.Enums;
using AAHBRANT.SST.Infrastructure.Persistencia;
using AAHBRANT.SST.Infrastructure.Persistencia.Seed;
using AAHBRANT.SST.Infrastructure.Seguranca;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AAHBRANT.SST.Infrastructure.Tests.Seed;

// aso:ver_clinico passou a ser checada (10/12/2026): Administrador, Engenheiro/Técnico de Segurança e
// Médico do Trabalho que já tinham aso:ver_status recebem aso:ver_clinico no mesmo escopo, uma vez só.
public class RbacSeederAsoClinicoTests
{
    static RbacSeederAsoClinicoTests()
    {
        CpfCriptografiaContexto.Configurar(
            chaveCriptografia: Enumerable.Repeat((byte)1, 32).ToArray(),
            chaveHash: Enumerable.Repeat((byte)2, 32).ToArray());
    }

    private static ServiceProvider CriarServiceProvider()
    {
        var services = new ServiceCollection();
        var nome = Guid.NewGuid().ToString();
        services.AddDbContext<SstDbContext>(options => options.UseInMemoryDatabase(nome));
        services.AddScoped<ICurrentUserService, CurrentUserService>();
        return services.BuildServiceProvider();
    }

    private static async Task ConcederVerStatusAsync(ServiceProvider provider, TipoPerfilAcesso tipo, EscopoAcesso escopo)
    {
        using var scope = provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SstDbContext>();
        var perfil = await db.PerfisAcesso.SingleAsync(p => p.Tipo == tipo);
        var verStatus = await db.Permissoes.SingleAsync(p => p.Codigo == "aso:ver_status");
        db.PerfisAcessoPermissoes.Add(new PerfilAcessoPermissao { PerfilAcessoId = perfil.Id, PermissaoId = verStatus.Id, Escopo = escopo });
        await db.SaveChangesAsync();
    }

    private static async Task<List<(TipoPerfilAcesso? Tipo, EscopoAcesso Escopo, bool Ativo)>> LinhasClinicoAsync(ServiceProvider provider)
    {
        using var scope = provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SstDbContext>();
        return (await db.PerfisAcessoPermissoes.IgnoreQueryFilters()
                .Where(pp => pp.Permissao!.Codigo == "aso:ver_clinico")
                .Select(pp => new { pp.PerfilAcesso!.Tipo, pp.Escopo, pp.Ativo })
                .ToListAsync())
            .Select(x => (x.Tipo, x.Escopo, x.Ativo)).ToList();
    }

    [Fact]
    public async Task PerfisQueJaViamStatus_RecebemClinicoNoMesmoEscopo_DemaisNao()
    {
        var provider = CriarServiceProvider();
        await RbacSeeder.ExecutarAsync(provider);
        await ConcederVerStatusAsync(provider, TipoPerfilAcesso.TecnicoSeguranca, EscopoAcesso.Obra);
        await ConcederVerStatusAsync(provider, TipoPerfilAcesso.Administrador, EscopoAcesso.Global);
        await ConcederVerStatusAsync(provider, TipoPerfilAcesso.Rh, EscopoAcesso.Global);

        await RbacSeeder.ExecutarAsync(provider);
        await RbacSeeder.ExecutarAsync(provider);

        var linhas = await LinhasClinicoAsync(provider);
        Assert.Equal(2, linhas.Count);
        Assert.Contains((TipoPerfilAcesso.TecnicoSeguranca, EscopoAcesso.Obra, true), linhas);
        Assert.Contains((TipoPerfilAcesso.Administrador, EscopoAcesso.Global, true), linhas);
    }

    [Fact]
    public async Task AdminRemoveuClinico_SeederNaoDevolve()
    {
        var provider = CriarServiceProvider();
        await RbacSeeder.ExecutarAsync(provider);
        await ConcederVerStatusAsync(provider, TipoPerfilAcesso.EngenheiroSeguranca, EscopoAcesso.Obra);
        await RbacSeeder.ExecutarAsync(provider);

        using (var scope = provider.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SstDbContext>();
            var linha = await db.PerfisAcessoPermissoes.SingleAsync(pp => pp.Permissao!.Codigo == "aso:ver_clinico");
            db.PerfisAcessoPermissoes.Remove(linha); // soft delete (AplicarAuditoria)
            await db.SaveChangesAsync();
        }

        await RbacSeeder.ExecutarAsync(provider);

        var linhas = await LinhasClinicoAsync(provider);
        Assert.Single(linhas);
        Assert.False(linhas[0].Ativo);
    }
}
