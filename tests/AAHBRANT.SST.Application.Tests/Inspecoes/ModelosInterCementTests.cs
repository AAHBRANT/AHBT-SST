using AAHBRANT.SST.Application.ChecklistModelos.Commands;
using AAHBRANT.SST.Application.Inspecoes.Temas;
using AAHBRANT.SST.Application.Tests.TestSupport;
using AAHBRANT.SST.Application.Veiculos.Commands;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Domain.Enums;
using AAHBRANT.SST.Infrastructure.Documentos;
using AAHBRANT.SST.Infrastructure.Persistencia;
using AAHBRANT.SST.Infrastructure.Persistencia.Seed;
using AAHBRANT.SST.Infrastructure.Seguranca;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.Tests.Inspecoes;

// Modelos da InterCement (23/12/2026): valem só na obra com a opção ligada.
public class ModelosInterCementTests
{
    private static async Task<(SstDbContext Db, Obra Caxitu, Obra Outra, TemaInspecao Extintores)> CenarioAsync()
    {
        var db = DbContextFactory.Criar();
        var caxitu = new Obra { Codigo = "072", Nome = "Caxitu", ExigenciasInterCementDesde = new DateTime(2026, 12, 1) };
        var outra = new Obra { Codigo = "001", Nome = "Outra" };
        var extintores = new TemaInspecao { Nome = "Extintores", PeriodicidadeDiasPadrao = 30 };
        db.AddRange(caxitu, outra, extintores,
            new Usuario { Email = "t@teste.com", Nome = "Técnico", AzureAdObjectId = "oid" },
            new ChecklistModelo { Nome = "Checklist de Extintores", TipoInspecao = TipoInspecao.Tema, TemaInspecaoId = extintores.Id, Versao = 7, Itens = { new ChecklistModeloItem { Ordem = 1, Descricao = "Geral" } } },
            new ChecklistModelo { Nome = "Munck geral", TipoInspecao = TipoInspecao.Veiculo, TipoVeiculo = TipoVeiculo.CaminhaoMunck, Itens = { new ChecklistModeloItem { Ordem = 1, Descricao = "Geral" } } });
        await db.SaveChangesAsync();
        await ModelosInspecaoInterCementSeeder.ExecutarAsync(db);
        return (db, caxitu, outra, extintores);
    }

    private static async Task<ChecklistModelo> ModeloUsadoAsync(SstDbContext db, Guid temaId, Obra obra)
    {
        var item = new ItemInspecionavel { TemaInspecaoId = temaId, ObraId = obra.Id, Identificacao = Guid.NewGuid().ToString() };
        db.Add(item);
        await db.SaveChangesAsync();
        var r = await new ObterOuCriarInspecaoItemCommandHandler(db, new GeradorNumeroDocumentoService(db)).Handle(new(item.Id, "oid"), default);
        var inspecao = await db.Inspecoes.Include(i => i.ChecklistModelo).Include(i => i.Respostas).SingleAsync(i => i.Id == r.InspecaoId);
        Assert.Equal(await db.ChecklistModeloItens.CountAsync(i => i.ChecklistModeloId == inspecao.ChecklistModeloId), inspecao.Respostas.Count);
        return inspecao.ChecklistModelo!;
    }

    [Fact]
    public async Task Inspecao_CaxituUsaInterCement_OutraObraUsaOGeral()
    {
        var (db, caxitu, outra, extintores) = await CenarioAsync();
        Assert.Contains("BR-ST-RE-011", (await ModeloUsadoAsync(db, extintores.Id, caxitu)).Nome);
        Assert.Equal("Checklist de Extintores", (await ModeloUsadoAsync(db, extintores.Id, outra)).Nome);

        // Desligar a opção devolve o geral nas próximas inspeções.
        caxitu.ExigenciasInterCementDesde = null;
        await db.SaveChangesAsync();
        Assert.False((await ModeloUsadoAsync(db, extintores.Id, caxitu)).InterCement);
    }

    [Fact]
    public async Task Munck_SegueAMesmaRegra()
    {
        var (db, caxitu, outra, _) = await CenarioAsync();
        async Task<bool> InterCement(Obra obra)
        {
            var v = new Veiculo { ObraId = obra.Id, Tipo = TipoVeiculo.CaminhaoMunck };
            db.Add(v);
            await db.SaveChangesAsync();
            var r = await new ObterOuCriarInspecaoVeiculoCommandHandler(db, new GeradorNumeroDocumentoService(db)).Handle(new(v.Id, "oid"), default);
            return (await db.Inspecoes.Include(i => i.ChecklistModelo).SingleAsync(i => i.Id == r.InspecaoId)).ChecklistModelo!.InterCement;
        }
        Assert.True(await InterCement(caxitu));
        Assert.False(await InterCement(outra));
    }

    [Fact]
    public async Task Lista_TemaExclusivoSoApareceNaObraInterCement()
    {
        var (db, caxitu, outra, extintores) = await CenarioAsync();
        var h = new ListarTemasInspecaoQueryHandler(db);
        var emCaxitu = await h.Handle(new(caxitu.Id), default);
        var emOutra = await h.Handle(new(outra.Id), default);

        Assert.Contains(emCaxitu, t => t.Nome == "Tirfor" && t.ModeloInterCement && t.TotalItensChecklist == 17);
        Assert.Contains(emCaxitu, t => t.Id == extintores.Id && t.TotalItensChecklist == 18);
        var unico = Assert.Single(emOutra);
        Assert.False(unico.ModeloInterCement);
        Assert.Equal(1, unico.TotalItensChecklist);

        var tirfor = emCaxitu.Single(t => t.Nome == "Tirfor").Id;
        await Assert.ThrowsAsync<InvalidOperationException>(() => new CriarItemInspecionavelCommandHandler(db).Handle(new(tirfor, outra.Id, "T-01", null), default));
        await new CriarItemInspecionavelCommandHandler(db).Handle(new(tirfor, caxitu.Id, "T-01", null), default);
    }

    [Fact]
    public async Task Seeder_NaoRepeteNemDesfazNovaVersaoOuExclusao()
    {
        var (db, caxitu, _, extintores) = await CenarioAsync();
        var v1 = await db.ChecklistModelos.SingleAsync(c => c.InterCement && c.TemaInspecaoId == extintores.Id);
        await new CriarNovaVersaoChecklistModeloCommandHandler(db).Handle(new(v1.Id, new() { new("Ajustado", false, false, false) }), default);
        (await db.TemasInspecao.SingleAsync(t => t.Nome == "Tirfor")).Ativo = false;
        await db.SaveChangesAsync();
        var antes = await db.ChecklistModelos.IgnoreQueryFilters().CountAsync();

        await ModelosInspecaoInterCementSeeder.ExecutarAsync(db);

        Assert.Equal(antes, await db.ChecklistModelos.IgnoreQueryFilters().CountAsync());
        var usado = await ModeloUsadoAsync(db, extintores.Id, caxitu);
        Assert.True(usado.InterCement);
        Assert.Equal(2, usado.Versao);
    }

    [Fact]
    public async Task Pendente_SoInspecionaDepoisDeEditarEAprovar()
    {
        var (db, caxitu, _, _) = await CenarioAsync();
        async Task<TemaInspecaoResumoDto> Tema() => (await new ListarTemasInspecaoQueryHandler(db).Handle(new(caxitu.Id), default)).Single(t => t.Nome == "Hidrantes");
        var aprovar = new AprovarChecklistModeloCommandHandler(db, new CurrentUserService());
        var editar = new CriarNovaVersaoChecklistModeloCommandHandler(db);
        var tema = await Tema();
        Assert.True(tema.AguardandoAprovacao);
        Assert.Equal(0, tema.TotalItensChecklist);
        await Assert.ThrowsAsync<InvalidOperationException>(() => aprovar.Handle(new(tema.ChecklistModeloId!.Value), default));

        await editar.Handle(new(tema.ChecklistModeloId!.Value, new() { new("Hidrante sem vazamento", false, false, false) }), default);
        tema = await Tema();
        Assert.True(tema.AguardandoAprovacao);
        Assert.Contains("aprovado", (await Assert.ThrowsAsync<InvalidOperationException>(() => ModeloUsadoAsync(db, tema.Id, caxitu))).Message);

        await aprovar.Handle(new(tema.ChecklistModeloId!.Value), default);
        Assert.False((await Tema()).AguardandoAprovacao);
        Assert.Equal(1, (await ModeloUsadoAsync(db, tema.Id, caxitu)).Versao);
        await Assert.ThrowsAsync<InvalidOperationException>(() => aprovar.Handle(new(tema.ChecklistModeloId!.Value), default));

        // Já aprovado: editar gera a versão 2, sem voltar para aprovação.
        await editar.Handle(new(tema.ChecklistModeloId!.Value, new() { new("Item novo", false, false, false) }), default);
        var v2 = await ModeloUsadoAsync(db, tema.Id, caxitu);
        Assert.Equal(2, v2.Versao);
    }
}
