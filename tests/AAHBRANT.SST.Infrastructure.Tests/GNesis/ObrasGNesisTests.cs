using AAHBRANT.SST.Application.IntegracaoGsupri;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Domain.Enums;
using AAHBRANT.SST.Infrastructure.Integracao.GNesis;
using AAHBRANT.SST.Infrastructure.Integracao.Gsupri;
using AAHBRANT.SST.Infrastructure.Persistencia;
using AAHBRANT.SST.Infrastructure.Seguranca;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace AAHBRANT.SST.Infrastructure.Tests.GNesis;

public class ObrasGNesisTests
{
    private sealed class ClienteObrasFake : IGNesisClient
    {
        public List<CentroCustoGNesis> Obras { get; } = [];
        public Task<IReadOnlyList<RecebimentoGNesis>> ListarRecebimentosAsync(DateTimeOffset desde, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<RecebimentoGNesis>>([]);
        public Task<IReadOnlyList<CentroCustoGNesis>> ListarObrasAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<CentroCustoGNesis>>(Obras.ToList());
        public Task<IReadOnlyList<PedidoGNesis>> ListarPedidosEmAbertoAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<PedidoGNesis>>([]);
    }

    private static CentroCustoGNesis Cc(string codigo, string nome = "Obra Exemplo", string status = "ATIVO", EnderecoGNesis? end = null) =>
        new(codigo, nome, nome, status, end);

    private static (SstDbContext Db, ClienteObrasFake Cliente, GNesisObrasSyncService Sync, ObrasGNesisService Servico, IntegracaoGsupriService Gsupri) Criar()
    {
        var usuario = new CurrentUserService();
        var db = new SstDbContext(new DbContextOptionsBuilder<SstDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options, usuario);
        var gsupri = new IntegracaoGsupriService(db, usuario, new ConfigurationBuilder().Build());
        var cliente = new ClienteObrasFake();
        return (db, cliente, new GNesisObrasSyncService(cliente, db, NullLogger<GNesisObrasSyncService>.Instance),
            new ObrasGNesisService(db, usuario, gsupri), gsupri);
    }

    private static Task<ObraGNesis> Registro(SstDbContext db, string codigo) =>
        db.Set<ObraGNesis>().SingleAsync(o => o.CodigoExterno == codigo);

    [Fact]
    public async Task Sync_ObraNova_CriaPendenteComEndereco()
    {
        var (db, cliente, sync, _, _) = Criar();
        cliente.Obras.Add(Cc(" 056 ", "Ponte Cerro Branco", end: new("58000-000", "Rua A", "10", null, "Centro", "João Pessoa", "pb", "Brasil")));
        var r = await sync.SincronizarAsync(default);

        Assert.Equal(1, r.Novas); Assert.Equal(1, r.Pendentes);
        var o = await Registro(db, "056");
        Assert.Equal(DecisaoObraGNesis.Pendente, o.Decisao);
        Assert.False(o.DecisaoAutomatica);
        Assert.Equal("Rua A, 10 - Centro", o.Endereco);
        Assert.Equal("PB", o.Uf);
        Assert.Equal("João Pessoa", o.Cidade);
    }

    [Theory]
    [InlineData("OBRA QUALQUER", "ARQUIVADO")]
    [InlineData("Centro de custo para TESTES", "ATIVO")]
    [InlineData("Obra Têste", "ATIVO")]
    public async Task Sync_ArquivadaOuTeste_ViraNaoEhObraAutomatico(string nome, string status)
    {
        var (db, cliente, sync, _, _) = Criar();
        cliente.Obras.Add(Cc("099", nome, status));
        var r = await sync.SincronizarAsync(default);

        Assert.Equal(1, r.NaoEhObraAutomatica);
        var o = await Registro(db, "099");
        Assert.Equal(DecisaoObraGNesis.NaoEhObra, o.Decisao);
        Assert.True(o.DecisaoAutomatica);
        Assert.Null(o.ObraId);
    }

    [Fact]
    public async Task Sync_CodigoJaVinculado_ViraAtivadaSemAlerta()
    {
        var (db, cliente, sync, _, gsupri) = Criar();
        var obra = new Obra { Codigo = "1.03.0060", Nome = "NEXT BRT" };
        db.Add(obra); await db.SaveChangesAsync();
        await gsupri.VincularObraAsync(new("060", obra.Id), default);
        cliente.Obras.Add(Cc("060", "NEXT BRT"));
        var r = await sync.SincronizarAsync(default);

        Assert.Equal(1, r.JaVinculadas); Assert.Equal(0, r.Pendentes);
        var o = await Registro(db, "060");
        Assert.Equal(DecisaoObraGNesis.Ativada, o.Decisao);
        Assert.Equal(obra.Id, o.ObraId);
    }

    [Fact]
    public async Task Sync_Idempotente_NaoDuplicaNemMudaDecisao()
    {
        var (db, cliente, sync, _, _) = Criar();
        cliente.Obras.AddRange([Cc("034", "Adutora"), Cc("099", "Obra Teste", "ARQUIVADO")]);
        await sync.SincronizarAsync(default);
        var segunda = await sync.SincronizarAsync(default);

        Assert.Equal(0, segunda.Novas); Assert.Equal(0, segunda.Atualizadas);
        Assert.Equal(2, await db.Set<ObraGNesis>().CountAsync());
    }

    [Fact]
    public async Task Sync_PendenteAcompanhaOGNesis_MasDecisaoHumanaNaoEhSobrescrita()
    {
        var (db, cliente, sync, servico, _) = Criar();
        cliente.Obras.AddRange([Cc("034", "Adutora"), Cc("048", "Emissario")]);
        await sync.SincronizarAsync(default);
        var humana = await Registro(db, "048");
        await servico.MarcarNaoEhObraAsync(humana.Id, default);

        cliente.Obras.Clear();
        cliente.Obras.AddRange([Cc("034", "Adutora Nova", "ARQUIVADO"), Cc("048", "Emissario Alterado")]);
        var r = await sync.SincronizarAsync(default);

        Assert.Equal(1, r.Atualizadas);
        var pendente = await Registro(db, "034");
        Assert.Equal("Adutora Nova", pendente.Nome);
        Assert.Equal(DecisaoObraGNesis.Pendente, pendente.Decisao); // arquivar depois não decide sozinho
        var decidida = await Registro(db, "048");
        Assert.Equal("Emissario", decidida.Nome);
        Assert.Equal(DecisaoObraGNesis.NaoEhObra, decidida.Decisao);
        Assert.False(decidida.DecisaoAutomatica);
    }

    [Fact]
    public async Task Sync_ObraAtivadaArquivadaNoGNesis_AvisaSemMudarDecisaoNemObra()
    {
        var (db, cliente, sync, servico, _) = Criar();
        cliente.Obras.Add(Cc("056", "Ponte Cerro Branco"));
        await sync.SincronizarAsync(default);
        var id = (await Registro(db, "056")).Id;
        await servico.AtivarAsync(id, default);
        Assert.False((await servico.ListarAsync(null, default)).Single().ArquivadaNoGNesis);

        cliente.Obras.Clear();
        cliente.Obras.Add(Cc("056", "Nome Mudou Depois", "ARQUIVADO"));
        var r = await sync.SincronizarAsync(default);

        Assert.Equal(1, r.Atualizadas);
        var o = await Registro(db, "056");
        Assert.Equal(DecisaoObraGNesis.Ativada, o.Decisao);
        Assert.Equal("Ponte Cerro Branco", o.Nome);
        var dto = (await servico.ListarAsync(null, default)).Single();
        Assert.True(dto.ArquivadaNoGNesis);
        Assert.Equal(StatusObra.EmAndamento, (await db.Obras.SingleAsync(x => x.Codigo == "056")).Status); // nada desligado sozinho
        Assert.Equal(0, (await sync.SincronizarAsync(default)).Atualizadas); // idempotente
    }

    [Fact]
    public async Task Ativar_CriaObraComDadosDoGNesisEVinculo()
    {
        var (db, cliente, sync, servico, _) = Criar();
        cliente.Obras.Add(Cc("056", "Ponte Cerro Branco", end: new("58000000", "Rua A", "10", null, "Centro", "João Pessoa", "PB", "Brasil")));
        await sync.SincronizarAsync(default);
        var id = (await Registro(db, "056")).Id;

        var dto = await servico.AtivarAsync(id, default);

        Assert.Equal("Ativada", dto.Decisao);
        var obra = await db.Obras.SingleAsync(o => o.Codigo == "056");
        Assert.Equal("Ponte Cerro Branco", obra.Nome);
        Assert.Equal("Rua A, 10 - Centro", obra.Endereco);
        Assert.Equal("João Pessoa", obra.Cidade);
        Assert.Equal("PB", obra.Uf);
        Assert.Equal("58000000", obra.Cep);
        Assert.Equal(obra.Id, (await db.Set<GsupriObra>().SingleAsync(v => v.CodigoExterno == "056")).ObraId);
        Assert.Equal(obra.Id, (await Registro(db, "056")).ObraId);
        // Depois de ativada, uma nova rodada não altera nada.
        Assert.Equal(0, (await sync.SincronizarAsync(default)).Novas);
    }

    [Fact]
    public async Task Ativar_ComCodigoDeObraExistente_FalhaSemCriarNada()
    {
        var (db, cliente, sync, servico, _) = Criar();
        db.Add(new Obra { Codigo = "056", Nome = "Outra obra" }); await db.SaveChangesAsync();
        cliente.Obras.Add(Cc("056", "Ponte Cerro Branco"));
        await sync.SincronizarAsync(default);
        var id = (await Registro(db, "056")).Id;

        var ex = await Assert.ThrowsAsync<ConflitoGsupriException>(() => servico.AtivarAsync(id, default));

        Assert.Contains("056", ex.Message);
        Assert.Equal(1, await db.Obras.CountAsync());
        Assert.Empty(await db.Set<GsupriObra>().ToListAsync());
        Assert.Equal(DecisaoObraGNesis.Pendente, (await Registro(db, "056")).Decisao);
    }

    [Fact]
    public async Task Desfazer_SoDeNaoEhObra()
    {
        var (db, cliente, sync, servico, _) = Criar();
        cliente.Obras.AddRange([Cc("034", "Adutora"), Cc("099", "Obra Teste"), Cc("056", "Ponte")]);
        await sync.SincronizarAsync(default);
        var teste = await Registro(db, "099");
        var pendente = await Registro(db, "034");
        var ativada = await servico.AtivarAsync((await Registro(db, "056")).Id, default);

        await Assert.ThrowsAsync<ConflitoGsupriException>(() => servico.DesfazerAsync(ativada.Id, default));
        await Assert.ThrowsAsync<ConflitoGsupriException>(() => servico.DesfazerAsync(pendente.Id, default));

        var dto = await servico.DesfazerAsync(teste.Id, default);
        Assert.Equal("Pendente", dto.Decisao);
        Assert.False((await Registro(db, "099")).DecisaoAutomatica);
        // E depois de desfeito, o sync não o devolve para NaoEhObra por conta própria.
        await sync.SincronizarAsync(default);
        Assert.Equal(DecisaoObraGNesis.Pendente, (await Registro(db, "099")).Decisao);
    }

    [Fact]
    public async Task NaoEhObra_NaoCriaObraENaoPermiteDepoisDeAtivada()
    {
        var (db, cliente, sync, servico, _) = Criar();
        cliente.Obras.AddRange([Cc("001", "Matriz SP"), Cc("056", "Ponte")]);
        await sync.SincronizarAsync(default);
        var matriz = await servico.MarcarNaoEhObraAsync((await Registro(db, "001")).Id, default);
        var ativada = await servico.AtivarAsync((await Registro(db, "056")).Id, default);

        Assert.Equal("NaoEhObra", matriz.Decisao);
        Assert.True(matriz.PareceAdministrativa);
        Assert.Equal(new[] { "056" }, await db.Obras.Select(o => o.Codigo).ToArrayAsync());
        await Assert.ThrowsAsync<ConflitoGsupriException>(() => servico.MarcarNaoEhObraAsync(ativada.Id, default));
        await Assert.ThrowsAsync<ConflitoGsupriException>(() => servico.AtivarAsync(matriz.Id, default));
    }

    [Fact]
    public async Task Listar_FiltraPorDecisao()
    {
        var (_, cliente, sync, servico, _) = Criar();
        cliente.Obras.AddRange([Cc("034", "Adutora"), Cc("099", "Obra Teste")]);
        await sync.SincronizarAsync(default);

        Assert.Equal(2, (await servico.ListarAsync(null, default)).Count);
        Assert.Equal("034", Assert.Single(await servico.ListarAsync("Pendente", default)).Codigo);
        Assert.Equal("099", Assert.Single(await servico.ListarAsync("NaoEhObra", default)).Codigo);
        await Assert.ThrowsAsync<InvalidOperationException>(() => servico.ListarAsync("xyz", default));
    }
}
