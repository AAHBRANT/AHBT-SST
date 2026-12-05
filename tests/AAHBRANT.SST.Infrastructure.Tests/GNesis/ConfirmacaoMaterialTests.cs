using AAHBRANT.SST.Application.IntegracaoGsupri;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Infrastructure.Integracao.Gsupri;
using AAHBRANT.SST.Infrastructure.Persistencia;
using AAHBRANT.SST.Infrastructure.Seguranca;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace AAHBRANT.SST.Infrastructure.Tests.GNesis;

public class ConfirmacaoMaterialTests
{
    private sealed record Cenario(SstDbContext Db, CurrentUserService Usuario, IntegracaoGsupriService Servico, Obra ObraA, Obra ObraB, CatalogoEpi Capacete);

    private static async Task<Cenario> Criar()
    {
        var usuario = new CurrentUserService();
        var db = new SstDbContext(new DbContextOptionsBuilder<SstDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options, usuario);
        var servico = new IntegracaoGsupriService(db, usuario, new ConfigurationBuilder().Build());
        var a = new Obra { Nome = "Obra A", Codigo = "A" };
        var b = new Obra { Nome = "Obra B", Codigo = "B" };
        var capacete = new CatalogoEpi { Nome = "Capacete de segurança" };
        db.AddRange(a, b, capacete); await db.SaveChangesAsync();
        await servico.VincularObraAsync(new("A", a.Id), default);
        await servico.VincularObraAsync(new("B", b.Id), default);
        // Chegam como o Worker entrega: sem vínculo de produto, então ficam pendentes.
        await servico.ReceberAsync(Payload("REC-A", "A", "A.001", "Capacete branco classe B", "UN", 10), default);
        await servico.ReceberAsync(Payload("REC-B", "B", "B.001", "Capacete branco classe B", "UN", 7), default);
        return new Cenario(db, usuario, servico, a, b, capacete);
    }

    private static RecebimentoGsupriPayload Payload(string id, string obra, string produto, string descricao, string unidade, decimal qtd) =>
        new($"EV-{id}", id, 1, "PED-1", obra, "12345678000190", "NF-100", null, new DateTimeOffset(2026, 12, 5, 12, 0, 0, TimeSpan.Zero), false,
            [new ItemGsupriPayload("1", produto, descricao, unidade, qtd, qtd, false)]);

    private static void ComoTecnicoDaObra(Cenario c, params Guid[] obras) => c.Usuario.DefinirEscopo(false, obras);

    [Fact]
    public async Task Tecnico_VeSoAsObrasDele_ComSugestao()
    {
        var c = await Criar();
        ComoTecnicoDaObra(c, c.ObraA.Id);

        var lista = await c.Servico.ListarAsync(default);

        var obra = Assert.Single(lista.Obras);
        Assert.Equal("Obra A", obra.ObraNome);
        var item = Assert.Single(obra.Itens);
        Assert.Equal(("A.001", "UN", 10m), (item.ProdutoCodigo, item.Unidade, item.Quantidade));
        Assert.Equal("EPI", item.SugestaoCategoria);
        Assert.Equal(c.Capacete.Id, item.SugestaoCatalogoId); // exatamente um capacete no catálogo
        Assert.False(item.UnidadeComEmbalagem);
        Assert.Contains(lista.Catalogos["EPI"], o => o.Id == c.Capacete.Id);
    }

    [Fact]
    public async Task Administracao_SoVeOQueEstaParadoHaDoisDiasOuMais()
    {
        var c = await Criar();
        Assert.Empty((await c.Servico.ListarAsync(default)).Obras); // acesso global, recém-chegado

        foreach (var r in await c.Db.Set<GsupriRecebimento>().ToListAsync()) r.CreatedAtUtc = DateTime.UtcNow.AddDays(-3);
        await c.Db.SaveChangesAsync();

        var lista = await c.Servico.ListarAsync(default);
        Assert.Equal(2, lista.Obras.Count);
        Assert.All(lista.Obras.SelectMany(o => o.Itens), i => Assert.True(i.DiasAguardando >= 2));
    }

    [Fact]
    public async Task Confirmar_VinculaEDaEntradaNoEstoque_SoNaObraDoTecnico()
    {
        var c = await Criar();
        ComoTecnicoDaObra(c, c.ObraA.Id);

        var r = await c.Servico.ConfirmarAsync(new("A.001", "UN", "EPI", c.Capacete.Id, null, 1), default);

        Assert.Equal(1, r.RecebimentosReprocessados);
        Assert.Equal(0, r.RecebimentosComPendencia);
        c.Usuario.DefinirEscopo(true, []);
        var estoque = await c.Db.EstoquesEpi.SingleAsync();
        Assert.Equal((c.ObraA.Id, 10), (estoque.ObraId, estoque.Saldo));
        Assert.Equal("Processado", (await c.Db.Set<GsupriRecebimento>().SingleAsync(x => x.RecebimentoExternoId == "REC-A")).Status);
        Assert.Equal("Pendente", (await c.Db.Set<GsupriRecebimento>().SingleAsync(x => x.RecebimentoExternoId == "REC-B")).Status);
    }

    [Fact]
    public async Task Confirmar_MaterialDeOutraObra_NaoEhPermitido()
    {
        var c = await Criar();
        ComoTecnicoDaObra(c, c.ObraA.Id);

        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            c.Servico.ConfirmarAsync(new("B.001", "UN", "EPI", c.Capacete.Id, null, 1), default));

        c.Usuario.DefinirEscopo(true, []);
        Assert.Empty(await c.Db.Set<GsupriProduto>().ToListAsync()); // nenhum vínculo criado
        Assert.Empty(await c.Db.EstoquesEpi.ToListAsync());
    }

    [Fact]
    public async Task Confirmar_SegundaVez_NaoEstaMaisPendente()
    {
        var c = await Criar();
        ComoTecnicoDaObra(c, c.ObraA.Id);
        await c.Servico.ConfirmarAsync(new("A.001", "UN", "EPI", c.Capacete.Id, null, 1), default);

        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            c.Servico.ConfirmarAsync(new("A.001", "UN", "EPI", c.Capacete.Id, null, 1), default));
        c.Usuario.DefinirEscopo(true, []);
        Assert.Equal(10, (await c.Db.EstoquesEpi.SingleAsync()).Saldo); // não duplicou
    }

    [Fact]
    public async Task Confirmar_ComEmbalagem_ConverteComOFatorInformado()
    {
        var c = await Criar();
        await c.Servico.ReceberAsync(Payload("REC-CX", "A", "A.LUVA", "Luva de vaqueta", "CX", 10), default);
        ComoTecnicoDaObra(c, c.ObraA.Id);
        var item = (await c.Servico.ListarAsync(default)).Obras.Single().Itens.Single(i => i.ProdutoCodigo == "A.LUVA");
        Assert.True(item.UnidadeComEmbalagem);

        await c.Servico.ConfirmarAsync(new("A.LUVA", "CX", "EPI", c.Capacete.Id, null, 12), default);

        c.Usuario.DefinirEscopo(true, []);
        Assert.Contains(await c.Db.EstoquesEpi.ToListAsync(), e => e.Saldo == 120);
    }

    [Fact]
    public async Task Confirmar_ComIgnorar_PedeOBotaoNaoESst()
    {
        var c = await Criar();
        ComoTecnicoDaObra(c, c.ObraA.Id);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            c.Servico.ConfirmarAsync(new("A.001", "UN", "IGNORAR", null, null, 1), default));
    }

    [Fact]
    public async Task NaoEhSst_IgnoraOMaterialSemEstoque()
    {
        var c = await Criar();
        ComoTecnicoDaObra(c, c.ObraA.Id);

        var r = await c.Servico.NaoEhSstAsync(new("A.001", "UN"), default);

        Assert.Equal(0, r.RecebimentosComPendencia);
        c.Usuario.DefinirEscopo(true, []);
        Assert.Equal("IGNORAR", (await c.Db.Set<GsupriProduto>().SingleAsync()).Categoria);
        Assert.Empty(await c.Db.EstoquesEpi.ToListAsync());
        Assert.Equal("Processado", (await c.Db.Set<GsupriRecebimento>().SingleAsync(x => x.RecebimentoExternoId == "REC-A")).Status);
    }

    [Fact]
    public async Task ProdutoDeUniforme_SemTamanho_Falha()
    {
        var c = await Criar();
        var uniforme = new CatalogoUniforme { Nome = "Camisa operacional" };
        c.Db.Add(uniforme); await c.Db.SaveChangesAsync();
        ComoTecnicoDaObra(c, c.ObraA.Id);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            c.Servico.ConfirmarAsync(new("A.001", "UN", "UNIFORME", uniforme.Id, "", 1), default));
    }
}
