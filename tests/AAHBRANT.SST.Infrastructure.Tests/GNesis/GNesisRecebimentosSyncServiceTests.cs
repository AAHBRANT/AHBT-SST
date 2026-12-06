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

public class GNesisRecebimentosSyncServiceTests
{
    private sealed class ClienteFake : IGNesisClient
    {
        public List<RecebimentoGNesis> Itens { get; } = [];
        public Task<IReadOnlyList<RecebimentoGNesis>> ListarRecebimentosAsync(DateTimeOffset desde, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<RecebimentoGNesis>>(Itens.ToList());
        public Task<IReadOnlyList<CentroCustoGNesis>> ListarObrasAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<CentroCustoGNesis>>([]);
        public Task<IReadOnlyList<PedidoGNesis>> ListarPedidosEmAbertoAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<PedidoGNesis>>([]);
    }

    private static readonly DateTimeOffset Agora = new(2026, 12, 6, 12, 0, 0, TimeSpan.Zero);

    private static async Task<(SstDbContext Db, IntegracaoGsupriService Gsupri, ClienteFake Cliente, GNesisOptions Opcoes, GNesisRecebimentosSyncService Sync)>
        Criar(bool vincularObra = true, bool simular = false, DateTimeOffset? corte = null)
    {
        var db = new SstDbContext(new DbContextOptionsBuilder<SstDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options, new CurrentUserService());
        var gsupri = new IntegracaoGsupriService(db, new CurrentUserService(), new ConfigurationBuilder().Build());
        var obra = new Obra { Nome = "Obra de teste", Codigo = "CC01" };
        var epi = new CatalogoEpi { Nome = "Capacete" };
        db.AddRange(obra, epi); await db.SaveChangesAsync();
        if (vincularObra) await gsupri.VincularObraAsync(new("CC01", obra.Id), default);
        await gsupri.VincularProdutoAsync(new("INS-001", "SC", "EPI", epi.Id, null, 1), default);
        var cliente = new ClienteFake();
        var opcoes = new GNesisOptions { Simular = simular, AplicarRecebimentosAPartirDe = corte ?? new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero) };
        var sync = new GNesisRecebimentosSyncService(cliente, gsupri, db, Options.Create(opcoes), NullLogger<GNesisRecebimentosSyncService>.Instance);
        return (db, gsupri, cliente, opcoes, sync);
    }

    [Fact]
    public async Task PrimeiraRodada_AplicaEstoque()
    {
        var (db, _, cliente, _, sync) = await Criar();
        cliente.Itens.Add(GNesisFabrica.Recebimento());
        var r = await sync.SincronizarAsync(Agora, default);
        Assert.Equal(1, r.Enviados);
        Assert.Equal(120, (await db.EstoquesEpi.SingleAsync()).Saldo);
        Assert.Equal("Processado", (await db.Set<GsupriRecebimento>().SingleAsync()).Status);
    }

    [Fact]
    public async Task SegundaRodadaSemMudanca_NaoDuplica()
    {
        var (db, _, cliente, _, sync) = await Criar();
        cliente.Itens.Add(GNesisFabrica.Recebimento());
        await sync.SincronizarAsync(Agora, default);
        var r = await sync.SincronizarAsync(Agora.AddMinutes(15), default);
        Assert.Equal(1, r.SemMudanca);
        Assert.Equal(0, r.Enviados);
        Assert.Equal(120, (await db.EstoquesEpi.SingleAsync()).Saldo);
        Assert.Single(await db.MovimentacoesEstoqueEpi.ToListAsync());
        Assert.Single(await db.Set<GsupriEvento>().ToListAsync());
    }

    [Fact]
    public async Task QuantidadeAlterada_GeraNovaVersaoAplicandoSoADiferenca()
    {
        var (db, _, cliente, _, sync) = await Criar();
        cliente.Itens.Add(GNesisFabrica.Recebimento(qtd: 120));
        await sync.SincronizarAsync(Agora, default);
        cliente.Itens.Clear(); cliente.Itens.Add(GNesisFabrica.Recebimento(qtd: 150));
        await sync.SincronizarAsync(Agora.AddMinutes(15), default);
        Assert.Equal(150, (await db.EstoquesEpi.SingleAsync()).Saldo);
        Assert.Equal(new[] { 30, 120 }, await db.MovimentacoesEstoqueEpi.OrderBy(m => m.Quantidade).Select(m => m.Quantidade).ToArrayAsync());
        Assert.Equal(2, (await db.Set<GsupriRecebimento>().SingleAsync()).Versao);
    }

    [Fact]
    public async Task ModoSimular_NaoAlteraEstoque()
    {
        var (db, _, cliente, _, sync) = await Criar(simular: true);
        cliente.Itens.Add(GNesisFabrica.Recebimento());
        var r = await sync.SincronizarAsync(Agora, default);
        Assert.True(r.Simulado);
        Assert.Equal(1, r.Enviados);
        Assert.Empty(await db.EstoquesEpi.ToListAsync());
        Assert.Empty(await db.Set<GsupriRecebimento>().ToListAsync());
    }

    [Fact]
    public async Task AnteriorAoCorte_EhIgnorado()
    {
        var (db, _, cliente, _, sync) = await Criar(corte: new DateTimeOffset(2026, 12, 10, 0, 0, 0, TimeSpan.Zero));
        cliente.Itens.Add(GNesisFabrica.Recebimento());
        var r = await sync.SincronizarAsync(Agora, default);
        Assert.Equal(0, r.Lidos);
        Assert.Empty(await db.Set<GsupriRecebimento>().ToListAsync());
    }

    [Fact]
    public async Task SemCorteConfigurado_LancaExcecao()
    {
        var (_, _, _, opcoes, sync) = await Criar();
        opcoes.AplicarRecebimentosAPartirDe = null;
        await Assert.ThrowsAsync<InvalidOperationException>(() => sync.SincronizarAsync(Agora, default));
    }

    [Fact]
    public async Task ObraSemVinculo_FicaPendente_EAplicaDepoisDeVincular()
    {
        var (db, gsupri, cliente, _, sync) = await Criar(vincularObra: false);
        cliente.Itens.Add(GNesisFabrica.Recebimento());
        await sync.SincronizarAsync(Agora, default);
        Assert.Equal("Pendente", (await db.Set<GsupriRecebimento>().SingleAsync()).Status);
        Assert.Empty(await db.EstoquesEpi.ToListAsync());

        var obra = await db.Obras.SingleAsync();
        await gsupri.VincularObraAsync(new("CC01", obra.Id), default);
        var r = await sync.SincronizarAsync(Agora.AddMinutes(15), default);
        Assert.Equal(1, r.Reprocessados);
        Assert.Equal(120, (await db.EstoquesEpi.SingleAsync()).Saldo);
    }

    [Fact]
    public async Task NaoConformidadeResolvidaDepois_NaoAlteraOSaldoJaLancado()
    {
        var (db, _, cliente, _, sync) = await Criar();
        cliente.Itens.Add(GNesisFabrica.Recebimento(ncs: [new(9, "ABERTA", 101)]));
        await sync.SincronizarAsync(Agora, default);
        Assert.Equal(120, (await db.EstoquesEpi.SingleAsync()).Saldo);

        cliente.Itens.Clear(); cliente.Itens.Add(GNesisFabrica.Recebimento(ncs: [new(9, "RESOLVIDA", 101)]));
        await sync.SincronizarAsync(Agora.AddMinutes(15), default);
        var rec = await db.Set<GsupriRecebimento>().SingleAsync();
        Assert.Equal("Processado", rec.Status);
        Assert.Equal(120, (await db.EstoquesEpi.SingleAsync()).Saldo);
        Assert.Single(await db.MovimentacoesEstoqueEpi.ToListAsync());
    }

    [Fact]
    public async Task PedidoCancelado_AplicaNormalmente()
    {
        var (db, _, cliente, _, sync) = await Criar();
        cliente.Itens.Add(GNesisFabrica.Recebimento(pedidoStatus: "CANCELADO"));
        await sync.SincronizarAsync(Agora, default);
        Assert.Equal(120, (await db.EstoquesEpi.SingleAsync()).Saldo);
        Assert.Equal("Processado", (await db.Set<GsupriRecebimento>().SingleAsync()).Status);
    }

    [Fact]
    public async Task NaoConformidadeAberta_AindaEntraNoEstoque()
    {
        var (db, _, cliente, _, sync) = await Criar();
        cliente.Itens.Add(GNesisFabrica.Recebimento(ncs: [new(9, "ABERTA", 101)]));
        await sync.SincronizarAsync(Agora, default);
        Assert.Equal(120, (await db.EstoquesEpi.SingleAsync()).Saldo);
        Assert.Equal("Processado", (await db.Set<GsupriRecebimento>().SingleAsync()).Status);
    }
}
