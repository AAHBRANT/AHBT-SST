using AAHBRANT.SST.Application.CatalogosEpi;
using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Application.Funcoes;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Domain.Enums;
using AAHBRANT.SST.Infrastructure.Persistencia;
using AAHBRANT.SST.Infrastructure.Seguranca;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AAHBRANT.SST.Application.Tests.Funcoes;

public class CapacetesSugeridosTests
{
    private static (IAppDbContext Db, IMediator Mediator) Criar(string nomeBanco)
    {
        var options = new DbContextOptionsBuilder<SstDbContext>().UseInMemoryDatabase(nomeBanco).Options;
        IAppDbContext db = new SstDbContext(options, new CurrentUserService());
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(db);
        services.AddMediatR(c => c.RegisterServicesFromAssembly(typeof(CapacetePadrao).Assembly));
        return (db, services.BuildServiceProvider().GetRequiredService<IMediator>());
    }

    [Theory]
    [InlineData("Capacete Branco", CorCapacete.Branco)]
    [InlineData("CAPACETE AMARELO com jugular", CorCapacete.Amarelo)]
    [InlineData("Capacete de segurança azul", CorCapacete.Azul)]
    [InlineData("Capacete Marrom", CorCapacete.Marrom)]
    [InlineData("Capacete Cinza", CorCapacete.Cinza)]
    [InlineData("Capacete Laranja", CorCapacete.Laranja)]
    [InlineData("Capacete Verde", CorCapacete.Verde)]
    [InlineData("Capacete Vermelho", CorCapacete.Vermelho)]
    public void CorDoNome_ReconheceCapaceteComCor(string nome, CorCapacete esperada)
        => Assert.Equal(esperada, CapacetePadrao.CorDoNome(nome));

    [Theory]
    [InlineData("Bota de segurança branca")]
    [InlineData("Capacete")]
    [InlineData("Capacete preto")]
    [InlineData("")]
    [InlineData(null)]
    public void CorDoNome_IgnoraQuemNaoEhCapaceteComCor(string? nome)
        => Assert.Null(CapacetePadrao.CorDoNome(nome));

    [Fact]
    public void AplicarFoto_GravaAFotoDaCorUmaVezSo()
    {
        var epi = new CatalogoEpi { Nome = "Capacete Cinza", FotoConteudo = new byte[] { 1, 2, 3 }, FotoContentType = "image/jpeg" };

        Assert.True(CapacetePadrao.AplicarFoto(epi));
        Assert.Equal("image/png", epi.FotoContentType);
        Assert.Equal(CapacetePadrao.Imagem(CorCapacete.Cinza), epi.FotoConteudo);
        Assert.False(CapacetePadrao.AplicarFoto(epi));
        Assert.False(CapacetePadrao.AplicarFoto(new CatalogoEpi { Nome = "Luva de raspa" }));
    }

    [Fact]
    public void TodasAsOitoCoresTemFotoEmbutida()
    {
        foreach (var cor in new[] { CorCapacete.Branco, CorCapacete.Amarelo, CorCapacete.Azul, CorCapacete.Marrom, CorCapacete.Verde, CorCapacete.Vermelho, CorCapacete.Laranja, CorCapacete.Cinza })
            Assert.True(CapacetePadrao.Imagem(cor)?.Length > 1000, cor.ToString());
    }

    [Fact]
    public async Task Sugeridos_AprovarVinculaNaMatrizERecusarTiraDaLista()
    {
        var (db, mediator) = Criar(nameof(Sugeridos_AprovarVinculaNaMatrizERecusarTiraDaLista));
        var obra = new Obra { Nome = "Obra A" };
        var outraObra = new Obra { Nome = "Obra B" };
        db.Obras.AddRange(obra, outraObra);
        var engenheiro = new Funcao { Nome = "Engenheiro Civil", CorCapacete = CorCapacete.Branco };
        var pedreiro = new Funcao { Nome = "Pedreiro", CorCapacete = CorCapacete.SemPadrao };
        var almoxarife = new Funcao { Nome = "Almoxarife" };
        db.Funcoes.AddRange(engenheiro, pedreiro, almoxarife);
        var branco = new CatalogoEpi { Nome = "Capacete Branco", ObraId = obra.Id, VidaUtilEmMeses = 12 };
        var amarelo = new CatalogoEpi { Nome = "Capacete Amarelo", ObraId = obra.Id, VidaUtilEmMeses = 12 };
        var brancoOutraObra = new CatalogoEpi { Nome = "Capacete Branco", ObraId = outraObra.Id, VidaUtilEmMeses = 12 };
        db.CatalogoEpis.AddRange(branco, amarelo, brancoOutraObra);
        await db.SaveChangesAsync();

        var lista = await mediator.Send(new ListarCapacetesSugeridosQuery(obra.Id));
        Assert.Equal(2, lista.Count);
        Assert.All(lista, i => Assert.Equal("pendente", i.Status));
        Assert.Equal(branco.Id, lista.Single(i => i.FuncaoId == engenheiro.Id).CatalogoEpiId);
        // Pedreiro sem cor gravada usa a do padrão pelo nome (amarelo); almoxarife não tem cor, então não aparece.
        Assert.Equal(amarelo.Id, lista.Single(i => i.FuncaoId == pedreiro.Id).CatalogoEpiId);

        await mediator.Send(new AprovarCapaceteFuncaoCommand(obra.Id, engenheiro.Id, branco.Id));
        await mediator.Send(new RecusarCapaceteFuncaoCommand(obra.Id, pedreiro.Id, amarelo.Id));

        Assert.True(await db.MatrizEpiFuncoes.AnyAsync(m => m.ObraId == obra.Id && m.FuncaoId == engenheiro.Id && m.CatalogoEpiId == branco.Id));
        var depois = await mediator.Send(new ListarCapacetesSugeridosQuery(obra.Id));
        var restante = Assert.Single(depois);
        Assert.Equal(pedreiro.Id, restante.FuncaoId);
        Assert.Equal("recusado", restante.Status);

        // Aprovar depois de recusar vale e tira da lista.
        await mediator.Send(new AprovarCapaceteFuncaoCommand(obra.Id, pedreiro.Id, amarelo.Id));
        Assert.Empty(await mediator.Send(new ListarCapacetesSugeridosQuery(obra.Id)));
    }

    [Fact]
    public async Task Aprovar_MantemOsEpisQueAFuncaoJaTinhaNaMatrizAntiga()
    {
        var (db, mediator) = Criar(nameof(Aprovar_MantemOsEpisQueAFuncaoJaTinhaNaMatrizAntiga));
        var obra = new Obra { Nome = "Obra A" };
        db.Obras.Add(obra);
        var funcao = new Funcao { Nome = "Mestre de Obras", CorCapacete = CorCapacete.Branco };
        db.Funcoes.Add(funcao);
        var luva = new CatalogoEpi { Nome = "Luva", ObraId = null, VidaUtilEmMeses = 6 };
        var capacete = new CatalogoEpi { Nome = "Capacete Branco", ObraId = obra.Id, VidaUtilEmMeses = 12 };
        db.CatalogoEpis.AddRange(luva, capacete);
        db.MatrizEpiFuncoes.Add(new MatrizEpiFuncao { FuncaoId = funcao.Id, CatalogoEpiId = luva.Id, ObraId = null });
        await db.SaveChangesAsync();

        await mediator.Send(new AprovarCapaceteFuncaoCommand(obra.Id, funcao.Id, capacete.Id));

        var idsDaObra = await db.MatrizEpiFuncoes.ParaObra(obra.Id).Where(m => m.FuncaoId == funcao.Id).Select(m => m.CatalogoEpiId).ToListAsync();
        Assert.Equal(new[] { luva.Id, capacete.Id }.OrderBy(x => x), idsDaObra.OrderBy(x => x));
    }

    [Fact]
    public async Task Aprovar_RecusaItemQueNaoEhCapaceteComCor()
    {
        var (db, mediator) = Criar(nameof(Aprovar_RecusaItemQueNaoEhCapaceteComCor));
        var obra = new Obra { Nome = "Obra A" };
        db.Obras.Add(obra);
        var funcao = new Funcao { Nome = "Pedreiro" };
        db.Funcoes.Add(funcao);
        var luva = new CatalogoEpi { Nome = "Luva", ObraId = obra.Id, VidaUtilEmMeses = 6 };
        db.CatalogoEpis.Add(luva);
        await db.SaveChangesAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() => mediator.Send(new AprovarCapaceteFuncaoCommand(obra.Id, funcao.Id, luva.Id)));
    }
}
