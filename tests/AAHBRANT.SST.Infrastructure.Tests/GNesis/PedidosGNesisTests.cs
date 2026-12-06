using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Infrastructure.Integracao.GNesis;
using AAHBRANT.SST.Infrastructure.Integracao.Gsupri;
using AAHBRANT.SST.Infrastructure.Persistencia;
using AAHBRANT.SST.Infrastructure.Seguranca;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace AAHBRANT.SST.Infrastructure.Tests.GNesis;

public class PedidosGNesisTests
{
    private sealed class ClienteFake : IGNesisClient
    {
        public List<PedidoGNesis> Pedidos { get; } = [];
        public Task<IReadOnlyList<RecebimentoGNesis>> ListarRecebimentosAsync(DateTimeOffset desde, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<RecebimentoGNesis>>([]);
        public Task<IReadOnlyList<CentroCustoGNesis>> ListarObrasAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<CentroCustoGNesis>>([]);
        public Task<IReadOnlyList<PedidoGNesis>> ListarPedidosEmAbertoAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<PedidoGNesis>>(Pedidos.ToList());
    }

    private static readonly DateTime Agora = new(2026, 12, 6, 12, 0, 0, DateTimeKind.Utc);

    private static PedidoGNesis Pedido(string codigo = "PED-1", string status = "EM_ENTREGA", string descricao = "Capacete classe B",
        string insumo = "INS-001", decimal pedida = 30, decimal recebida = 0, DateTimeOffset? prazo = null, int adiamentos = 0) =>
        new(codigo, new CentroCustoResumoGNesis("cc01"), status,
            new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero),
            Enumerable.Range(1, adiamentos).Select(d => new DateTimeOffset(2026, 12, 1 + d, 0, 0, 0, TimeSpan.Zero)).ToList(),
            prazo ?? new DateTimeOffset(2026, 12, 10, 0, 0, 0, TimeSpan.Zero), false,
            new FornecedorPedidoGNesis("Segurança Total LTDA", "Segurança Total"),
            [new ItemPedidoGNesis(101, insumo, descricao, "UN", pedida, recebida, pedida - recebida)]);

    private static async Task<(SstDbContext Db, ClienteFake Cliente, GNesisPedidosSyncService Sync, PedidosGNesisService Servico, Obra Obra, CatalogoEpi Epi)> Criar()
    {
        var usuario = new CurrentUserService();
        var db = new SstDbContext(new DbContextOptionsBuilder<SstDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options, usuario);
        var gsupri = new IntegracaoGsupriService(db, usuario, new ConfigurationBuilder().Build());
        var obra = new Obra { Nome = "Obra de teste", Codigo = "CC01" };
        var epi = new CatalogoEpi { Nome = "Capacete branco" };
        db.AddRange(obra, epi); await db.SaveChangesAsync();
        await gsupri.VincularObraAsync(new("CC01", obra.Id), default);
        var cliente = new ClienteFake();
        var sync = new GNesisPedidosSyncService(cliente, db, Options.Create(new GNesisOptions()), NullLogger<GNesisPedidosSyncService>.Instance);
        return (db, cliente, sync, new PedidosGNesisService(db, usuario), obra, epi);
    }

    [Fact]
    public async Task ItemDeEpiSemVinculo_EntraComoAConfirmar_ComFornecedorEPrazo()
    {
        var (_, cliente, sync, servico, obra, _) = await Criar();
        cliente.Pedidos.Add(Pedido(adiamentos: 2));
        await sync.SincronizarAsync(Agora, default);

        var dto = await servico.ListarPorObraAsync(obra.Id, default);
        var i = Assert.Single(dto.Itens);
        Assert.Equal("A_CONFIRMAR", i.Categoria);
        Assert.Equal(30, i.QuantidadePendente);
        Assert.Equal(2, i.Adiamentos);
        Assert.Equal("Segurança Total", i.Fornecedor);
        Assert.Equal("PED-1", i.PedidoCodigo);
    }

    [Fact]
    public async Task ItemVinculado_UsaNomeDoCatalogoEConverteUnidade()
    {
        var (db, cliente, sync, servico, obra, epi) = await Criar();
        db.Add(new GsupriProduto { CodigoExterno = "INS-001", Unidade = "UN", Categoria = "EPI", CatalogoId = epi.Id, FatorConversao = 2 });
        await db.SaveChangesAsync();
        cliente.Pedidos.Add(Pedido(pedida: 30, recebida: 10, status: "ENTREGUE_PARCIALMENTE"));
        await sync.SincronizarAsync(Agora, default);

        var i = Assert.Single((await servico.ListarPorObraAsync(obra.Id, default)).Itens);
        Assert.Equal("EPI", i.Categoria);
        Assert.Equal(epi.Id, i.CatalogoId);
        Assert.Equal("Capacete branco", i.Nome);
        Assert.Equal(40, i.QuantidadePendente);
        Assert.True(i.EntregaParcial);
    }

    [Fact]
    public async Task MaterialDeObraForaDoSst_NaoEntra()
    {
        var (_, cliente, sync, servico, obra, _) = await Criar();
        cliente.Pedidos.Add(Pedido(descricao: "Cimento CP II 50 kg", insumo: "INS-900"));
        await sync.SincronizarAsync(Agora, default);
        Assert.Empty((await servico.ListarPorObraAsync(obra.Id, default)).Itens);
    }

    [Fact]
    public async Task ProdutoIgnorado_NaoEntra()
    {
        var (db, cliente, sync, servico, obra, _) = await Criar();
        db.Add(new GsupriProduto { CodigoExterno = "INS-001", Unidade = "UN", Categoria = "IGNORAR" });
        await db.SaveChangesAsync();
        cliente.Pedidos.Add(Pedido());
        await sync.SincronizarAsync(Agora, default);
        Assert.Empty((await servico.ListarPorObraAsync(obra.Id, default)).Itens);
    }

    [Fact]
    public async Task PedidoQueSaiDaLista_FechaEDepoisDaRetencaoEhRemovido()
    {
        var (db, cliente, sync, servico, obra, _) = await Criar();
        cliente.Pedidos.Add(Pedido());
        await sync.SincronizarAsync(Agora, default);
        cliente.Pedidos.Clear();

        var r = await sync.SincronizarAsync(Agora.AddMinutes(15), default);
        Assert.Equal(1, r.Fechados);
        Assert.Empty((await servico.ListarPorObraAsync(obra.Id, default)).Itens);
        Assert.False((await db.Set<PedidoGNesisItem>().SingleAsync()).EmAberto);

        var r2 = await sync.SincronizarAsync(Agora.AddDays(GNesisPedidosSyncService.DiasRetencaoFechados + 1), default);
        Assert.Equal(1, r2.Removidos);
        Assert.Empty(await db.Set<PedidoGNesisItem>().ToListAsync());
    }

    [Fact]
    public async Task SegundaLeitura_AtualizaSemDuplicar()
    {
        var (db, cliente, sync, servico, obra, _) = await Criar();
        cliente.Pedidos.Add(Pedido(pedida: 30));
        await sync.SincronizarAsync(Agora, default);
        cliente.Pedidos.Clear(); cliente.Pedidos.Add(Pedido(pedida: 30, recebida: 20, status: "ENTREGUE_PARCIALMENTE"));
        await sync.SincronizarAsync(Agora.AddMinutes(15), default);

        Assert.Single(await db.Set<PedidoGNesisItem>().ToListAsync());
        Assert.Equal(10, Assert.Single((await servico.ListarPorObraAsync(obra.Id, default)).Itens).QuantidadePendente);
    }

    [Fact]
    public async Task PrazoVencido_MarcaAtrasadoNaLeitura()
    {
        var (_, cliente, sync, servico, obra, _) = await Criar();
        cliente.Pedidos.Add(Pedido(prazo: DateTimeOffset.UtcNow.AddDays(-3)));
        await sync.SincronizarAsync(Agora, default);
        Assert.True(Assert.Single((await servico.ListarPorObraAsync(obra.Id, default)).Itens).Atrasado);
    }

    [Fact]
    public async Task ObraSemVinculo_NaoApareceEmNenhumaObra()
    {
        var (db, cliente, sync, servico, obra, _) = await Criar();
        cliente.Pedidos.Add(Pedido() with { CentroCusto = new CentroCustoResumoGNesis("CC99") });
        await sync.SincronizarAsync(Agora, default);
        Assert.Null((await db.Set<PedidoGNesisItem>().SingleAsync()).ObraId);
        Assert.Empty((await servico.ListarPorObraAsync(obra.Id, default)).Itens);
    }

    [Fact]
    public void PrazoMediano_precisa_de_3_pedidos_e_arredonda_para_cima()
    {
        Assert.Null(GNesisPedidosSyncService.PrazoMediano([10, 12]));
        Assert.Equal(12, GNesisPedidosSyncService.PrazoMediano([10, 11.2, 30]));
        Assert.Equal(11, GNesisPedidosSyncService.PrazoMediano([9, 10, 12, 40]));
        Assert.Equal(GNesisPedidosSyncService.PrazoMaximoDias, GNesisPedidosSyncService.PrazoMediano([300, 300, 300]));
    }

    [Fact]
    public void AmostrasPorObra_uma_por_pedido_e_so_no_periodo()
    {
        var obra = Guid.NewGuid();
        PedidoGNesisItem L(string ped, int emitidoHaDias, int recebidoHaDias) => new()
        {
            PedidoCodigo = ped, ObraId = obra,
            EmitidoEm = new DateTimeOffset(Agora.AddDays(-emitidoHaDias)),
            PrimeiroRecebimentoEm = new DateTimeOffset(Agora.AddDays(-recebidoHaDias)),
        };
        var linhas = new[] { L("P1", 20, 10), L("P1", 20, 10), L("P2", 30, 15), L("P3", 400, 390), new PedidoGNesisItem { PedidoCodigo = "P4", ObraId = obra } };
        var amostras = GNesisPedidosSyncService.AmostrasPorObra(linhas, Agora);
        Assert.Equal(new[] { 10d, 15d }, amostras[obra].OrderBy(x => x).Select(x => Math.Round(x)));
    }
}
