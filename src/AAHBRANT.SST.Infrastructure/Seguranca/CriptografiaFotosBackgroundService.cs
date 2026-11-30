using System.Linq.Expressions;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace AAHBRANT.SST.Infrastructure.Seguranca;

// Cifra as fotos biométricas gravadas antes de 12/10, quando ficavam em texto puro (ver
// FotoBiometricaCriptografiaConversor), e as fotos das ocorrências de EPI das câmeras gravadas antes da Fase 0.
// Acha pelo SQL as linhas sem o prefixo de cifra e regrava cada uma pelo EF, que aplica o conversor. Roda ao
// iniciar a API, em lotes pequenos com pausa, e termina quando não sobra nada. Só em SQL Server (a busca pelo
// prefixo é SQL direto); nos testes, com banco em memória, não roda.
//
// Lote por tabela: a foto da câmera tem até 4 MB e o lote fica inteiro em memória (lida, decifrada e regravada),
// então o lote das câmeras é menor. Conflito de versão (RowVersion): a ocorrência da câmera é atualizada a cada
// vista; se a linha mudou entre a leitura e a gravação, descarta o lote, espera e tenta de novo. Esgotadas as
// tentativas, desiste só daquela tabela nesta execução (as linhas que sobraram ficam para o próximo início da API).
public class CriptografiaFotosBackgroundService : BackgroundService
{
    internal const int TamanhoLotePadrao = 50;
    internal const int TamanhoLoteCameras = 10;
    internal const int MaximoTentativasPorLote = 3;
    // "SSTFOTO1" em hexadecimal: o prefixo que o conversor coloca na frente de toda foto cifrada.
    private const string PrefixoHex = "0x535354464F544F31";

    // Devolve até tamanhoLote ids da tabela cuja coluna ainda não tem o prefixo de cifra. Nome de tabela/coluna vem
    // sempre das constantes deste arquivo, nunca de entrada externa.
    internal delegate Task<List<Guid>> BuscarIdsSemCifra(SstDbContext db, string tabela, string coluna, int tamanhoLote, CancellationToken ct);

    private readonly IServiceProvider _services;
    private readonly ILogger<CriptografiaFotosBackgroundService> _logger;
    private readonly TimeSpan _pausaEntreLotes;
    private readonly TimeSpan _esperaAposConflito;

    public CriptografiaFotosBackgroundService(IServiceProvider services, ILogger<CriptografiaFotosBackgroundService> logger)
        : this(services, logger, TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(5))
    {
    }

    // Pausas configuráveis só para os testes.
    internal CriptografiaFotosBackgroundService(IServiceProvider services, ILogger<CriptografiaFotosBackgroundService> logger,
        TimeSpan pausaEntreLotes, TimeSpan esperaAposConflito)
    {
        _services = services;
        _logger = logger;
        _pausaEntreLotes = pausaEntreLotes;
        _esperaAposConflito = esperaAposConflito;
    }

    private static readonly TabelaComFoto[] Tabelas =
    {
        new TabelaComFoto<DocumentoSignatario>("DocumentoSignatarios", "FotoEvidenciaConteudo", TamanhoLotePadrao,
            (db, ids) => db.DocumentoSignatarios.IgnoreQueryFilters().Where(e => ids.Contains(e.Id)), e => e.FotoEvidenciaConteudo),
        new TabelaComFoto<FotoCadastroFacial>("FotosCadastroFacial", "Conteudo", TamanhoLotePadrao,
            (db, ids) => db.FotosCadastroFacial.IgnoreQueryFilters().Where(e => ids.Contains(e.Id)), e => e.Conteudo),
        new TabelaComFoto<DdsParticipante>("DdsParticipantes", "FotoConteudo", TamanhoLotePadrao,
            (db, ids) => db.DdsParticipantes.IgnoreQueryFilters().Where(e => ids.Contains(e.Id)), e => e.FotoConteudo),
        new TabelaComFoto<Trabalhador>("Trabalhadores", "FotoConteudo", TamanhoLotePadrao,
            (db, ids) => db.Trabalhadores.IgnoreQueryFilters().Where(e => ids.Contains(e.Id)), e => e.FotoConteudo),
        new TabelaComFoto<OcorrenciaEpiCamera>("OcorrenciasEpiCamera", "Foto", TamanhoLoteCameras,
            (db, ids) => db.OcorrenciasEpiCamera.IgnoreQueryFilters().Where(e => ids.Contains(e.Id)), e => e.Foto),
    };

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            // Dá tempo de a API subir e aplicar as migrations antes de mexer no banco.
            await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken);
            await CifrarTudoAsync(BuscarIdsSqlServerAsync, stoppingToken);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Falha ao criptografar as fotos biométricas antigas; tenta de novo no próximo início da API.");
        }
    }

    internal async Task<int> CifrarTudoAsync(BuscarIdsSemCifra buscarIds, CancellationToken ct)
    {
        var total = 0;
        foreach (var tabela in Tabelas)
            total += await CifrarTabelaAsync(tabela, buscarIds, ct);
        if (total > 0)
            _logger.LogInformation("Criptografia das fotos biométricas antigas concluída: {Total} registro(s).", total);
        return total;
    }

    private async Task<int> CifrarTabelaAsync(TabelaComFoto tabela, BuscarIdsSemCifra buscarIds, CancellationToken ct)
    {
        var total = 0;
        var conflitosSeguidos = 0;
        while (!ct.IsCancellationRequested)
        {
            using var escopo = _services.CreateScope();
            var db = escopo.ServiceProvider.GetRequiredService<SstDbContext>();

            var ids = await buscarIds(db, tabela.Tabela, tabela.Coluna, tabela.TamanhoLote, ct);
            if (ids.Count == 0)
                return total;

            var regravadas = await tabela.MarcarParaRegravarAsync(db, ids, ct);
            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateConcurrencyException)
            {
                // Alguma linha do lote mudou depois da leitura: nada do lote foi gravado. Descarta e relê na próxima volta.
                db.ChangeTracker.Clear();
                conflitosSeguidos++;
                if (conflitosSeguidos >= MaximoTentativasPorLote)
                {
                    _logger.LogWarning(
                        "Criptografia das fotos antigas de {Tabela} interrompida nesta execução após {Tentativas} conflitos de versão seguidos; continua no próximo início da API.",
                        tabela.Tabela, conflitosSeguidos);
                    return total;
                }
                await Task.Delay(_esperaAposConflito, ct);
                continue;
            }

            conflitosSeguidos = 0;
            total += regravadas;
            await Task.Delay(_pausaEntreLotes, ct);
        }
        return total;
    }

    private static async Task<List<Guid>> BuscarIdsSqlServerAsync(SstDbContext db, string tabela, string coluna, int tamanhoLote, CancellationToken ct)
    {
        if (!db.Database.IsSqlServer())
            return new List<Guid>();

        // Nome de tabela/coluna vem de constantes deste arquivo, nunca de entrada externa.
#pragma warning disable EF1002
        return await db.Database.SqlQueryRaw<Guid>(
            $"SELECT TOP ({tamanhoLote}) Id AS Value FROM [{tabela}] WHERE [{coluna}] IS NOT NULL AND DATALENGTH([{coluna}]) > 0 " +
            $"AND (DATALENGTH([{coluna}]) < 8 OR SUBSTRING([{coluna}], 1, 8) <> {PrefixoHex})").ToListAsync(ct);
#pragma warning restore EF1002
    }

    private abstract class TabelaComFoto
    {
        protected TabelaComFoto(string tabela, string coluna, int tamanhoLote)
        {
            Tabela = tabela;
            Coluna = coluna;
            TamanhoLote = tamanhoLote;
        }

        public string Tabela { get; }
        public string Coluna { get; }
        public int TamanhoLote { get; }

        // Carrega o lote e marca a coluna da foto como alterada: o SaveChanges regrava passando pelo conversor (cifra).
        public abstract Task<int> MarcarParaRegravarAsync(SstDbContext db, List<Guid> ids, CancellationToken ct);
    }

    private sealed class TabelaComFoto<T> : TabelaComFoto where T : class
    {
        private readonly Func<SstDbContext, List<Guid>, IQueryable<T>> _carregar;
        private readonly Expression<Func<T, byte[]?>> _propriedade;

        public TabelaComFoto(string tabela, string coluna, int tamanhoLote,
            Func<SstDbContext, List<Guid>, IQueryable<T>> carregar, Expression<Func<T, byte[]?>> propriedade)
            : base(tabela, coluna, tamanhoLote)
        {
            _carregar = carregar;
            _propriedade = propriedade;
        }

        public override async Task<int> MarcarParaRegravarAsync(SstDbContext db, List<Guid> ids, CancellationToken ct)
        {
            var entidades = await _carregar(db, ids).ToListAsync(ct);
            foreach (var entidade in entidades)
                db.Entry(entidade).Property(_propriedade).IsModified = true;
            return entidades.Count;
        }
    }
}
