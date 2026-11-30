using AAHBRANT.SST.Application.Cameras.Queries;
using AAHBRANT.SST.Application.Tests.TestSupport;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Infrastructure.Persistencia;
using AAHBRANT.SST.Infrastructure.Seguranca;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace AAHBRANT.SST.Application.Tests.Cameras;

// LGPD (Fase 0 das câmeras): a foto da ocorrência de EPI é foto de pessoa e passa a ficar cifrada no banco, como as demais
// fotos. SQLite em memória de verdade (e não o InMemory do EF) para conferir a coluna CRUA, sem o conversor no meio, e para a
// rotina que cifra as linhas antigas (que acha as linhas pelo SQL).
public class CamerasCriptografiaFotosTests : IDisposable
{
    private static readonly byte[] Jpeg = { 0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3, 4, 5, 6, 7, 8, 9 };

    private readonly SqliteConnection _conexao;

    public CamerasCriptografiaFotosTests()
    {
        ChavesCpfDeTeste.Configurar();
        _conexao = new SqliteConnection("DataSource=:memory:;Foreign Keys=False");
        _conexao.Open();
        _conexao.CreateCollation("Latin1_General_100_BIN2", (a, b) => string.Compare(a, b, StringComparison.Ordinal));
        using var db = Db();
        db.Database.EnsureCreated();
    }

    public void Dispose() => _conexao.Dispose();

    private SstDbContext Db(IInterceptor? interceptor = null)
    {
        var builder = new DbContextOptionsBuilder<SstDbContext>().UseSqlite(_conexao);
        if (interceptor is not null) builder.AddInterceptors(interceptor);
        return new SstDbContext(builder.Options, new CurrentUserService());
    }

    private static OcorrenciaEpiCamera NovaOcorrencia() => new()
    {
        CameraId = Guid.NewGuid(), ObraId = Guid.NewGuid(), Foto = Jpeg,
        CapturadaEmUtc = DateTime.UtcNow, RecebidaEmUtc = DateTime.UtcNow, PessoasNaCena = 1, SemCapacete = 1,
    };

    private async Task<byte[]> ColunaCrua(string tabela, string coluna, Guid id)
    {
        using var db = Db();
#pragma warning disable EF1002 // nomes fixos do próprio teste
        return await db.Database.SqlQueryRaw<byte[]>($"SELECT \"{coluna}\" AS Value FROM \"{tabela}\" WHERE Id = {{0}}", id).SingleAsync();
#pragma warning restore EF1002
    }

    // Linha gravada antes da Fase 0: foto em texto puro, gravada por SQL para não passar pelo conversor.
    private async Task<Guid> GravarOcorrenciaAntigaEmTextoPuro()
    {
        var ocorrencia = NovaOcorrencia();
        using var db = Db();
        db.OcorrenciasEpiCamera.Add(ocorrencia);
        await db.SaveChangesAsync();
        await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE OcorrenciasEpiCamera SET Foto = {Jpeg} WHERE Id = {ocorrencia.Id}");
        return ocorrencia.Id;
    }

    // ---------- Gravação e leitura ----------

    [Fact]
    public async Task Ocorrencia_FotoGravadaCifrada_EGetDaFotoDevolveOJpegOriginal()
    {
        var ocorrencia = NovaOcorrencia();
        using (var db = Db())
        {
            db.OcorrenciasEpiCamera.Add(ocorrencia);
            await db.SaveChangesAsync();
        }

        var cru = await ColunaCrua("OcorrenciasEpiCamera", "Foto", ocorrencia.Id);
        Assert.Equal("SSTFOTO1"u8.ToArray(), cru.Take(8).ToArray());
        Assert.NotEqual(Jpeg, cru);

        using (var db = Db())
        {
            var foto = await new ObterFotoOcorrenciaEpiQueryHandler(db).Handle(new ObterFotoOcorrenciaEpiQuery(ocorrencia.Id), default);
            Assert.Equal(Jpeg, foto);
            Assert.Equal(Jpeg, (await db.OcorrenciasEpiCamera.IgnoreQueryFilters().SingleAsync(o => o.Id == ocorrencia.Id)).Foto);
        }
    }

    [Fact]
    public async Task Ocorrencia_AntigaEmTextoPuro_AbreNormalmente()
    {
        var id = await GravarOcorrenciaAntigaEmTextoPuro();
        Assert.Equal(Jpeg, await ColunaCrua("OcorrenciasEpiCamera", "Foto", id));

        using var db = Db();
        Assert.Equal(Jpeg, await new ObterFotoOcorrenciaEpiQueryHandler(db).Handle(new ObterFotoOcorrenciaEpiQuery(id), default));
    }

    // ---------- Rotina que cifra as linhas antigas ----------

    // Mesmo critério da busca em SQL Server da rotina (sem o prefixo SSTFOTO1), na sintaxe do SQLite.
    // Atenção: os testes desta seção usam esta VERSÃO SQLite do critério (injetada no lugar da busca real). Eles provam o
    // laço da rotina (lote, cifragem, conflito, idempotência), mas NÃO cobrem o SQL de produção (T-SQL do SQL Server).
    private static async Task<List<Guid>> BuscarIdsSqlite(SstDbContext db, string tabela, string coluna, int lote, CancellationToken ct)
    {
#pragma warning disable EF1002 // nomes vêm das constantes da rotina
        return await db.Database.SqlQueryRaw<Guid>(
            $"SELECT Id AS Value FROM \"{tabela}\" WHERE \"{coluna}\" IS NOT NULL AND length(\"{coluna}\") > 0 " +
            $"AND (length(\"{coluna}\") < 8 OR substr(\"{coluna}\", 1, 8) <> X'535354464F544F31') LIMIT {lote}").ToListAsync(ct);
#pragma warning restore EF1002
    }

    private CriptografiaFotosBackgroundService Rotina(IInterceptor? interceptor = null)
    {
        var servicos = new ServiceCollection();
        servicos.AddScoped(_ => Db(interceptor));
        return new CriptografiaFotosBackgroundService(servicos.BuildServiceProvider(),
            NullLogger<CriptografiaFotosBackgroundService>.Instance, TimeSpan.Zero, TimeSpan.Zero);
    }

    // Conflito de versão simulado nas N primeiras gravações de ocorrência (o SQLite não gera rowversion).
    private sealed class ConflitoNaOcorrenciaInterceptor : SaveChangesInterceptor
    {
        private int _restantes;
        public int Disparos { get; private set; }
        public ConflitoNaOcorrenciaInterceptor(int vezes) => _restantes = vezes;

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (_restantes > 0 && eventData.Context!.ChangeTracker.Entries<OcorrenciaEpiCamera>().Any(e => e.State == EntityState.Modified))
            {
                _restantes--;
                Disparos++;
                throw new DbUpdateConcurrencyException("Conflito simulado: a ocorrência foi vista de novo.");
            }
            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }

    [Fact]
    public async Task Rotina_OcorrenciaAntigaEmTextoPuro_FicaCifrada_EContinuaAbrindo()
    {
        var id = await GravarOcorrenciaAntigaEmTextoPuro();

        var total = await Rotina().CifrarTudoAsync(BuscarIdsSqlite, default);

        Assert.Equal(1, total);
        Assert.True(FotoBiometricaCriptografiaConversor.EstaCifrado(await ColunaCrua("OcorrenciasEpiCamera", "Foto", id)));
        using var db = Db();
        Assert.Equal(Jpeg, await new ObterFotoOcorrenciaEpiQueryHandler(db).Handle(new ObterFotoOcorrenciaEpiQuery(id), default));
        // Rodar de novo não acha mais nada.
        Assert.Equal(0, await Rotina().CifrarTudoAsync(BuscarIdsSqlite, default));
    }

    [Fact]
    public async Task Rotina_OcorrenciasDaCamera_EmLotesDe10()
    {
        for (var i = 0; i < 23; i++) await GravarOcorrenciaAntigaEmTextoPuro();
        var lotes = new List<(string Tabela, int Lote, int Achados)>();
        async Task<List<Guid>> Observar(SstDbContext db, string tabela, string coluna, int lote, CancellationToken ct)
        {
            var ids = await BuscarIdsSqlite(db, tabela, coluna, lote, ct);
            lotes.Add((tabela, lote, ids.Count));
            return ids;
        }

        Assert.Equal(23, await Rotina().CifrarTudoAsync(Observar, default));

        var daCamera = lotes.Where(l => l.Tabela == "OcorrenciasEpiCamera").ToList();
        Assert.All(daCamera, l => Assert.Equal(CriptografiaFotosBackgroundService.TamanhoLoteCameras, l.Lote));
        Assert.Equal(new[] { 10, 10, 3, 0 }, daCamera.Select(l => l.Achados));
        Assert.All(lotes.Where(l => l.Tabela != "OcorrenciasEpiCamera"),
            l => Assert.Equal(CriptografiaFotosBackgroundService.TamanhoLotePadrao, l.Lote));
    }

    [Fact]
    public async Task Rotina_ConflitoDeVersao_DescartaETentaDeNovo_ECifra()
    {
        var id = await GravarOcorrenciaAntigaEmTextoPuro();
        var conflito = new ConflitoNaOcorrenciaInterceptor(vezes: 1);

        var total = await Rotina(conflito).CifrarTudoAsync(BuscarIdsSqlite, default);

        Assert.Equal(1, conflito.Disparos);
        Assert.Equal(1, total);
        Assert.True(FotoBiometricaCriptografiaConversor.EstaCifrado(await ColunaCrua("OcorrenciasEpiCamera", "Foto", id)));
    }

    [Fact]
    public async Task Rotina_ConflitoQueNaoPassa_DesisteDaTabelaSemDerrubarARotina_NemAsOutrasTabelas()
    {
        var ocorrenciaId = await GravarOcorrenciaAntigaEmTextoPuro();
        var fotoId = Guid.NewGuid();
        using (var db = Db())
        {
            db.FotosCadastroFacial.Add(new FotoCadastroFacial
            {
                Id = fotoId, TrabalhadorId = Guid.NewGuid(), Conteudo = Jpeg, ContentType = "image/jpeg", HashSha256 = "h", CapturadaEm = DateTime.UtcNow,
            });
            await db.SaveChangesAsync();
            await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE FotosCadastroFacial SET Conteudo = {Jpeg} WHERE Id = {fotoId}");
        }
        var conflito = new ConflitoNaOcorrenciaInterceptor(vezes: int.MaxValue);

        var total = await Rotina(conflito).CifrarTudoAsync(BuscarIdsSqlite, default);

        Assert.Equal(CriptografiaFotosBackgroundService.MaximoTentativasPorLote, conflito.Disparos);
        Assert.Equal(1, total); // só a foto do cadastro facial
        Assert.True(FotoBiometricaCriptografiaConversor.EstaCifrado(await ColunaCrua("FotosCadastroFacial", "Conteudo", fotoId)));
        // A ocorrência continua como estava (fica para o próximo início da API) e abre normalmente.
        Assert.Equal(Jpeg, await ColunaCrua("OcorrenciasEpiCamera", "Foto", ocorrenciaId));
    }
}
