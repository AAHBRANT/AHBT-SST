using AAHBRANT.SST.Application.Assinatura;
using AAHBRANT.SST.Application.Cameras;
using AAHBRANT.SST.Application.Cameras.Commands;
using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Application.Tests.TestSupport;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Domain.Enums;
using AAHBRANT.SST.Infrastructure.Persistencia;
using AAHBRANT.SST.Infrastructure.Seguranca;
using MediatR;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;

namespace AAHBRANT.SST.Application.Tests.Cameras;

// Fase 0 das câmeras: quadro do agente idempotente por (câmera, capturadaEm). O agente desiste da resposta em 90 s (ou recebe
// 503) e reenvia o MESMO quadro; o reenvio não pode ser analisado nem cobrado de novo. SQLite em memória de verdade (e não o
// InMemory do EF) porque é o índice ÚNICO (CameraId, CapturadaEmUtc) que barra a segunda análise, e porque a limpeza usa
// ExecuteDelete. A rota do agente roda com o escopo ZERADO (rota anônima com o Entra ligado), como em AgentesCameraTests.
public class QuadroAnalisadoCameraTests : IDisposable
{
    private static readonly byte[] Jpeg = { 0xFF, 0xD8, 0x10, 0x20 };
    private static readonly ISegredoDispositivoHasher Hasher = new SegredoDispositivoHasherService();

    private readonly SqliteConnection _conexao;
    private readonly DbContextOptions<SstDbContext> _opcoes;
    private readonly RelogioDeTeste _relogio = new();
    private readonly AnalisadorFalso _analisador = new();

    private Obra _obra = null!;
    private Camera _camera = null!;
    private AgenteCamera _agente = null!;
    private string _segredo = null!;

    public QuadroAnalisadoCameraTests()
    {
        ChavesCpfDeTeste.Configurar(); // a foto da ocorrência é cifrada com a chave das fotos
        _conexao = new SqliteConnection("DataSource=:memory:;Foreign Keys=False");
        _conexao.Open();
        _conexao.CreateCollation("Latin1_General_100_BIN2", (a, b) => string.Compare(a, b, StringComparison.Ordinal));
        _opcoes = new DbContextOptionsBuilder<SstDbContext>().UseSqlite(_conexao).Options;
        using var db = Global();
        db.Database.EnsureCreated();
        Semear().GetAwaiter().GetResult();
    }

    public void Dispose() => _conexao.Dispose();

    private async Task Semear()
    {
        using var db = Global();
        _obra = new Obra { Codigo = "OA", Nome = "Obra A" };
        // Tempo mínimo de confirmação 0: a primeira vista já confirma (só alcançável gravando direto no banco).
        _camera = new Camera
        {
            ObraId = _obra.Id, Nome = "Betoneira",
            PersistenciaCapaceteSegundos = 0, PersistenciaColeteSegundos = 0, PersistenciaOculosSegundos = 0,
        };
        _segredo = Hasher.GerarSegredo();
        _agente = new AgenteCamera { ObraId = _obra.Id, Nome = "PC da obra", SegredoHash = Hasher.GerarHash(_segredo) };
        db.AddRange(_obra, _camera, _agente);
        await db.SaveChangesAsync();
    }

    private SstDbContext Global(IInterceptor? interceptor = null)
    {
        if (interceptor is null) return new SstDbContext(_opcoes, new CurrentUserService());
        return new SstDbContext(new DbContextOptionsBuilder<SstDbContext>().UseSqlite(_conexao).AddInterceptors(interceptor).Options,
            new CurrentUserService());
    }

    // ---------- Falsos ----------

    private sealed class AnalisadorFalso : IAnalisadorEpiImagem
    {
        public Func<ResultadoAnaliseEpi> Resposta { get; set; } =
            () => new ResultadoAnaliseEpi(1, 1, 0, ConfiancaAnaliseEpi.Alta, Uso: new UsoIa(1000, 200));
        public int Chamadas { get; private set; }
        public Exception? Lancar { get; set; }

        // Portão: quando ligado, a análise só termina quando o teste libera (para simular dois envios ao mesmo tempo).
        public TaskCompletionSource? Portao { get; set; }
        public TaskCompletionSource Entrou { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public CancellationToken TokenRecebido { get; private set; }

        // Portão e exceção só na PRIMEIRA chamada (réplica lenta: o envio A fica preso; o B, que retoma, passa direto).
        public bool SoNaPrimeiraChamada { get; set; }

        public async Task<ResultadoAnaliseEpi> AnalisarAsync(byte[] imagemJpeg, CancellationToken ct)
        {
            var numero = ++Chamadas;
            TokenRecebido = ct;
            Entrou.TrySetResult();
            var vale = !SoNaPrimeiraChamada || numero == 1;
            if (vale && Portao is { } portao) await portao.Task;
            if (vale && Lancar is { } ex) throw ex;
            return Resposta();
        }
    }

    private sealed class TelegramFalso : ITelegramResumoService
    {
        public bool AlertasCameraConfigurados => true;
        public Task<bool> EnviarTextoCamerasAsync(string texto, CancellationToken ct) => Task.FromResult(true);
        public Task EnviarAsync(string mensagem, CancellationToken ct = default) => Task.CompletedTask;
        public Task<bool> EnviarImagemAsync(byte[] imagemPng, string legenda, CancellationToken ct = default) => Task.FromResult(true);
        public Task<bool> EnviarDocumentoAsync(byte[] arquivo, string nomeArquivo, string legenda, CancellationToken ct = default) => Task.FromResult(true);
        public Task<bool> EnviarFotoAsync(byte[] imagemJpeg, string legenda, CancellationToken ct = default) => Task.FromResult(true);
    }

    // Reconhecimento facial fica desligado na câmera (padrão): nada aqui deve ser chamado.
    private sealed class FacialInerte : IAutenticacaoFacialService
    {
        public Task<ResultadoIdentificacaoFacial> IdentificarSemRegistrarFalhaAsync(Guid obraId, byte[] fotoJpeg, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<RostoNaCena>> IdentificarRostosDaCenaAsync(Guid obraId, byte[] fotoJpeg, CancellationToken ct) => throw new NotSupportedException();
        public Task<ResultadoIdentificacaoFacial> IdentificarAsync(Guid obraId, byte[] fotoJpeg, CancellationToken ct, bool exigirMargemSobreSegundoColocado = true) => throw new NotSupportedException();
        public Task CadastrarAsync(Guid trabalhadorId, byte[] fotoJpeg, CancellationToken ct) => throw new NotSupportedException();
        public Task RemoverCadastroAsync(Guid trabalhadorId, CancellationToken ct) => throw new NotSupportedException();
        public Task RealocarCadastroAsync(Guid trabalhadorId, Guid obraAnteriorId, CancellationToken ct) => throw new NotSupportedException();
        public Task<ResultadoMigracaoModeloFacial?> MigrarModeloReconhecimentoAsync(Guid obraId, CancellationToken ct) => throw new NotSupportedException();
        public Task<DiagnosticoVinculosFacialDto> DiagnosticarVinculosAsync(Guid obraId, CancellationToken ct) => throw new NotSupportedException();
    }

    // Repassa o comando interno ao handler real e guarda o token recebido.
    private sealed class SenderParaHandler : ISender
    {
        private readonly AnalisarQuadroCameraCommandHandler _handler;
        public CancellationToken? TokenRecebido { get; private set; }
        public SenderParaHandler(AnalisarQuadroCameraCommandHandler handler) => _handler = handler;

        public async Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default)
        {
            TokenRecebido = cancellationToken;
            var comando = Assert.IsType<AnalisarQuadroCameraCommand>(request);
            return (TResponse)(object)await _handler.Handle(comando, cancellationToken);
        }
        public Task Send<TRequest>(TRequest request, CancellationToken cancellationToken = default) where TRequest : IRequest => throw new NotSupportedException();
        public Task<object?> Send(object request, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public IAsyncEnumerable<TResponse> CreateStream<TResponse>(IStreamRequest<TResponse> request, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public IAsyncEnumerable<object?> CreateStream(object request, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    // Conflito de versão simulado ao gravar a ocorrência (o SQLite não gera rowversion). Duas vezes esgota a nova tentativa
    // de GravarVistaAsync: a exceção escapa, como o 503 da rota.
    private sealed class ConflitoNaOcorrenciaInterceptor : SaveChangesInterceptor
    {
        private int _restantes;
        public ConflitoNaOcorrenciaInterceptor(int vezes) => _restantes = vezes;

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (_restantes > 0 && eventData.Context!.ChangeTracker.Entries<OcorrenciaEpiCamera>()
                    .Any(e => e.State is EntityState.Added or EntityState.Modified))
            {
                _restantes--;
                throw new DbUpdateConcurrencyException("Conflito simulado na ocorrência.");
            }
            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }

    // Outra réplica assume a linha presa no mesmo instante: imediatamente antes do UPDATE condicional desta requisição, grava
    // IniciadoEmUtc por fora, pela mesma conexão (como faria a outra réplica entre a leitura e a gravação desta).
    private sealed class OutraReplicaAssumeAntesInterceptor : SaveChangesInterceptor
    {
        private readonly SqliteConnection _conexao;
        private readonly DateTime _iniciadoPelaOutra;
        public int Disparos { get; private set; }

        public OutraReplicaAssumeAntesInterceptor(SqliteConnection conexao, DateTime iniciadoPelaOutra)
        {
            _conexao = conexao;
            _iniciadoPelaOutra = iniciadoPelaOutra;
        }

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (Disparos == 0 && eventData.Context!.ChangeTracker.Entries<QuadroAnalisadoCamera>().Any(e => e.State == EntityState.Modified))
            {
                Disparos++;
                using var comando = _conexao.CreateCommand();
                comando.CommandText = "UPDATE QuadrosAnalisadosCamera SET IniciadoEmUtc = $outro";
                comando.Parameters.AddWithValue("$outro", _iniciadoPelaOutra);
                comando.ExecuteNonQuery();
            }
            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }

    // A inserção da linha bate no índice único (DbUpdateException) nas N primeiras vezes, mas a linha que barrou já saiu quando o
    // handler a procura (a análise dela falhou e a liberou nesse meio-tempo).
    private sealed class InsercaoDoQuadroFalhaInterceptor : SaveChangesInterceptor
    {
        private int _restantes;
        public int Disparos { get; private set; }
        public InsercaoDoQuadroFalhaInterceptor(int vezes) => _restantes = vezes;

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (_restantes > 0 && eventData.Context!.ChangeTracker.Entries<QuadroAnalisadoCamera>().Any(e => e.State == EntityState.Added))
            {
                _restantes--;
                Disparos++;
                throw new DbUpdateException("Chave duplicada simulada; a linha que barrou a inserção já saiu.");
            }
            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }

    // ---------- Envio pela rota do agente ----------

    // Cada envio é uma requisição: contexto novo, com o escopo zerado da rota anônima.
    private async Task<ResultadoQuadroDto?> Enviar(DateTime capturadaEm, IInterceptor? interceptor = null, CancellationToken ct = default,
        SenderParaHandler[]? sender = null, string? segredo = null, Guid? cameraId = null)
    {
        var escopo = new CurrentUserService();
        escopo.DefinirEscopo(temAcessoGlobal: false, Array.Empty<Guid>());
        var builder = new DbContextOptionsBuilder<SstDbContext>().UseSqlite(_conexao);
        if (interceptor is not null) builder.AddInterceptors(interceptor);
        using var db = new SstDbContext(builder.Options, escopo);

        var interno = new AnalisarQuadroCameraCommandHandler(db, _analisador, new TelegramFalso(), new FacialInerte(),
            NullLogger<AnalisarQuadroCameraCommandHandler>.Instance, _relogio);
        var mediador = new SenderParaHandler(interno);
        if (sender is not null) sender[0] = mediador;
        var handler = new AnalisarQuadroAgenteCameraCommandHandler(db, new AgenteCameraAutenticador(db, Hasher), escopo, mediador,
            NullLogger<AnalisarQuadroAgenteCameraCommandHandler>.Instance, _relogio);
        return await handler.Handle(
            new AnalisarQuadroAgenteCameraCommand(_agente.Id, segredo ?? _segredo, "1.2.0", cameraId ?? _camera.Id, Jpeg, capturadaEm), ct);
    }

    private DateTime Captura() => _relogio.AgoraUtc.AddSeconds(-1);

    private async Task<List<QuadroAnalisadoCamera>> Linhas()
    {
        using var db = Global();
        return await db.QuadrosAnalisadosCamera.IgnoreQueryFilters().AsNoTracking().ToListAsync();
    }

    private async Task<Camera> LerCamera()
    {
        using var db = Global();
        return await db.Cameras.IgnoreQueryFilters().AsNoTracking().SingleAsync(c => c.Id == _camera.Id);
    }

    private async Task<int> Ocorrencias()
    {
        using var db = Global();
        return await db.OcorrenciasEpiCamera.IgnoreQueryFilters().CountAsync();
    }

    // ---------- Mesmo quadro duas vezes ----------

    [Fact]
    public async Task MesmoQuadroDuasVezes_UmaAnalise_MesmaOcorrencia_ConsumoContadoUmaVez()
    {
        var captura = Captura();

        var primeiro = await Enviar(captura);
        _relogio.Avancar(TimeSpan.FromSeconds(95)); // o agente desistiu (90 s) e reenviou
        var segundo = await Enviar(captura);

        Assert.Equal(1, _analisador.Chamadas);
        Assert.Equal(SituacaoQuadro.Ocorrencia, primeiro!.Situacao);
        Assert.NotNull(primeiro.OcorrenciaId);
        Assert.Equal(primeiro.OcorrenciaId, segundo!.OcorrenciaId);
        Assert.Equal(primeiro with { TrabalhadorNome = null }, segundo);
        Assert.Equal(1, await Ocorrencias());

        var camera = await LerCamera();
        Assert.Equal(1, camera.TotalAnalises);
        Assert.Equal(1, camera.AnalisesNoDia);
        Assert.Equal(1000, camera.TokensEntradaNoDia);
        Assert.Equal(200, camera.TokensSaidaNoDia);

        var linha = Assert.Single(await Linhas());
        Assert.Equal(EstadoQuadroAnalisadoCamera.Concluido, linha.Estado);
        Assert.Equal(_obra.Id, linha.ObraId);
        Assert.Equal(_relogio.AgoraUtc.AddSeconds(-95), linha.IniciadoEmUtc);
        Assert.NotNull(linha.ConcluidoEmUtc);
        Assert.True(linha.ResultadoJson!.Length <= 2000);
        // Mínimo de dado pessoal: o nome do trabalhador nunca fica guardado.
        Assert.DoesNotContain("trabalhadorNome", linha.ResultadoJson, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(primeiro.OcorrenciaId!.Value.ToString(), linha.ResultadoJson);
    }

    [Fact]
    public async Task QuadroDiferente_DaMesmaCamera_EAnalisadoNormalmente()
    {
        await Enviar(Captura());
        _relogio.Avancar(TimeSpan.FromSeconds(5));
        await Enviar(Captura());

        Assert.Equal(2, _analisador.Chamadas);
        Assert.Equal(2, (await Linhas()).Count);
    }

    // ---------- Duplicado enquanto a primeira análise corre ----------

    [Fact]
    public async Task Duplicado_EmAndamentoHaMenosDe3Min_DevolveIgnorado_SemSegundaAnalise()
    {
        var captura = Captura();
        using (var db = Global())
        {
            db.QuadrosAnalisadosCamera.Add(new QuadroAnalisadoCamera
            {
                ObraId = _obra.Id, CameraId = _camera.Id, CapturadaEmUtc = captura,
                Estado = EstadoQuadroAnalisadoCamera.EmAndamento, IniciadoEmUtc = _relogio.AgoraUtc,
            });
            await db.SaveChangesAsync();
        }
        _relogio.Avancar(TimeSpan.FromMinutes(3) - TimeSpan.FromSeconds(1));

        var resultado = await Enviar(captura);

        Assert.Equal(SituacaoQuadro.Ignorado, resultado!.Situacao);
        Assert.Equal(0, _analisador.Chamadas);
        Assert.Equal(EstadoQuadroAnalisadoCamera.EmAndamento, Assert.Single(await Linhas()).Estado);
        Assert.Equal(0, (await LerCamera()).TotalAnalises);
    }

    [Fact]
    public async Task Duplicado_EmAndamentoHaMaisDe3Min_ReplicaCaiu_ERetomado()
    {
        var captura = Captura();
        var inicioOriginal = _relogio.AgoraUtc;
        using (var db = Global())
        {
            db.QuadrosAnalisadosCamera.Add(new QuadroAnalisadoCamera
            {
                ObraId = _obra.Id, CameraId = _camera.Id, CapturadaEmUtc = captura,
                Estado = EstadoQuadroAnalisadoCamera.EmAndamento, IniciadoEmUtc = inicioOriginal,
            });
            await db.SaveChangesAsync();
        }
        _relogio.Avancar(AnalisarQuadroAgenteCameraCommandHandler.TempoMaximoEmAndamento);

        var resultado = await Enviar(captura);

        Assert.Equal(SituacaoQuadro.Ocorrencia, resultado!.Situacao);
        Assert.Equal(1, _analisador.Chamadas);
        var linha = Assert.Single(await Linhas());
        Assert.Equal(EstadoQuadroAnalisadoCamera.Concluido, linha.Estado);
        Assert.Equal(_relogio.AgoraUtc, linha.IniciadoEmUtc);

        // E o reenvio seguinte recebe o resultado guardado.
        Assert.Equal(resultado.OcorrenciaId, (await Enviar(captura))!.OcorrenciaId);
        Assert.Equal(1, _analisador.Chamadas);
    }

    [Fact]
    public async Task ReenvioEnquantoAPrimeiraAnaliseCorre_DevolveIgnorado_UmaUnicaAnalise()
    {
        var captura = Captura();
        _analisador.Portao = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var primeiro = Enviar(captura);
        await _analisador.Entrou.Task.WaitAsync(TimeSpan.FromSeconds(10));
        // O primeiro está na IA (linha EmAndamento gravada); o segundo chega ao mesmo tempo, por outra requisição.
        var segundo = await Enviar(captura);
        _analisador.Portao.SetResult();
        var resultadoPrimeiro = await primeiro;

        Assert.Equal(SituacaoQuadro.Ignorado, segundo!.Situacao);
        Assert.Equal(SituacaoQuadro.Ocorrencia, resultadoPrimeiro!.Situacao);
        Assert.Equal(1, _analisador.Chamadas);
        Assert.Equal(1, (await LerCamera()).TotalAnalises);
        Assert.Equal(EstadoQuadroAnalisadoCamera.Concluido, Assert.Single(await Linhas()).Estado);
    }

    // ---------- Retomada disputada, réplica lenta e linha que some ----------

    [Fact]
    public async Task Retomada_OutraReplicaAssumeNoMesmoInstante_DevolveIgnorado_SemAnalise()
    {
        var captura = Captura();
        using (var db = Global())
        {
            db.QuadrosAnalisadosCamera.Add(new QuadroAnalisadoCamera
            {
                ObraId = _obra.Id, CameraId = _camera.Id, CapturadaEmUtc = captura,
                Estado = EstadoQuadroAnalisadoCamera.EmAndamento, IniciadoEmUtc = _relogio.AgoraUtc,
            });
            await db.SaveChangesAsync();
        }
        _relogio.Avancar(AnalisarQuadroAgenteCameraCommandHandler.TempoMaximoEmAndamento);
        var iniciadoPelaOutra = _relogio.AgoraUtc.AddMilliseconds(-250);
        var outraReplica = new OutraReplicaAssumeAntesInterceptor(_conexao, iniciadoPelaOutra);

        var resultado = await Enviar(captura, outraReplica);

        Assert.Equal(1, outraReplica.Disparos);
        Assert.Equal(SituacaoQuadro.Ignorado, resultado!.Situacao);
        Assert.Equal(0, _analisador.Chamadas);
        var linha = Assert.Single(await Linhas());
        Assert.Equal(EstadoQuadroAnalisadoCamera.EmAndamento, linha.Estado);
        Assert.Equal(iniciadoPelaOutra, linha.IniciadoEmUtc);
        Assert.Equal(0, (await LerCamera()).TotalAnalises);
    }

    // Envio A preso na IA por mais de 3 min; o reenvio B retoma a linha e conclui. Quando A termina (com resultado ou com falha),
    // a linha não é mais dele (IniciadoEmUtc mudou): nem sobrescreve o resultado de B, nem apaga a linha.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Retomada_ReplicaLentaTerminaDepois_NaoSobrescreveNemApagaALinhaDeQuemRetomou(bool aLanca)
    {
        var captura = Captura();
        _analisador.SoNaPrimeiraChamada = true;
        _analisador.Portao = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        if (aLanca) _analisador.Lancar = new HttpRequestException("IA caiu na réplica lenta");

        var envioA = Enviar(captura);
        await _analisador.Entrou.Task.WaitAsync(TimeSpan.FromSeconds(10));
        _relogio.Avancar(AnalisarQuadroAgenteCameraCommandHandler.TempoMaximoEmAndamento);
        var resultadoB = await Enviar(captura);

        Assert.Equal(SituacaoQuadro.Ocorrencia, resultadoB!.Situacao);
        var linhaDeB = Assert.Single(await Linhas());
        Assert.Equal(EstadoQuadroAnalisadoCamera.Concluido, linhaDeB.Estado);
        Assert.Equal(_relogio.AgoraUtc, linhaDeB.IniciadoEmUtc);
        Assert.NotNull(linhaDeB.ResultadoJson);

        _analisador.Portao.SetResult();
        var resultadoA = await envioA.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(aLanca ? SituacaoQuadro.Falha : SituacaoQuadro.Ocorrencia, resultadoA!.Situacao);
        Assert.Equal(2, _analisador.Chamadas);
        var linha = Assert.Single(await Linhas());
        Assert.Equal(linhaDeB.Id, linha.Id);
        Assert.Equal(EstadoQuadroAnalisadoCamera.Concluido, linha.Estado);
        Assert.Equal(linhaDeB.IniciadoEmUtc, linha.IniciadoEmUtc);
        Assert.Equal(linhaDeB.ConcluidoEmUtc, linha.ConcluidoEmUtc);
        Assert.Equal(linhaDeB.ResultadoJson, linha.ResultadoJson);

        // O reenvio seguinte recebe o resultado de B, sem nova análise.
        _relogio.Avancar(TimeSpan.FromSeconds(95));
        Assert.Equal(resultadoB.OcorrenciaId, (await Enviar(captura))!.OcorrenciaId);
        Assert.Equal(2, _analisador.Chamadas);
    }

    [Fact]
    public async Task Reserva_LinhaQueBarrouSumiuDuasVezes_ExcecaoSobe_SemLinhaESemAnalise()
    {
        var insercaoFalha = new InsercaoDoQuadroFalhaInterceptor(vezes: 2);

        await Assert.ThrowsAsync<DbUpdateException>(() => Enviar(Captura(), insercaoFalha));

        Assert.Equal(2, insercaoFalha.Disparos);
        Assert.Empty(await Linhas());
        Assert.Equal(0, _analisador.Chamadas);
        Assert.Equal(0, (await LerCamera()).TotalAnalises);
    }

    [Fact]
    public async Task Reserva_LinhaQueBarrouSumiuUmaVez_TentaDeNovoEAnalisa()
    {
        var insercaoFalha = new InsercaoDoQuadroFalhaInterceptor(vezes: 1);

        var resultado = await Enviar(Captura(), insercaoFalha);

        Assert.Equal(1, insercaoFalha.Disparos);
        Assert.Equal(SituacaoQuadro.Ocorrencia, resultado!.Situacao);
        Assert.Equal(1, _analisador.Chamadas);
        Assert.Equal(EstadoQuadroAnalisadoCamera.Concluido, Assert.Single(await Linhas()).Estado);
    }

    // ---------- Agente desiste no meio ----------

    [Fact]
    public async Task AgenteDesisteNoMeio_AnaliseTerminaSemOTokenDaRequisicao_EReenvioRecebeOResultado()
    {
        var captura = Captura();
        _analisador.Portao = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var requisicao = new CancellationTokenSource();
        var sender = new SenderParaHandler[1];

        var envio = Enviar(captura, ct: requisicao.Token, sender: sender);
        await _analisador.Entrou.Task.WaitAsync(TimeSpan.FromSeconds(10));
        requisicao.Cancel(); // o agente desistiu (90 s) e fechou a conexão
        _analisador.Portao.SetResult();
        var resultado = await envio;

        Assert.Equal(CancellationToken.None, sender[0].TokenRecebido);
        Assert.False(_analisador.TokenRecebido.CanBeCanceled);
        Assert.Equal(SituacaoQuadro.Ocorrencia, resultado!.Situacao);
        Assert.Equal(EstadoQuadroAnalisadoCamera.Concluido, Assert.Single(await Linhas()).Estado);

        _relogio.Avancar(TimeSpan.FromSeconds(95));
        Assert.Equal(resultado.OcorrenciaId, (await Enviar(captura))!.OcorrenciaId);
        Assert.Equal(1, _analisador.Chamadas);
    }

    // ---------- Exceção no processamento ----------

    [Fact]
    public async Task ConflitoNaGravacao_ApagaALinha_RepassaAExcecao_EReenvioProcessa()
    {
        var captura = Captura();

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => Enviar(captura, new ConflitoNaOcorrenciaInterceptor(vezes: 2)));
        Assert.Empty(await Linhas());

        _relogio.Avancar(TimeSpan.FromSeconds(2)); // fora do intervalo mínimo entre análises da câmera
        var reenvio = await Enviar(captura);

        Assert.Equal(SituacaoQuadro.Ocorrencia, reenvio!.Situacao);
        Assert.Equal(2, _analisador.Chamadas);
        Assert.Equal(EstadoQuadroAnalisadoCamera.Concluido, Assert.Single(await Linhas()).Estado);
    }

    [Fact]
    public async Task AnalisadorLanca_OuEstouraOPrazo_DevolveFalha_ApagaALinha_EReenvioProcessa()
    {
        var captura = Captura();
        // Prazo de 45 s da IA estourado: OperationCanceledException de um token que não é o da requisição.
        _analisador.Lancar = new OperationCanceledException("prazo da IA");

        var falha = await Enviar(captura);

        Assert.Equal(SituacaoQuadro.Falha, falha!.Situacao);
        Assert.Empty(await Linhas());

        _analisador.Lancar = null;
        _relogio.Avancar(TimeSpan.FromSeconds(2));
        var reenvio = await Enviar(captura);

        Assert.Equal(SituacaoQuadro.Ocorrencia, reenvio!.Situacao);
        Assert.Equal(2, _analisador.Chamadas);
        Assert.Equal(EstadoQuadroAnalisadoCamera.Concluido, Assert.Single(await Linhas()).Estado);
    }

    [Fact]
    public async Task CameraDesligada_ExcecaoDoHandler_ApagaALinha()
    {
        using (var db = Global())
        {
            var camera = await db.Cameras.IgnoreQueryFilters().SingleAsync(c => c.Id == _camera.Id);
            camera.Habilitada = false;
            await db.SaveChangesAsync();
        }

        await Assert.ThrowsAsync<InvalidOperationException>(() => Enviar(Captura()));

        Assert.Empty(await Linhas());
        Assert.Equal(0, _analisador.Chamadas);
    }

    [Fact]
    public async Task CameraDeOutraObra_NaoCriaLinha()
    {
        var outraObra = new Obra { Codigo = "OB", Nome = "Obra B" };
        var outraCamera = new Camera { ObraId = outraObra.Id, Nome = "Portaria B" };
        using (var db = Global())
        {
            db.AddRange(outraObra, outraCamera);
            await db.SaveChangesAsync();
        }
        var escopo = new CurrentUserService();
        escopo.DefinirEscopo(temAcessoGlobal: false, Array.Empty<Guid>());
        using var anonimo = new SstDbContext(_opcoes, escopo);
        var handler = new AnalisarQuadroAgenteCameraCommandHandler(anonimo, new AgenteCameraAutenticador(anonimo, Hasher), escopo,
            new SenderParaHandler(new AnalisarQuadroCameraCommandHandler(anonimo, _analisador, new TelegramFalso(), new FacialInerte(),
                NullLogger<AnalisarQuadroCameraCommandHandler>.Instance, _relogio)),
            NullLogger<AnalisarQuadroAgenteCameraCommandHandler>.Instance, _relogio);

        await Assert.ThrowsAsync<KeyNotFoundException>(() => handler.Handle(
            new AnalisarQuadroAgenteCameraCommand(_agente.Id, _segredo, "1.2.0", outraCamera.Id, Jpeg, Captura()), default));

        Assert.Empty(await Linhas());
    }

    [Fact]
    public async Task SegredoErrado_DevolveNulo_SemLinhaESemAnalise()
    {
        var resultado = await Enviar(Captura(), segredo: Hasher.GerarSegredo());

        Assert.Null(resultado);
        Assert.Empty(await Linhas());
        Assert.Equal(0, _analisador.Chamadas);
    }

    [Fact]
    public async Task CameraRtspDeEquipamentoDeOutroAgente_NaoEncontrada_SemLinha()
    {
        var outroAgente = new AgenteCamera { ObraId = _obra.Id, Nome = "PC do almoxarifado", SegredoHash = Hasher.GerarHash(Hasher.GerarSegredo()) };
        var equipamento = new EquipamentoCamera { ObraId = _obra.Id, AgenteCameraId = outroAgente.Id, Nome = "Câmera do portão", Host = "192.168.0.20" };
        var cameraRtsp = new Camera
        {
            ObraId = _obra.Id, Nome = "Portão", Fonte = FonteCamera.Rtsp, EquipamentoCameraId = equipamento.Id, Canal = 1, Stream = 0,
        };
        using (var db = Global())
        {
            db.AddRange(outroAgente, equipamento, cameraRtsp);
            await db.SaveChangesAsync();
        }

        await Assert.ThrowsAsync<KeyNotFoundException>(() => Enviar(Captura(), cameraId: cameraRtsp.Id));

        Assert.Empty(await Linhas());
        Assert.Equal(0, _analisador.Chamadas);
    }

    [Fact]
    public async Task LimiteDiario_LiberaALinha_SemAnalise()
    {
        using (var db = Global())
        {
            var camera = await db.Cameras.IgnoreQueryFilters().SingleAsync(c => c.Id == _camera.Id);
            camera.TetoAnalisesDia = 1;
            camera.DiaDoConsumo = TetoDiarioCameraRegras.DiaEmBrasilia(_relogio.AgoraUtc);
            camera.AnalisesNoDia = 1;
            await db.SaveChangesAsync();
        }

        var resultado = await Enviar(Captura());

        Assert.Equal(SituacaoQuadro.LimiteDiario, resultado!.Situacao);
        Assert.Empty(await Linhas());
        Assert.Equal(0, _analisador.Chamadas);
    }

    [Fact]
    public async Task IgnoradoPeloHandler_OutroQuadroDaCameraNoMesmoSegundo_LiberaALinha()
    {
        using (var db = Global())
        {
            var camera = await db.Cameras.IgnoreQueryFilters().SingleAsync(c => c.Id == _camera.Id);
            camera.UltimaAnaliseEmUtc = _relogio.AgoraUtc; // outro quadro da câmera acabou de ser analisado
            await db.SaveChangesAsync();
        }

        var resultado = await Enviar(Captura());

        Assert.Equal(SituacaoQuadro.Ignorado, resultado!.Situacao);
        Assert.Empty(await Linhas());
        Assert.Equal(0, _analisador.Chamadas);
    }

    // ---------- Rota do navegador não muda ----------

    [Fact]
    public async Task RotaDoNavegador_NaoUsaORegistroDeQuadros()
    {
        using var db = Global();
        var handler = new AnalisarQuadroCameraCommandHandler(db, _analisador, new TelegramFalso(), new FacialInerte(),
            NullLogger<AnalisarQuadroCameraCommandHandler>.Instance, _relogio);
        var captura = Captura();

        await handler.Handle(new AnalisarQuadroCameraCommand(_camera.Id, Jpeg, captura), default);
        _relogio.Avancar(TimeSpan.FromSeconds(2));
        await handler.Handle(new AnalisarQuadroCameraCommand(_camera.Id, Jpeg, captura), default);

        Assert.Equal(2, _analisador.Chamadas);
        Assert.Empty(await Linhas());
    }

    // ---------- Limpeza de 48 h ----------

    [Fact]
    public async Task Limpeza_ApagaSoOQuePassouDe48h()
    {
        var agora = _relogio.AgoraUtc;
        QuadroAnalisadoCamera Linha(TimeSpan idade, EstadoQuadroAnalisadoCamera estado) => new()
        {
            ObraId = _obra.Id, CameraId = _camera.Id, CapturadaEmUtc = agora - idade, Estado = estado, IniciadoEmUtc = agora - idade,
        };
        var velhaConcluida = Linha(TimeSpan.FromHours(49), EstadoQuadroAnalisadoCamera.Concluido);
        var velhaEmAndamento = Linha(TimeSpan.FromHours(48) + TimeSpan.FromSeconds(1), EstadoQuadroAnalisadoCamera.EmAndamento);
        var noLimite = Linha(TimeSpan.FromHours(48), EstadoQuadroAnalisadoCamera.Concluido);
        var recente = Linha(TimeSpan.FromHours(1), EstadoQuadroAnalisadoCamera.Concluido);
        using (var db = Global())
        {
            db.QuadrosAnalisadosCamera.AddRange(velhaConcluida, velhaEmAndamento, noLimite, recente);
            await db.SaveChangesAsync();
        }

        int apagados;
        using (var db = Global())
            apagados = await new LimparQuadrosAnalisadosCameraCommandHandler(db, _relogio).Handle(new LimparQuadrosAnalisadosCameraCommand(), default);

        Assert.Equal(2, apagados);
        var restantes = (await Linhas()).Select(l => l.Id).OrderBy(i => i).ToList();
        Assert.Equal(new[] { noLimite.Id, recente.Id }.OrderBy(i => i).ToList(), restantes);
    }
}
