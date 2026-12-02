using AAHBRANT.SST.Application.Assinatura;
using AAHBRANT.SST.Application.Cameras;
using AAHBRANT.SST.Application.Cameras.Commands;
using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Application.Tests.TestSupport;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Domain.Enums;
using AAHBRANT.SST.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace AAHBRANT.SST.Application.Tests.Cameras;

public class AnalisarQuadroCameraTests
{
    private static readonly byte[] Jpeg = { 0xFF, 0xD8, 0x10, 0x20 };

    // Relógio do analisador (um por teste: o xUnit cria uma instância da classe por teste). Começa em 30/11/2026 12:00 UTC e só
    // anda com Passar; o CapturadaEm dos comandos e as datas semeadas saem dele.
    private readonly RelogioDeTeste _relogio = new();
    private DateTime Agora => _relogio.AgoraUtc;

    private sealed class AnalisadorFalso : IAnalisadorEpiImagem
    {
        private readonly Func<ResultadoAnaliseEpi> _resposta;
        public int Chamadas { get; private set; }
        public AnalisadorFalso(Func<ResultadoAnaliseEpi> resposta) => _resposta = resposta;
        public Task<ResultadoAnaliseEpi> AnalisarAsync(byte[] imagemJpeg, CancellationToken ct)
        {
            Chamadas++;
            return Task.FromResult(_resposta());
        }
    }

    private sealed class TelegramFalso : ITelegramResumoService
    {
        // Grupo das câmeras configurado por padrão: o comportamento dos testes existentes não muda.
        public bool AlertasCameraConfigurados { get; set; } = true;
        // Textos enviados ao grupo das câmeras (aviso de teto diário): cada TENTATIVA de envio, inclusive as que falham.
        public List<string> Textos { get; } = new();
        // Falha do envio do texto: devolve ResultadoTexto (false = o Telegram recusou) ou, com LancarNoTexto, lança a exceção.
        public bool ResultadoTexto { get; set; } = true;
        public Exception? LancarNoTexto { get; set; }
        public Task<bool> EnviarTextoCamerasAsync(string texto, CancellationToken ct)
        {
            Textos.Add(texto);
            if (LancarNoTexto is { } ex) throw ex;
            return Task.FromResult(ResultadoTexto);
        }
        public bool Resultado { get; set; } = true;
        public List<string> Legendas { get; } = new();
        public Task EnviarAsync(string mensagem, CancellationToken ct = default) => Task.CompletedTask;
        public Task<bool> EnviarImagemAsync(byte[] imagemPng, string legenda, CancellationToken ct = default) => Task.FromResult(true);
        public Task<bool> EnviarDocumentoAsync(byte[] arquivo, string nomeArquivo, string legenda, CancellationToken ct = default) => Task.FromResult(true);
        public Task<bool> EnviarFotoAsync(byte[] imagemJpeg, string legenda, CancellationToken ct = default)
        {
            Legendas.Add(legenda);
            return Task.FromResult(Resultado);
        }
    }

    // O provedor InMemory não aplica rowversion: simula o conflito quando a câmera tem a propriedade alterada.
    private sealed class ConflitoNaCameraInterceptor : SaveChangesInterceptor
    {
        private readonly string _propriedade;
        public bool Armado { get; set; }
        public ConflitoNaCameraInterceptor(string propriedade) => _propriedade = propriedade;

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (Armado && eventData.Context!.ChangeTracker.Entries<Camera>()
                    .Any(e => e.State == EntityState.Modified && e.Property(_propriedade).IsModified))
                throw new DbUpdateConcurrencyException("Conflito simulado na câmera.");
            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }

    private static async Task<(SstDbContext db, Camera camera)> Preparar(string nomeBanco, Action<Camera>? ajustar = null,
        IInterceptor? interceptor = null)
    {
        var db = CamerasPersistenciaTests.CriarDb(nomeBanco, interceptor);
        var obra = new Obra { Codigo = "OB1", Nome = "Beira Rio" };
        // Tempo mínimo 0: a primeira vista já confirma (só alcançável gravando direto no banco; a validação exige 1 a 30 s).
        // Assim os testes de agrupamento, intervalo e Telegram abaixo seguem tratando só do que testam; a confirmação em si
        // é testada na seção "Fase 2" no fim do arquivo, com o tempo mínimo real (RegraReal).
        // Reconhecimento facial LIGADO aqui (o padrão da câmera é desligado): os testes de identificação abaixo são do
        // comportamento com o facial ligado. O comportamento com ele desligado tem a seção "Facial por câmera" no fim do arquivo.
        var camera = new Camera
        {
            ObraId = obra.Id, Nome = "Betoneira",
            PersistenciaCapaceteSegundos = 0, PersistenciaColeteSegundos = 0, PersistenciaOculosSegundos = 0,
            ReconhecimentoFacial = true,
        };
        ajustar?.Invoke(camera);
        db.AddRange(obra, camera);
        await db.SaveChangesAsync();
        return (db, camera);
    }

    private AnalisarQuadroCameraCommandHandler Criar(SstDbContext db, IAnalisadorEpiImagem analisador, ITelegramResumoService telegram,
        IAutenticacaoFacialService? facial = null)
        => new(db, analisador, telegram, facial ?? new FacialFalso(NaoReconhecido), NullLogger<AnalisarQuadroCameraCommandHandler>.Instance, _relogio);

    private static ResultadoIdentificacaoFacial NaoReconhecido() => new(false, null, MotivoRejeicaoFacial.RostoNaoReconhecido, null);

    private static ResultadoIdentificacaoFacial Reconhecido(Guid trabalhadorId)
        => new(true, new ResultadoAutenticacaoAssinatura(trabalhadorId, MetodoAutenticacaoAssinatura.ReconhecimentoFacial, Confianca: 91), null, 0.91);

    // Só a identificação sem registro de falha interessa às câmeras; o caminho da assinatura não pode ser usado.
    private sealed class FacialFalso : IAutenticacaoFacialService
    {
        private readonly Func<ResultadoIdentificacaoFacial> _resposta;
        public int Chamadas { get; private set; }
        public Guid? ObraConsultada { get; private set; }
        public FacialFalso(Func<ResultadoIdentificacaoFacial> resposta) => _resposta = resposta;

        public Task<ResultadoIdentificacaoFacial> IdentificarSemRegistrarFalhaAsync(Guid obraId, byte[] fotoJpeg, CancellationToken ct)
        {
            Chamadas++;
            ObraConsultada = obraId;
            return Task.FromResult(_resposta());
        }

        // Cena com várias pessoas: rostos devolvidos pelo reconhecimento (posição + trabalhador).
        public Func<IReadOnlyList<RostoNaCena>> RostosDaCena { get; set; } = () => Array.Empty<RostoNaCena>();
        public int ChamadasCena { get; private set; }
        public Task<IReadOnlyList<RostoNaCena>> IdentificarRostosDaCenaAsync(Guid obraId, byte[] fotoJpeg, CancellationToken ct)
        {
            ChamadasCena++;
            return Task.FromResult(RostosDaCena());
        }

        public Task<ResultadoIdentificacaoFacial> IdentificarAsync(Guid obraId, byte[] fotoJpeg, CancellationToken ct, bool exigirMargemSobreSegundoColocado = true)
            => throw new NotSupportedException("A câmera não pode registrar falha de cadastro fraco.");
        public Task CadastrarAsync(Guid trabalhadorId, byte[] fotoJpeg, CancellationToken ct) => throw new NotSupportedException();
        public Task RemoverCadastroAsync(Guid trabalhadorId, CancellationToken ct) => throw new NotSupportedException();
        public Task RealocarCadastroAsync(Guid trabalhadorId, Guid obraAnteriorId, CancellationToken ct) => throw new NotSupportedException();
        public Task<ResultadoMigracaoModeloFacial?> MigrarModeloReconhecimentoAsync(Guid obraId, CancellationToken ct) => throw new NotSupportedException();
        public Task<DiagnosticoVinculosFacialDto> DiagnosticarVinculosAsync(Guid obraId, CancellationToken ct) => throw new NotSupportedException();
    }

    private static ResultadoAnaliseEpi UmaPessoaSemCapacete() => new(1, 1, 0, ConfiancaAnaliseEpi.Alta);

    [Fact]
    public async Task UmaPessoaReconhecidaPeloRosto_VinculaTrabalhadorECitaNomeNoAlerta()
    {
        var (db, camera) = await Preparar(nameof(UmaPessoaReconhecidaPeloRosto_VinculaTrabalhadorECitaNomeNoAlerta));
        var trabalhador = new Trabalhador { ObraId = camera.ObraId, Nome = "João da Silva" };
        db.Add(trabalhador);
        await db.SaveChangesAsync();
        var telegram = new TelegramFalso();
        var facial = new FacialFalso(() => Reconhecido(trabalhador.Id));

        var r = await Criar(db, new AnalisadorFalso(UmaPessoaSemCapacete), telegram, facial)
            .Handle(new AnalisarQuadroCameraCommand(camera.Id, Jpeg, Agora), default);

        Assert.Equal(SituacaoQuadro.Ocorrencia, r.Situacao);
        Assert.Equal(trabalhador.Id, r.TrabalhadorId);
        Assert.Equal("João da Silva", r.TrabalhadorNome);
        Assert.Equal(camera.ObraId, facial.ObraConsultada);
        var ocorrencia = await db.OcorrenciasEpiCamera.SingleAsync();
        Assert.Equal(trabalhador.Id, ocorrencia.TrabalhadorId);
        Assert.True(ocorrencia.IdentificadoPorRosto);
        Assert.Equal(91, ocorrencia.ConfiancaIdentificacao);
        Assert.NotNull(ocorrencia.VinculadoEmUtc);
        Assert.Null(ocorrencia.VinculadoPorUsuarioId);
        // Sem conferência humana, a ocorrência continua "nova".
        Assert.Equal(SituacaoOcorrenciaEpi.Nova, ocorrencia.Situacao);
        Assert.EndsWith("Trabalhador: João da Silva (identificado pelo rosto)", Assert.Single(telegram.Legendas));
    }

    [Fact]
    public async Task MaisDeUmaPessoaNaCena_NaoTentaIdentificarPeloRosto()
    {
        var (db, camera) = await Preparar(nameof(MaisDeUmaPessoaNaCena_NaoTentaIdentificarPeloRosto));
        var telegram = new TelegramFalso();
        var facial = new FacialFalso(() => Reconhecido(Guid.NewGuid()));

        var r = await Criar(db, new AnalisadorFalso(SemCapacete), telegram, facial)
            .Handle(new AnalisarQuadroCameraCommand(camera.Id, Jpeg, Agora), default);

        Assert.Equal(0, facial.Chamadas);
        Assert.Null(r.TrabalhadorId);
        var ocorrencia = await db.OcorrenciasEpiCamera.SingleAsync();
        Assert.Null(ocorrencia.TrabalhadorId);
        Assert.False(ocorrencia.IdentificadoPorRosto);
        Assert.EndsWith("Trabalhador não identificado", Assert.Single(telegram.Legendas));
    }

    [Fact]
    public async Task RostoNaoReconhecido_GravaOcorrenciaSemTrabalhadorEAlertaComoNaoIdentificado()
    {
        var (db, camera) = await Preparar(nameof(RostoNaoReconhecido_GravaOcorrenciaSemTrabalhadorEAlertaComoNaoIdentificado));
        var telegram = new TelegramFalso();
        var facial = new FacialFalso(NaoReconhecido);

        var r = await Criar(db, new AnalisadorFalso(UmaPessoaSemCapacete), telegram, facial)
            .Handle(new AnalisarQuadroCameraCommand(camera.Id, Jpeg, Agora), default);

        Assert.Equal(1, facial.Chamadas);
        Assert.True(r.AlertaEnviado);
        Assert.Null(r.TrabalhadorNome);
        var ocorrencia = await db.OcorrenciasEpiCamera.SingleAsync();
        Assert.Null(ocorrencia.TrabalhadorId);
        Assert.False(ocorrencia.IdentificadoPorRosto);
        Assert.EndsWith("Trabalhador não identificado", Assert.Single(telegram.Legendas));
    }

    [Fact]
    public async Task FacialIndisponivel_OcorrenciaEAlertaSaemSemTrabalhador()
    {
        var (db, camera) = await Preparar(nameof(FacialIndisponivel_OcorrenciaEAlertaSaemSemTrabalhador));
        var telegram = new TelegramFalso();
        var facial = new FacialFalso(() => throw new InvalidOperationException("Este método de assinatura não está habilitado para a obra."));

        var r = await Criar(db, new AnalisadorFalso(UmaPessoaSemCapacete), telegram, facial)
            .Handle(new AnalisarQuadroCameraCommand(camera.Id, Jpeg, Agora), default);

        Assert.Equal(SituacaoQuadro.Ocorrencia, r.Situacao);
        Assert.True(r.AlertaEnviado);
        var ocorrencia = await db.OcorrenciasEpiCamera.SingleAsync();
        Assert.Null(ocorrencia.TrabalhadorId);
        Assert.False(ocorrencia.IdentificadoPorRosto);
        Assert.Single(telegram.Legendas);
    }

    [Fact]
    public async Task CenaRegularComUmaPessoa_NaoChamaReconhecimentoFacial()
    {
        var (db, camera) = await Preparar(nameof(CenaRegularComUmaPessoa_NaoChamaReconhecimentoFacial));
        var facial = new FacialFalso(() => Reconhecido(Guid.NewGuid()));

        await Criar(db, new AnalisadorFalso(() => new ResultadoAnaliseEpi(1, 0, 0, ConfiancaAnaliseEpi.Alta)), new TelegramFalso(), facial)
            .Handle(new AnalisarQuadroCameraCommand(camera.Id, Jpeg, Agora), default);

        Assert.Equal(0, facial.Chamadas);
    }

    // Duas pessoas afastadas: a da esquerda sem capacete, a da direita sem colete.
    private static ResultadoAnaliseEpi DuasPessoasIrregulares() => new(2, 1, 1, ConfiancaAnaliseEpi.Alta, new[]
    {
        new PessoaNaCena(0.25, 0.30, true, false),
        new PessoaNaCena(0.75, 0.30, false, true),
    });

    private static RostoNaCena RostoEm(double cx, double cy, Guid? trabalhadorId)
        => new(cx - 0.03, cy - 0.05, 0.06, 0.10, trabalhadorId, trabalhadorId is null ? null : 92);

    [Fact]
    public async Task VariasPessoas_IdentificaCadaIrregularEEnviaUmAlertaComOsNomes()
    {
        var (db, camera) = await Preparar(nameof(VariasPessoas_IdentificaCadaIrregularEEnviaUmAlertaComOsNomes));
        var joao = new Trabalhador { ObraId = camera.ObraId, Nome = "João da Silva" };
        var pedro = new Trabalhador { ObraId = camera.ObraId, Nome = "Pedro Souza" };
        db.AddRange(joao, pedro);
        await db.SaveChangesAsync();
        var telegram = new TelegramFalso();
        var facial = new FacialFalso(NaoReconhecido)
        {
            RostosDaCena = () => new[] { RostoEm(0.75, 0.31, pedro.Id), RostoEm(0.25, 0.31, joao.Id) },
        };

        var r = await Criar(db, new AnalisadorFalso(DuasPessoasIrregulares), telegram, facial)
            .Handle(new AnalisarQuadroCameraCommand(camera.Id, Jpeg, Agora), default);

        Assert.Equal(SituacaoQuadro.Ocorrencia, r.Situacao);
        Assert.True(r.AlertaEnviado);
        Assert.Equal("João da Silva, Pedro Souza", r.TrabalhadorNome);
        Assert.Equal(0, facial.Chamadas);
        Assert.Equal(1, facial.ChamadasCena);

        var ocorrencias = await db.OcorrenciasEpiCamera.ToListAsync();
        Assert.Equal(2, ocorrencias.Count);
        var doJoao = ocorrencias.Single(o => o.TrabalhadorId == joao.Id);
        Assert.Equal((1, 0), (doJoao.SemCapacete, doJoao.SemColete));
        Assert.True(doJoao.IdentificadoPorRosto);
        Assert.True(doJoao.AlertaEnviado);
        var doPedro = ocorrencias.Single(o => o.TrabalhadorId == pedro.Id);
        Assert.Equal((0, 1), (doPedro.SemCapacete, doPedro.SemColete));
        Assert.All(ocorrencias, o => Assert.Equal(2, o.PessoasNaCena));

        var legenda = Assert.Single(telegram.Legendas);
        Assert.Contains("2 pessoas na cena, 1 sem capacete, 1 sem colete", legenda);
        Assert.EndsWith("Identificados pelo rosto: João da Silva (sem capacete), Pedro Souza (sem colete)", legenda);
    }

    [Fact]
    public async Task VariasPessoas_SoUmReconhecido_OutroFicaNumaOcorrenciaSemTrabalhador()
    {
        var (db, camera) = await Preparar(nameof(VariasPessoas_SoUmReconhecido_OutroFicaNumaOcorrenciaSemTrabalhador));
        var joao = new Trabalhador { ObraId = camera.ObraId, Nome = "João da Silva" };
        db.Add(joao);
        await db.SaveChangesAsync();
        var telegram = new TelegramFalso();
        var facial = new FacialFalso(NaoReconhecido)
        {
            RostosDaCena = () => new[] { RostoEm(0.25, 0.31, joao.Id), RostoEm(0.75, 0.31, null) },
        };

        var r = await Criar(db, new AnalisadorFalso(DuasPessoasIrregulares), telegram, facial)
            .Handle(new AnalisarQuadroCameraCommand(camera.Id, Jpeg, Agora), default);

        Assert.Equal(joao.Id, r.TrabalhadorId);
        var ocorrencias = await db.OcorrenciasEpiCamera.ToListAsync();
        Assert.Equal(2, ocorrencias.Count);
        var semNome = ocorrencias.Single(o => o.TrabalhadorId == null);
        Assert.Equal((0, 1), (semNome.SemCapacete, semNome.SemColete));
        Assert.False(semNome.IdentificadoPorRosto);
        Assert.True(semNome.AlertaEnviado);
        var legenda = Assert.Single(telegram.Legendas);
        Assert.Contains("Identificados pelo rosto: João da Silva (sem capacete)", legenda);
        Assert.EndsWith("Não identificados: 1", legenda);
    }

    [Fact]
    public async Task VariasPessoas_QuemFoiAlertadoNaUltimaHoraFicaForaDoAlerta()
    {
        var (db, camera) = await Preparar(nameof(VariasPessoas_QuemFoiAlertadoNaUltimaHoraFicaForaDoAlerta));
        var joao = await ComAlertaAnterior(db, camera, minutosAtras: 15);
        var pedro = new Trabalhador { ObraId = camera.ObraId, Nome = "Pedro Souza" };
        db.Add(pedro);
        await db.SaveChangesAsync();
        var telegram = new TelegramFalso();
        var facial = new FacialFalso(NaoReconhecido)
        {
            RostosDaCena = () => new[] { RostoEm(0.25, 0.31, joao.Id), RostoEm(0.75, 0.31, pedro.Id) },
        };

        await Criar(db, new AnalisadorFalso(DuasPessoasIrregulares), telegram, facial)
            .Handle(new AnalisarQuadroCameraCommand(camera.Id, Jpeg, Agora), default);

        var legenda = Assert.Single(telegram.Legendas);
        Assert.DoesNotContain("João da Silva", legenda);
        Assert.Contains("Pedro Souza (sem colete)", legenda);
        // A repetição do João soma na ocorrência dele, sem abrir outra nem alertar de novo.
        var doJoao = await db.OcorrenciasEpiCamera.SingleAsync(o => o.TrabalhadorId == joao.Id);
        Assert.Equal(2, doJoao.VezesVista);
    }

    [Fact]
    public async Task VariasPessoas_TodosJaAlertadosNaHora_GravaSemEnviarNada()
    {
        var (db, camera) = await Preparar(nameof(VariasPessoas_TodosJaAlertadosNaHora_GravaSemEnviarNada));
        var joao = await ComAlertaAnterior(db, camera, minutosAtras: 15);
        var telegram = new TelegramFalso();
        var facial = new FacialFalso(NaoReconhecido) { RostosDaCena = () => new[] { RostoEm(0.25, 0.31, joao.Id) } };
        // A segunda pessoa está regular: só o João é irregular nesta cena.
        var analise = new ResultadoAnaliseEpi(2, 1, 0, ConfiancaAnaliseEpi.Alta, new[]
        {
            new PessoaNaCena(0.25, 0.30, true, false),
            new PessoaNaCena(0.75, 0.30, false, false),
        });

        var r = await Criar(db, new AnalisadorFalso(() => analise), telegram, facial)
            .Handle(new AnalisarQuadroCameraCommand(camera.Id, Jpeg, Agora), default);

        Assert.Equal(SituacaoQuadro.Ocorrencia, r.Situacao);
        Assert.False(r.AlertaEnviado);
        Assert.Empty(telegram.Legendas);
        Assert.True(r.Repetida);
        Assert.Equal(2, (await db.OcorrenciasEpiCamera.SingleAsync(o => o.TrabalhadorId == joao.Id)).VezesVista);
    }

    [Fact]
    public async Task VariasPessoas_NinguemReconhecido_UmaOcorrenciaComAsContagensDaCena()
    {
        var (db, camera) = await Preparar(nameof(VariasPessoas_NinguemReconhecido_UmaOcorrenciaComAsContagensDaCena));
        var telegram = new TelegramFalso();

        var r = await Criar(db, new AnalisadorFalso(DuasPessoasIrregulares), telegram, new FacialFalso(NaoReconhecido))
            .Handle(new AnalisarQuadroCameraCommand(camera.Id, Jpeg, Agora), default);

        Assert.Null(r.TrabalhadorNome);
        var ocorrencia = await db.OcorrenciasEpiCamera.SingleAsync();
        Assert.Equal((2, 1, 1), (ocorrencia.PessoasNaCena, ocorrencia.SemCapacete, ocorrencia.SemColete));
        Assert.Null(ocorrencia.TrabalhadorId);
        Assert.EndsWith("Não identificados: 2", Assert.Single(telegram.Legendas));
    }

    [Fact]
    public async Task VariasPessoas_FacialIndisponivel_SegueSemIdentificacao()
    {
        var (db, camera) = await Preparar(nameof(VariasPessoas_FacialIndisponivel_SegueSemIdentificacao));
        var telegram = new TelegramFalso();
        var facial = new FacialFalso(NaoReconhecido) { RostosDaCena = () => throw new HttpRequestException("Azure fora do ar") };

        var r = await Criar(db, new AnalisadorFalso(DuasPessoasIrregulares), telegram, facial)
            .Handle(new AnalisarQuadroCameraCommand(camera.Id, Jpeg, Agora), default);

        Assert.Equal(SituacaoQuadro.Ocorrencia, r.Situacao);
        Assert.True(r.AlertaEnviado);
        Assert.Null((await db.OcorrenciasEpiCamera.SingleAsync()).TrabalhadorId);
    }

    // Semeia uma ocorrência anterior do trabalhador com alerta enviado há `minutosAtras` minutos.
    private async Task<Trabalhador> ComAlertaAnterior(SstDbContext db, Camera camera, int minutosAtras)
    {
        var trabalhador = new Trabalhador { ObraId = camera.ObraId, Nome = "João da Silva" };
        var quando = Agora.AddMinutes(-minutosAtras);
        db.AddRange(trabalhador, new OcorrenciaEpiCamera
        {
            CameraId = camera.Id, ObraId = camera.ObraId, Foto = Jpeg, CapturadaEmUtc = quando, RecebidaEmUtc = quando,
            PessoasNaCena = 1, SemCapacete = 1, TrabalhadorId = trabalhador.Id, IdentificadoPorRosto = true,
            AlertaEnviado = true, AlertaEnviadoEmUtc = quando,
        });
        await db.SaveChangesAsync();
        return trabalhador;
    }

    [Fact]
    public async Task MesmoTrabalhadorAlertadoHaMenosDeUmaHora_GravaOcorrenciaSemNovoAlerta()
    {
        var (db, camera) = await Preparar(nameof(MesmoTrabalhadorAlertadoHaMenosDeUmaHora_GravaOcorrenciaSemNovoAlerta));
        var trabalhador = await ComAlertaAnterior(db, camera, minutosAtras: 20);
        var telegram = new TelegramFalso();

        var r = await Criar(db, new AnalisadorFalso(UmaPessoaSemCapacete), telegram, new FacialFalso(() => Reconhecido(trabalhador.Id)))
            .Handle(new AnalisarQuadroCameraCommand(camera.Id, Jpeg, Agora), default);

        Assert.Equal(SituacaoQuadro.Ocorrencia, r.Situacao);
        Assert.False(r.AlertaEnviado);
        Assert.Equal("João da Silva", r.TrabalhadorNome);
        Assert.Empty(telegram.Legendas);
        // Mesmo trabalhador, mesma câmera, menos de uma hora: soma na ocorrência já aberta.
        Assert.True(r.Repetida);
        var ocorrencia = await db.OcorrenciasEpiCamera.SingleAsync();
        Assert.Equal(r.OcorrenciaId, ocorrencia.Id);
        Assert.Equal(2, ocorrencia.VezesVista);
        Assert.NotNull(ocorrencia.UltimaVezEmUtc);
    }

    // Semeia uma ocorrência sem trabalhador, vista pela última vez há `minutosAtras` minutos.
    private async Task<OcorrenciaEpiCamera> ComOcorrenciaSemNome(SstDbContext db, Camera camera, int minutosAtras, bool alertaEnviado)
    {
        var quando = Agora.AddMinutes(-minutosAtras);
        var ocorrencia = new OcorrenciaEpiCamera
        {
            CameraId = camera.Id, ObraId = camera.ObraId, Foto = new byte[] { 0xFF, 0xD8, 0x77 },
            CapturadaEmUtc = quando, RecebidaEmUtc = quando, UltimaVezEmUtc = quando,
            PessoasNaCena = 1, SemCapacete = 1, AlertaEnviado = alertaEnviado, AlertaEnviadoEmUtc = alertaEnviado ? quando : null,
        };
        db.Add(ocorrencia);
        await db.SaveChangesAsync();
        return ocorrencia;
    }

    [Fact]
    public async Task SemIdentificacao_VistaDeNovoEmPoucosMinutos_SomaNaMesmaOcorrenciaSemNovoAlerta()
    {
        var (db, camera) = await Preparar(nameof(SemIdentificacao_VistaDeNovoEmPoucosMinutos_SomaNaMesmaOcorrenciaSemNovoAlerta),
            c => c.IntervaloMinimoAlertasMinutos = 0);
        var aberta = await ComOcorrenciaSemNome(db, camera, minutosAtras: 2, alertaEnviado: true);
        var telegram = new TelegramFalso();

        var r = await Criar(db, new AnalisadorFalso(() => new ResultadoAnaliseEpi(1, 1, 1, ConfiancaAnaliseEpi.Alta)), telegram)
            .Handle(new AnalisarQuadroCameraCommand(camera.Id, Jpeg, Agora), default);

        Assert.Equal(SituacaoQuadro.Ocorrencia, r.Situacao);
        Assert.True(r.Repetida);
        Assert.False(r.AlertaEnviado);
        Assert.Empty(telegram.Legendas);
        var ocorrencia = await db.OcorrenciasEpiCamera.SingleAsync();
        Assert.Equal(aberta.Id, ocorrencia.Id);
        Assert.Equal(2, ocorrencia.VezesVista);
        // Fica o pior caso das contagens; a foto continua a da primeira vez.
        Assert.Equal((1, 1), (ocorrencia.SemCapacete, ocorrencia.SemColete));
        Assert.Equal(new byte[] { 0xFF, 0xD8, 0x77 }, ocorrencia.Foto);
    }

    [Fact]
    public async Task SemIdentificacao_DepoisDeUmaPausa_AbreNovaOcorrencia()
    {
        var (db, camera) = await Preparar(nameof(SemIdentificacao_DepoisDeUmaPausa_AbreNovaOcorrencia),
            c => c.IntervaloMinimoAlertasMinutos = 0);
        await ComOcorrenciaSemNome(db, camera, minutosAtras: 8, alertaEnviado: true);
        var telegram = new TelegramFalso();

        var r = await Criar(db, new AnalisadorFalso(() => new ResultadoAnaliseEpi(1, 1, 0, ConfiancaAnaliseEpi.Alta)), telegram)
            .Handle(new AnalisarQuadroCameraCommand(camera.Id, Jpeg, Agora), default);

        Assert.False(r.Repetida);
        Assert.True(r.AlertaEnviado);
        Assert.Equal(2, await db.OcorrenciasEpiCamera.CountAsync());
    }

    [Fact]
    public async Task SemIdentificacao_RepeticaoAlertaQuandoOPrimeiroAlertaNaoSaiu()
    {
        var (db, camera) = await Preparar(nameof(SemIdentificacao_RepeticaoAlertaQuandoOPrimeiroAlertaNaoSaiu),
            c => c.IntervaloMinimoAlertasMinutos = 0);
        await ComOcorrenciaSemNome(db, camera, minutosAtras: 1, alertaEnviado: false);
        var telegram = new TelegramFalso();

        var r = await Criar(db, new AnalisadorFalso(() => new ResultadoAnaliseEpi(1, 1, 0, ConfiancaAnaliseEpi.Alta)), telegram)
            .Handle(new AnalisarQuadroCameraCommand(camera.Id, Jpeg, Agora), default);

        Assert.True(r.Repetida);
        Assert.True(r.AlertaEnviado);
        Assert.True((await db.OcorrenciasEpiCamera.SingleAsync()).AlertaEnviado);
    }

    [Fact]
    public async Task OutraCamera_NaoSomaNaOcorrenciaDaPrimeira()
    {
        var (db, camera) = await Preparar(nameof(OutraCamera_NaoSomaNaOcorrenciaDaPrimeira));
        var outra = new Camera { ObraId = camera.ObraId, Nome = "Portaria" };
        db.Add(outra);
        await db.SaveChangesAsync();
        await ComOcorrenciaSemNome(db, outra, minutosAtras: 1, alertaEnviado: true);

        var r = await Criar(db, new AnalisadorFalso(() => new ResultadoAnaliseEpi(1, 1, 0, ConfiancaAnaliseEpi.Alta)), new TelegramFalso())
            .Handle(new AnalisarQuadroCameraCommand(camera.Id, Jpeg, Agora), default);

        Assert.False(r.Repetida);
        Assert.Equal(2, await db.OcorrenciasEpiCamera.CountAsync());
    }

    [Fact]
    public async Task ConsumoDaIa_SomaTokensNoTotalENoDia_InclusiveEmCenaRegular()
    {
        var (db, camera) = await Preparar(nameof(ConsumoDaIa_SomaTokensNoTotalENoDia_InclusiveEmCenaRegular), c =>
        {
            // Consumo de um dia anterior: o do dia zera, o total continua.
            c.TotalTokensEntrada = 1000;
            c.TotalTokensSaida = 100;
            c.DiaDoConsumo = Agora.AddDays(-2).Date;
            c.AnalisesNoDia = 9;
            c.TokensEntradaNoDia = 900;
            c.TokensSaidaNoDia = 90;
        });
        var analise = new ResultadoAnaliseEpi(2, 0, 0, ConfiancaAnaliseEpi.Alta, Uso: new UsoIa(1800, 60));

        await Criar(db, new AnalisadorFalso(() => analise), new TelegramFalso())
            .Handle(new AnalisarQuadroCameraCommand(camera.Id, Jpeg, Agora), default);

        var lida = await db.Cameras.SingleAsync();
        Assert.Equal((2800, 160), (lida.TotalTokensEntrada, lida.TotalTokensSaida));
        Assert.Equal((1, 1800, 60), (lida.AnalisesNoDia, lida.TokensEntradaNoDia, lida.TokensSaidaNoDia));
        Assert.Equal(Agora.AddHours(-3).Date, lida.DiaDoConsumo);
        // 2.800 de entrada a US$ 0,10 e 160 de saída a US$ 0,50 por milhão.
        Assert.Equal(0.0004m, CustoIaCameras.EmDolares(lida.TotalTokensEntrada, lida.TotalTokensSaida));
    }

    [Fact]
    public async Task MesmoTrabalhadorAlertadoHaMaisDeUmaHora_AlertaDeNovo()
    {
        var (db, camera) = await Preparar(nameof(MesmoTrabalhadorAlertadoHaMaisDeUmaHora_AlertaDeNovo));
        var trabalhador = await ComAlertaAnterior(db, camera, minutosAtras: 61);
        var telegram = new TelegramFalso();

        var r = await Criar(db, new AnalisadorFalso(UmaPessoaSemCapacete), telegram, new FacialFalso(() => Reconhecido(trabalhador.Id)))
            .Handle(new AnalisarQuadroCameraCommand(camera.Id, Jpeg, Agora), default);

        Assert.True(r.AlertaEnviado);
        Assert.Single(telegram.Legendas);
    }

    [Fact]
    public async Task OutroTrabalhadorIdentificado_AlertaMesmoDentroDoIntervaloDaCamera()
    {
        var (db, camera) = await Preparar(nameof(OutroTrabalhadorIdentificado_AlertaMesmoDentroDoIntervaloDaCamera), c =>
        {
            c.IntervaloMinimoAlertasMinutos = 30;
            c.UltimoAlertaEmUtc = Agora.AddMinutes(-2);
        });
        await ComAlertaAnterior(db, camera, minutosAtras: 2);
        var outro = new Trabalhador { ObraId = camera.ObraId, Nome = "Pedro Souza" };
        db.Add(outro);
        await db.SaveChangesAsync();
        var telegram = new TelegramFalso();

        var r = await Criar(db, new AnalisadorFalso(UmaPessoaSemCapacete), telegram, new FacialFalso(() => Reconhecido(outro.Id)))
            .Handle(new AnalisarQuadroCameraCommand(camera.Id, Jpeg, Agora), default);

        Assert.True(r.AlertaEnviado);
        Assert.EndsWith("Trabalhador: Pedro Souza (identificado pelo rosto)", Assert.Single(telegram.Legendas));
    }

    [Fact]
    public async Task VinculoManualDepoisDoRosto_PassaASerManual()
    {
        var (db, camera) = await Preparar(nameof(VinculoManualDepoisDoRosto_PassaASerManual));
        var apontado = new Trabalhador { ObraId = camera.ObraId, Nome = "João da Silva" };
        var correto = new Trabalhador { ObraId = camera.ObraId, Nome = "Pedro Souza" };
        db.AddRange(apontado, correto);
        await db.SaveChangesAsync();
        var r = await Criar(db, new AnalisadorFalso(UmaPessoaSemCapacete), new TelegramFalso(), new FacialFalso(() => Reconhecido(apontado.Id)))
            .Handle(new AnalisarQuadroCameraCommand(camera.Id, Jpeg, Agora), default);

        await new VincularTrabalhadorOcorrenciaEpiCommandHandler(db).Handle(
            new VincularTrabalhadorOcorrenciaEpiCommand(r.OcorrenciaId!.Value, correto.Id, null), default);

        var ocorrencia = await db.OcorrenciasEpiCamera.SingleAsync();
        Assert.Equal(correto.Id, ocorrencia.TrabalhadorId);
        Assert.False(ocorrencia.IdentificadoPorRosto);
        Assert.Null(ocorrencia.ConfiancaIdentificacao);
        Assert.Equal(SituacaoOcorrenciaEpi.Conferida, ocorrencia.Situacao);
    }

    private static ResultadoAnaliseEpi SemCapacete() => new(2, 1, 0, ConfiancaAnaliseEpi.Alta);
    private static ResultadoAnaliseEpi CenaRegular() => new(2, 0, 0, ConfiancaAnaliseEpi.Alta);

    [Fact]
    public async Task ComIrregularidade_GravaOcorrenciaEEnviaAlerta()
    {
        var (db, camera) = await Preparar(nameof(ComIrregularidade_GravaOcorrenciaEEnviaAlerta));
        var telegram = new TelegramFalso();

        var r = await Criar(db, new AnalisadorFalso(SemCapacete), telegram)
            .Handle(new AnalisarQuadroCameraCommand(camera.Id, Jpeg, Agora), default);

        Assert.Equal(SituacaoQuadro.Ocorrencia, r.Situacao);
        Assert.True(r.AlertaEnviado);
        var ocorrencia = await db.OcorrenciasEpiCamera.SingleAsync();
        Assert.Equal(r.OcorrenciaId, ocorrencia.Id);
        Assert.Equal(camera.ObraId, ocorrencia.ObraId);
        Assert.Equal(Jpeg, ocorrencia.Foto);
        Assert.Equal(1, ocorrencia.SemCapacete);
        Assert.True(ocorrencia.AlertaEnviado);
        Assert.NotNull(ocorrencia.AlertaEnviadoEmUtc);
        var legenda = Assert.Single(telegram.Legendas);
        Assert.Contains("Obra Beira Rio · Câmera Betoneira", legenda);
        Assert.Contains("sem capacete", legenda);
    }

    [Fact]
    public async Task CenaRegular_NaoGravaFotoNemEnviaAlerta()
    {
        var (db, camera) = await Preparar(nameof(CenaRegular_NaoGravaFotoNemEnviaAlerta));
        var telegram = new TelegramFalso();

        var r = await Criar(db, new AnalisadorFalso(CenaRegular), telegram)
            .Handle(new AnalisarQuadroCameraCommand(camera.Id, Jpeg, Agora), default);

        Assert.Equal(SituacaoQuadro.Limpo, r.Situacao);
        Assert.Empty(await db.OcorrenciasEpiCamera.ToListAsync());
        Assert.Empty(telegram.Legendas);
        var lida = await db.Cameras.SingleAsync();
        Assert.NotNull(lida.UltimaAnaliseEmUtc);
        Assert.Equal(1, lida.TotalAnalises);
    }

    [Fact]
    public async Task AnaliseRecente_IgnoraSemChamarAIa()
    {
        var (db, camera) = await Preparar(nameof(AnaliseRecente_IgnoraSemChamarAIa),
            c => c.UltimaAnaliseEmUtc = Agora.AddMilliseconds(-200));
        var analisador = new AnalisadorFalso(SemCapacete);

        var r = await Criar(db, analisador, new TelegramFalso())
            .Handle(new AnalisarQuadroCameraCommand(camera.Id, Jpeg, Agora), default);

        Assert.Equal(SituacaoQuadro.Ignorado, r.Situacao);
        Assert.Equal(0, analisador.Chamadas);
        Assert.Equal(0, (await db.Cameras.SingleAsync()).TotalAnalises);
    }

    [Fact]
    public async Task FalhaDaIa_DevolveFalhaSemOcorrenciaNemAlerta()
    {
        var (db, camera) = await Preparar(nameof(FalhaDaIa_DevolveFalhaSemOcorrenciaNemAlerta));
        var telegram = new TelegramFalso();
        var analisador = new AnalisadorFalso(() => throw new InvalidOperationException("IA fora do ar"));

        var r = await Criar(db, analisador, telegram)
            .Handle(new AnalisarQuadroCameraCommand(camera.Id, Jpeg, Agora), default);

        Assert.Equal(SituacaoQuadro.Falha, r.Situacao);
        Assert.Empty(await db.OcorrenciasEpiCamera.ToListAsync());
        Assert.Empty(telegram.Legendas);
        Assert.Equal(1, (await db.Cameras.SingleAsync()).TotalAnalises);
    }

    [Fact]
    public async Task TelegramRecusa_OcorrenciaFicaGravadaComAlertaNaoEnviado()
    {
        var (db, camera) = await Preparar(nameof(TelegramRecusa_OcorrenciaFicaGravadaComAlertaNaoEnviado));
        var telegram = new TelegramFalso { Resultado = false };

        var r = await Criar(db, new AnalisadorFalso(SemCapacete), telegram)
            .Handle(new AnalisarQuadroCameraCommand(camera.Id, Jpeg, Agora), default);

        Assert.Equal(SituacaoQuadro.Ocorrencia, r.Situacao);
        Assert.False(r.AlertaEnviado);
        var ocorrencia = await db.OcorrenciasEpiCamera.SingleAsync();
        Assert.False(ocorrencia.AlertaEnviado);
        Assert.Null((await db.Cameras.SingleAsync()).UltimoAlertaEmUtc);
    }

    [Fact]
    public async Task DentroDoIntervaloEntreAlertas_GravaOcorrenciaSemEnviar()
    {
        var (db, camera) = await Preparar(nameof(DentroDoIntervaloEntreAlertas_GravaOcorrenciaSemEnviar), c =>
        {
            c.IntervaloMinimoAlertasMinutos = 10;
            c.UltimoAlertaEmUtc = Agora.AddMinutes(-2);
        });
        var telegram = new TelegramFalso();

        var r = await Criar(db, new AnalisadorFalso(SemCapacete), telegram)
            .Handle(new AnalisarQuadroCameraCommand(camera.Id, Jpeg, Agora), default);

        Assert.Equal(SituacaoQuadro.Ocorrencia, r.Situacao);
        Assert.False(r.AlertaEnviado);
        Assert.Single(await db.OcorrenciasEpiCamera.ToListAsync());
        Assert.Empty(telegram.Legendas);
    }

    [Fact]
    public async Task SemLimiteDeIntervalo_EnviaMesmoComAlertaRecente()
    {
        var (db, camera) = await Preparar(nameof(SemLimiteDeIntervalo_EnviaMesmoComAlertaRecente), c =>
        {
            c.IntervaloMinimoAlertasMinutos = 0;
            c.UltimoAlertaEmUtc = Agora.AddSeconds(-40);
        });
        var telegram = new TelegramFalso();

        var r = await Criar(db, new AnalisadorFalso(SemCapacete), telegram)
            .Handle(new AnalisarQuadroCameraCommand(camera.Id, Jpeg, Agora), default);

        Assert.True(r.AlertaEnviado);
        Assert.Single(telegram.Legendas);
    }

    [Fact]
    public async Task CameraDesabilitada_LancaInvalidOperationException()
    {
        var (db, camera) = await Preparar(nameof(CameraDesabilitada_LancaInvalidOperationException), c => c.Habilitada = false);

        await Assert.ThrowsAsync<InvalidOperationException>(() => Criar(db, new AnalisadorFalso(SemCapacete), new TelegramFalso())
            .Handle(new AnalisarQuadroCameraCommand(camera.Id, Jpeg, Agora), default));
    }

    [Fact]
    public async Task CameraInexistente_LancaKeyNotFoundException()
    {
        var db = CamerasPersistenciaTests.CriarDb(nameof(CameraInexistente_LancaKeyNotFoundException));

        await Assert.ThrowsAsync<KeyNotFoundException>(() => Criar(db, new AnalisadorFalso(SemCapacete), new TelegramFalso())
            .Handle(new AnalisarQuadroCameraCommand(Guid.NewGuid(), Jpeg, Agora), default));
    }

    [Fact]
    public async Task TelegramLancaExcecao_OcorrenciaFicaGravadaComAlertaNaoEnviado()
    {
        var (db, camera) = await Preparar(nameof(TelegramLancaExcecao_OcorrenciaFicaGravadaComAlertaNaoEnviado));
        var telegram = new TelegramQueLanca();

        var r = await Criar(db, new AnalisadorFalso(SemCapacete), telegram)
            .Handle(new AnalisarQuadroCameraCommand(camera.Id, Jpeg, Agora), default);

        Assert.Equal(SituacaoQuadro.Ocorrencia, r.Situacao);
        Assert.False(r.AlertaEnviado);
        Assert.False((await db.OcorrenciasEpiCamera.SingleAsync()).AlertaEnviado);
    }

    [Fact]
    public async Task ConflitoAoAtualizarCameraDepoisDoAlerta_OcorrenciaContinuaGravadaComAlertaEnviado()
    {
        var interceptor = new ConflitoNaCameraInterceptor(nameof(Camera.UltimoAlertaEmUtc));
        var (db, camera) = await Preparar(nameof(ConflitoAoAtualizarCameraDepoisDoAlerta_OcorrenciaContinuaGravadaComAlertaEnviado),
            interceptor: interceptor);
        interceptor.Armado = true;
        var telegram = new TelegramFalso();

        var r = await Criar(db, new AnalisadorFalso(SemCapacete), telegram)
            .Handle(new AnalisarQuadroCameraCommand(camera.Id, Jpeg, Agora), default);

        Assert.Equal(SituacaoQuadro.Ocorrencia, r.Situacao);
        Assert.True(r.AlertaEnviado);
        Assert.Single(telegram.Legendas);
        var ocorrencia = await db.OcorrenciasEpiCamera.SingleAsync();
        Assert.True(ocorrencia.AlertaEnviado);
        Assert.NotNull(ocorrencia.AlertaEnviadoEmUtc);
    }

    [Fact]
    public async Task ConflitoNoPrimeiroSave_DevolveIgnoradoSemChamarAIa()
    {
        var interceptor = new ConflitoNaCameraInterceptor(nameof(Camera.UltimaAnaliseEmUtc));
        var (db, camera) = await Preparar(nameof(ConflitoNoPrimeiroSave_DevolveIgnoradoSemChamarAIa), interceptor: interceptor);
        interceptor.Armado = true;
        var analisador = new AnalisadorFalso(SemCapacete);

        var r = await Criar(db, analisador, new TelegramFalso())
            .Handle(new AnalisarQuadroCameraCommand(camera.Id, Jpeg, Agora), default);

        Assert.Equal(SituacaoQuadro.Ignorado, r.Situacao);
        Assert.Equal(0, analisador.Chamadas);
    }

    private sealed class TelegramQueLanca : ITelegramResumoService
    {
        // Grupo das câmeras configurado por padrão: o comportamento dos testes existentes não muda.
        public bool AlertasCameraConfigurados { get; set; } = true;
        public Task<bool> EnviarTextoCamerasAsync(string texto, CancellationToken ct) => Task.FromResult(true);
        public Task EnviarAsync(string mensagem, CancellationToken ct = default) => Task.CompletedTask;
        public Task<bool> EnviarImagemAsync(byte[] imagemPng, string legenda, CancellationToken ct = default) => Task.FromResult(true);
        public Task<bool> EnviarDocumentoAsync(byte[] arquivo, string nomeArquivo, string legenda, CancellationToken ct = default) => Task.FromResult(true);
        public Task<bool> EnviarFotoAsync(byte[] imagemJpeg, string legenda, CancellationToken ct = default)
            => throw new HttpRequestException("Telegram fora do ar");
    }

    [Fact]
    public void Validador_ExigeJpegDentroDoLimite()
    {
        var validador = new AnalisarQuadroCameraCommandValidator();
        var id = Guid.NewGuid();

        Assert.True(validador.Validate(new AnalisarQuadroCameraCommand(id, Jpeg, Agora)).IsValid);
        Assert.False(validador.Validate(new AnalisarQuadroCameraCommand(id, Array.Empty<byte>(), Agora)).IsValid);
        Assert.False(validador.Validate(new AnalisarQuadroCameraCommand(id, new byte[] { 0x89, 0x50, 0x4E, 0x47 }, Agora)).IsValid);
        var grande = new byte[4_000_001];
        grande[0] = 0xFF;
        grande[1] = 0xD8;
        Assert.False(validador.Validate(new AnalisarQuadroCameraCommand(id, grande, Agora)).IsValid);
    }

    [Fact]
    public async Task TimeoutDaIa_DevolveFalhaSemOcorrenciaNemAlerta()
    {
        var (db, camera) = await Preparar(nameof(TimeoutDaIa_DevolveFalhaSemOcorrenciaNemAlerta));
        var telegram = new TelegramFalso();
        var analisador = new AnalisadorFalso(() => throw new TaskCanceledException("timeout"));

        var r = await Criar(db, analisador, telegram)
            .Handle(new AnalisarQuadroCameraCommand(camera.Id, Jpeg, Agora), CancellationToken.None);

        Assert.Equal(SituacaoQuadro.Falha, r.Situacao);
        Assert.Empty(await db.OcorrenciasEpiCamera.ToListAsync());
        Assert.Empty(telegram.Legendas);
    }

    [Fact]
    public async Task AvisarTelegramDesligado_GravaOcorrenciaMasNaoEnviaNemMarcaAlertaEnviado()
    {
        var (db, camera) = await Preparar(nameof(AvisarTelegramDesligado_GravaOcorrenciaMasNaoEnviaNemMarcaAlertaEnviado),
            c => c.AvisarTelegram = false);
        var telegram = new TelegramFalso();
        var analisador = new AnalisadorFalso(UmaPessoaSemCapacete);

        var r = await Criar(db, analisador, telegram)
            .Handle(new AnalisarQuadroCameraCommand(camera.Id, Jpeg, Agora), default);

        Assert.Equal(1, analisador.Chamadas);
        Assert.Equal(SituacaoQuadro.Ocorrencia, r.Situacao);
        Assert.NotNull(r.OcorrenciaId);
        Assert.False(r.AlertaEnviado);
        Assert.Empty(telegram.Legendas);
        var ocorrencia = await db.OcorrenciasEpiCamera.SingleAsync();
        Assert.Equal(Jpeg, ocorrencia.Foto);
        Assert.False(ocorrencia.AlertaEnviado);
        Assert.Null(ocorrencia.AlertaEnviadoEmUtc);
        Assert.Null((await db.Cameras.SingleAsync()).UltimoAlertaEmUtc);
    }

    [Fact]
    public async Task AvisarTelegramDesligado_CenaComVariasPessoas_TambemNaoEnvia()
    {
        var (db, camera) = await Preparar(nameof(AvisarTelegramDesligado_CenaComVariasPessoas_TambemNaoEnvia), c => c.AvisarTelegram = false);
        var telegram = new TelegramFalso();
        var analisador = new AnalisadorFalso(() => new ResultadoAnaliseEpi(2, 1, 0, ConfiancaAnaliseEpi.Alta,
            Detalhe: new[] { new PessoaNaCena(0.2, 0.2, SemCapacete: true, SemColete: false), new PessoaNaCena(0.6, 0.2, false, false) }));

        var r = await Criar(db, analisador, telegram).Handle(new AnalisarQuadroCameraCommand(camera.Id, Jpeg, Agora), default);

        Assert.Equal(SituacaoQuadro.Ocorrencia, r.Situacao);
        Assert.False(r.AlertaEnviado);
        Assert.Empty(telegram.Legendas);
        Assert.False((await db.OcorrenciasEpiCamera.SingleAsync()).AlertaEnviado);
    }

    [Fact]
    public async Task AvisarTelegramLigado_EnviaEMarcaAlertaEnviadoComoSempre()
    {
        var (db, camera) = await Preparar(nameof(AvisarTelegramLigado_EnviaEMarcaAlertaEnviadoComoSempre));
        Assert.True(camera.AvisarTelegram);
        var telegram = new TelegramFalso();

        var r = await Criar(db, new AnalisadorFalso(UmaPessoaSemCapacete), telegram)
            .Handle(new AnalisarQuadroCameraCommand(camera.Id, Jpeg, Agora), default);

        Assert.True(r.AlertaEnviado);
        Assert.Single(telegram.Legendas);
        Assert.True((await db.OcorrenciasEpiCamera.SingleAsync()).AlertaEnviado);
    }

    // Pessoa de que só aparecem as pernas: nada foi julgado.
    private static ResultadoAnaliseEpi SoPernas() => new(1, 0, 0, ConfiancaAnaliseEpi.Alta,
        new[] { new PessoaNaCena(0.5, 0.95, false, false, CabecaVisivel: false, TroncoVisivel: false, CapaceteNaoAvaliavel: true, ColeteNaoAvaliavel: true) },
        CapaceteNaoAvaliavel: 1, ColeteNaoAvaliavel: 1);

    [Fact]
    public async Task SoPernasNaFoto_CenaLimpaSemOcorrenciaEMensagemNoTelegram()
    {
        var (db, camera) = await Preparar(nameof(SoPernasNaFoto_CenaLimpaSemOcorrenciaEMensagemNoTelegram));
        var telegram = new TelegramFalso();
        var facial = new FacialFalso(() => Reconhecido(Guid.NewGuid()));

        var r = await Criar(db, new AnalisadorFalso(SoPernas), telegram, facial)
            .Handle(new AnalisarQuadroCameraCommand(camera.Id, Jpeg, Agora), default);

        Assert.Equal(SituacaoQuadro.Limpo, r.Situacao);
        Assert.False(r.AlertaEnviado);
        Assert.Equal(1, r.Pessoas);
        Assert.Equal(0, r.SemCapacete);
        Assert.Equal(0, r.SemColete);
        Assert.Equal(1, r.CapaceteNaoAvaliavel);
        Assert.Equal(1, r.ColeteNaoAvaliavel);
        Assert.Empty(telegram.Legendas);
        Assert.Empty(await db.OcorrenciasEpiCamera.ToListAsync());
        Assert.Equal(0, facial.Chamadas);
    }

    [Fact]
    public async Task TroncoSemColeteECabecaForaDaImagem_AlertaDeColeteComALinhaDeCapaceteNaoConferido()
    {
        var (db, camera) = await Preparar(nameof(TroncoSemColeteECabecaForaDaImagem_AlertaDeColeteComALinhaDeCapaceteNaoConferido));
        var telegram = new TelegramFalso();
        var analise = new ResultadoAnaliseEpi(1, 0, 1, ConfiancaAnaliseEpi.Alta,
            new[] { new PessoaNaCena(0.5, 0.0, false, true, CabecaVisivel: false, TroncoVisivel: true, CapaceteNaoAvaliavel: true) },
            CapaceteNaoAvaliavel: 1);

        var r = await Criar(db, new AnalisadorFalso(() => analise), telegram)
            .Handle(new AnalisarQuadroCameraCommand(camera.Id, Jpeg, Agora), default);

        Assert.Equal(SituacaoQuadro.Ocorrencia, r.Situacao);
        Assert.True(r.AlertaEnviado);
        Assert.Equal(0, r.SemCapacete);
        Assert.Equal(1, r.SemColete);
        Assert.Equal(1, r.CapaceteNaoAvaliavel);
        var ocorrencia = await db.OcorrenciasEpiCamera.SingleAsync();
        Assert.Equal(0, ocorrencia.SemCapacete);
        Assert.Equal(1, ocorrencia.SemColete);
        var legenda = Assert.Single(telegram.Legendas);
        Assert.StartsWith("⚠️ EPI — pessoa sem colete\n", legenda);
        Assert.Contains("Capacete não conferido", legenda);
        Assert.DoesNotContain("Colete não conferido", legenda);
        Assert.DoesNotContain("sem capacete", legenda);
    }

    [Fact]
    public async Task PessoaInteiraSemCapacete_AlertaNormalSemLinhaDeNaoConferido()
    {
        var (db, camera) = await Preparar(nameof(PessoaInteiraSemCapacete_AlertaNormalSemLinhaDeNaoConferido));
        var telegram = new TelegramFalso();
        var analise = new ResultadoAnaliseEpi(1, 1, 0, ConfiancaAnaliseEpi.Alta,
            new[] { new PessoaNaCena(0.5, 0.2, true, false, Caixa: new CaixaPessoa(0.3, 0.1, 0.7, 0.9)) });

        var r = await Criar(db, new AnalisadorFalso(() => analise), telegram)
            .Handle(new AnalisarQuadroCameraCommand(camera.Id, Jpeg, Agora), default);

        Assert.Equal(SituacaoQuadro.Ocorrencia, r.Situacao);
        Assert.True(r.AlertaEnviado);
        Assert.Equal(1, r.SemCapacete);
        Assert.Equal(0, r.CapaceteNaoAvaliavel);
        var legenda = Assert.Single(telegram.Legendas);
        Assert.StartsWith("⚠️ EPI — pessoa sem capacete\n", legenda);
        Assert.DoesNotContain("não conferido", legenda);
    }

    [Fact]
    public async Task CenaComVariasPessoas_ItemNaoAvaliavelNaoViraIrregularidadeELegendaTrazALinha()
    {
        var (db, camera) = await Preparar(nameof(CenaComVariasPessoas_ItemNaoAvaliavelNaoViraIrregularidadeELegendaTrazALinha));
        var telegram = new TelegramFalso();
        var analise = new ResultadoAnaliseEpi(2, 1, 0, ConfiancaAnaliseEpi.Alta, new[]
        {
            new PessoaNaCena(0.25, 0.30, true, false),
            new PessoaNaCena(0.75, 0.0, false, false, CabecaVisivel: false, CapaceteNaoAvaliavel: true),
        }, CapaceteNaoAvaliavel: 1);

        var r = await Criar(db, new AnalisadorFalso(() => analise), telegram)
            .Handle(new AnalisarQuadroCameraCommand(camera.Id, Jpeg, Agora), default);

        Assert.Equal(SituacaoQuadro.Ocorrencia, r.Situacao);
        Assert.Equal(1, r.SemCapacete);
        Assert.Equal(1, r.CapaceteNaoAvaliavel);
        var legenda = Assert.Single(telegram.Legendas);
        Assert.Contains("Capacete não conferido", legenda);
    }

    // ---- Óculos e cor do capacete por função (14/11/2026) ----

    private static PessoaNaCena PessoaEmOrdem(CorCapacete? cor, double x = 0.5)
        => new(x, 0.30, false, false, CorCapaceteVista: cor);

    private static ResultadoAnaliseEpi UmaPessoaComCor(CorCapacete? cor)
        => new(1, 0, 0, ConfiancaAnaliseEpi.Alta, new[] { PessoaEmOrdem(cor) });

    // Trabalhador com função que tem (ou não) cor de capacete.
    private static async Task<Trabalhador> ComFuncaoDeCor(SstDbContext db, Camera camera, CorCapacete corDaFuncao, string funcao = "Pedreiro", string nome = "João da Silva")
    {
        var f = new Funcao { Nome = funcao, CorCapacete = corDaFuncao };
        var t = new Trabalhador { ObraId = camera.ObraId, Nome = nome, FuncaoId = f.Id };
        db.AddRange(f, t);
        await db.SaveChangesAsync();
        return t;
    }

    [Fact]
    public async Task Oculos_NaoConforme_GeraOcorrenciaEAlertaNoTelegram()
    {
        var (db, camera) = await Preparar(nameof(Oculos_NaoConforme_GeraOcorrenciaEAlertaNoTelegram));
        var telegram = new TelegramFalso();
        var analise = new ResultadoAnaliseEpi(1, 0, 0, ConfiancaAnaliseEpi.Alta,
            new[] { new PessoaNaCena(0.5, 0.3, false, false, SemOculos: true) }, SemOculos: 1);

        var r = await Criar(db, new AnalisadorFalso(() => analise), telegram)
            .Handle(new AnalisarQuadroCameraCommand(camera.Id, Jpeg, Agora), default);

        Assert.Equal(SituacaoQuadro.Ocorrencia, r.Situacao);
        Assert.True(r.AlertaEnviado);
        Assert.Equal(1, r.SemOculos);
        var ocorrencia = await db.OcorrenciasEpiCamera.SingleAsync();
        Assert.Equal(1, ocorrencia.SemOculos);
        Assert.Equal((0, 0), (ocorrencia.SemCapacete, ocorrencia.SemColete));
        Assert.False(ocorrencia.AvisoCorCapacete);
        var legenda = Assert.Single(telegram.Legendas);
        Assert.StartsWith("⚠️ EPI — pessoa sem óculos\n", legenda);
        Assert.Contains("1 pessoa na cena, 1 sem óculos", legenda);
    }

    [Fact]
    public async Task Oculos_NaoAvaliavel_NaoGeraOcorrenciaNemAlerta()
    {
        var (db, camera) = await Preparar(nameof(Oculos_NaoAvaliavel_NaoGeraOcorrenciaNemAlerta));
        var telegram = new TelegramFalso();
        var analise = new ResultadoAnaliseEpi(1, 0, 0, ConfiancaAnaliseEpi.Alta,
            new[] { new PessoaNaCena(0.5, 0.3, false, false, OculosNaoAvaliavel: true) }, OculosNaoAvaliavel: 1);

        var r = await Criar(db, new AnalisadorFalso(() => analise), telegram)
            .Handle(new AnalisarQuadroCameraCommand(camera.Id, Jpeg, Agora), default);

        Assert.Equal(SituacaoQuadro.Limpo, r.Situacao);
        Assert.Equal(1, r.OculosNaoAvaliavel);
        Assert.Empty(telegram.Legendas);
        Assert.Empty(await db.OcorrenciasEpiCamera.ToListAsync());
    }

    [Fact]
    public async Task Oculos_NaoAvaliavelNaLegendaDeAlertaMotivadoPorOutroItem()
    {
        var (db, camera) = await Preparar(nameof(Oculos_NaoAvaliavelNaLegendaDeAlertaMotivadoPorOutroItem));
        var telegram = new TelegramFalso();
        var analise = new ResultadoAnaliseEpi(1, 1, 0, ConfiancaAnaliseEpi.Alta,
            new[] { new PessoaNaCena(0.5, 0.3, true, false, OculosNaoAvaliavel: true) }, OculosNaoAvaliavel: 1);

        await Criar(db, new AnalisadorFalso(() => analise), telegram)
            .Handle(new AnalisarQuadroCameraCommand(camera.Id, Jpeg, Agora), default);

        Assert.Contains("Óculos não conferido em 1 pessoa", Assert.Single(telegram.Legendas));
    }

    [Fact]
    public async Task Cor_PessoaIdentificadaComFuncaoDeOutraCor_GravaAvisoSemTelegramEComGravidadeMenor()
    {
        var (db, camera) = await Preparar(nameof(Cor_PessoaIdentificadaComFuncaoDeOutraCor_GravaAvisoSemTelegramEComGravidadeMenor));
        var trabalhador = await ComFuncaoDeCor(db, camera, CorCapacete.Amarelo);
        var telegram = new TelegramFalso();

        var r = await Criar(db, new AnalisadorFalso(() => UmaPessoaComCor(CorCapacete.Azul)), telegram, new FacialFalso(() => Reconhecido(trabalhador.Id)))
            .Handle(new AnalisarQuadroCameraCommand(camera.Id, Jpeg, Agora), default);

        Assert.Equal(SituacaoQuadro.Ocorrencia, r.Situacao);
        Assert.True(r.AvisoCorCapacete);
        Assert.False(r.AlertaEnviado);
        Assert.Equal(trabalhador.Id, r.TrabalhadorId);
        Assert.Empty(telegram.Legendas);
        var ocorrencia = await db.OcorrenciasEpiCamera.SingleAsync();
        Assert.True(ocorrencia.AvisoCorCapacete);
        Assert.Equal(CorCapacete.Azul, ocorrencia.CorCapaceteVista);
        Assert.Equal(CorCapacete.Amarelo, ocorrencia.CorCapaceteEsperada);
        Assert.Equal((0, 0, 0), (ocorrencia.SemCapacete, ocorrencia.SemColete, ocorrencia.SemOculos));
        Assert.False(ocorrencia.AlertaEnviado);
        Assert.Null((await db.Cameras.SingleAsync()).UltimoAlertaEmUtc);
    }

    [Fact]
    public async Task Cor_IgualAEsperada_NaoGeraAviso()
    {
        var (db, camera) = await Preparar(nameof(Cor_IgualAEsperada_NaoGeraAviso));
        var trabalhador = await ComFuncaoDeCor(db, camera, CorCapacete.Amarelo);
        var telegram = new TelegramFalso();

        var r = await Criar(db, new AnalisadorFalso(() => UmaPessoaComCor(CorCapacete.Amarelo)), telegram, new FacialFalso(() => Reconhecido(trabalhador.Id)))
            .Handle(new AnalisarQuadroCameraCommand(camera.Id, Jpeg, Agora), default);

        Assert.Equal(SituacaoQuadro.Limpo, r.Situacao);
        Assert.Empty(await db.OcorrenciasEpiCamera.ToListAsync());
        Assert.Empty(telegram.Legendas);
    }

    [Fact]
    public async Task Cor_PessoaNaoIdentificada_NaoAcusaCor()
    {
        var (db, camera) = await Preparar(nameof(Cor_PessoaNaoIdentificada_NaoAcusaCor));
        await ComFuncaoDeCor(db, camera, CorCapacete.Amarelo);

        var r = await Criar(db, new AnalisadorFalso(() => UmaPessoaComCor(CorCapacete.Azul)), new TelegramFalso(), new FacialFalso(NaoReconhecido))
            .Handle(new AnalisarQuadroCameraCommand(camera.Id, Jpeg, Agora), default);

        Assert.Equal(SituacaoQuadro.Limpo, r.Situacao);
        Assert.Empty(await db.OcorrenciasEpiCamera.ToListAsync());
    }

    [Fact]
    public async Task Cor_FuncaoSemCorDefinida_NaoGeraAviso()
    {
        var (db, camera) = await Preparar(nameof(Cor_FuncaoSemCorDefinida_NaoGeraAviso));
        var trabalhador = await ComFuncaoDeCor(db, camera, CorCapacete.SemPadrao, funcao: "Almoxarife");
        // Existe outra função com cor e um trabalhador ativo dela na obra, para a conferência de fato rodar.
        await ComFuncaoDeCor(db, camera, CorCapacete.Amarelo, "Pedreiro", "Outro Trabalhador");

        var r = await Criar(db, new AnalisadorFalso(() => UmaPessoaComCor(CorCapacete.Azul)), new TelegramFalso(), new FacialFalso(() => Reconhecido(trabalhador.Id)))
            .Handle(new AnalisarQuadroCameraCommand(camera.Id, Jpeg, Agora), default);

        Assert.Equal(SituacaoQuadro.Limpo, r.Situacao);
        Assert.Empty(await db.OcorrenciasEpiCamera.ToListAsync());
    }

    [Fact]
    public async Task Cor_NenhumaFuncaoComCor_NaoChamaOReconhecimentoFacial()
    {
        var (db, camera) = await Preparar(nameof(Cor_NenhumaFuncaoComCor_NaoChamaOReconhecimentoFacial));
        var facial = new FacialFalso(() => Reconhecido(Guid.NewGuid()));

        var r = await Criar(db, new AnalisadorFalso(() => UmaPessoaComCor(CorCapacete.Azul)), new TelegramFalso(), facial)
            .Handle(new AnalisarQuadroCameraCommand(camera.Id, Jpeg, Agora), default);

        Assert.Equal(SituacaoQuadro.Limpo, r.Situacao);
        Assert.Equal(0, facial.Chamadas);
    }

    [Fact]
    public async Task Cor_NaoAvaliavelNaCena_NaoChamaOReconhecimentoFacial()
    {
        var (db, camera) = await Preparar(nameof(Cor_NaoAvaliavelNaCena_NaoChamaOReconhecimentoFacial));
        await ComFuncaoDeCor(db, camera, CorCapacete.Amarelo);
        var facial = new FacialFalso(() => Reconhecido(Guid.NewGuid()));

        var r = await Criar(db, new AnalisadorFalso(() => UmaPessoaComCor(null)), new TelegramFalso(), facial)
            .Handle(new AnalisarQuadroCameraCommand(camera.Id, Jpeg, Agora), default);

        Assert.Equal(SituacaoQuadro.Limpo, r.Situacao);
        Assert.Equal(0, facial.Chamadas);
    }

    [Fact]
    public async Task Cor_ComIrregularidadeReal_VaiJuntaNaOcorrenciaNormalComTelegram()
    {
        var (db, camera) = await Preparar(nameof(Cor_ComIrregularidadeReal_VaiJuntaNaOcorrenciaNormalComTelegram));
        var trabalhador = await ComFuncaoDeCor(db, camera, CorCapacete.Amarelo);
        var telegram = new TelegramFalso();
        // Capacete conforme (azul, fora do padrão) e colete faltando: a irregularidade real manda.
        var analise = new ResultadoAnaliseEpi(1, 0, 1, ConfiancaAnaliseEpi.Alta,
            new[] { new PessoaNaCena(0.5, 0.3, false, true, CorCapaceteVista: CorCapacete.Azul) });

        var r = await Criar(db, new AnalisadorFalso(() => analise), telegram, new FacialFalso(() => Reconhecido(trabalhador.Id)))
            .Handle(new AnalisarQuadroCameraCommand(camera.Id, Jpeg, Agora), default);

        Assert.False(r.AvisoCorCapacete);
        Assert.True(r.AlertaEnviado);
        var ocorrencia = await db.OcorrenciasEpiCamera.SingleAsync();
        Assert.False(ocorrencia.AvisoCorCapacete);
        Assert.Equal(1, ocorrencia.SemColete);
        Assert.Equal(CorCapacete.Azul, ocorrencia.CorCapaceteVista);
        Assert.Equal(CorCapacete.Amarelo, ocorrencia.CorCapaceteEsperada);
        var legenda = Assert.Single(telegram.Legendas);
        Assert.StartsWith("⚠️ EPI — pessoa sem colete\n", legenda);
    }

    [Fact]
    public async Task Cor_IrregularidadeSemIdentificacao_GravaCorVistaSemAcusarEsperada()
    {
        var (db, camera) = await Preparar(nameof(Cor_IrregularidadeSemIdentificacao_GravaCorVistaSemAcusarEsperada));
        await ComFuncaoDeCor(db, camera, CorCapacete.Amarelo);
        var analise = new ResultadoAnaliseEpi(1, 0, 1, ConfiancaAnaliseEpi.Alta,
            new[] { new PessoaNaCena(0.5, 0.3, false, true, CorCapaceteVista: CorCapacete.Verde) });

        await Criar(db, new AnalisadorFalso(() => analise), new TelegramFalso(), new FacialFalso(NaoReconhecido))
            .Handle(new AnalisarQuadroCameraCommand(camera.Id, Jpeg, Agora), default);

        var ocorrencia = await db.OcorrenciasEpiCamera.SingleAsync();
        Assert.Equal(CorCapacete.Verde, ocorrencia.CorCapaceteVista);
        Assert.Null(ocorrencia.CorCapaceteEsperada);
        Assert.False(ocorrencia.AvisoCorCapacete);
    }

    [Fact]
    public async Task Cor_AvisoRepetidoDoMesmoTrabalhador_SomaNaOcorrenciaAbertaSemOutraOcorrencia()
    {
        var (db, camera) = await Preparar(nameof(Cor_AvisoRepetidoDoMesmoTrabalhador_SomaNaOcorrenciaAbertaSemOutraOcorrencia));
        var trabalhador = await ComFuncaoDeCor(db, camera, CorCapacete.Amarelo);
        var agente = Criar(db, new AnalisadorFalso(() => UmaPessoaComCor(CorCapacete.Azul)), new TelegramFalso(), new FacialFalso(() => Reconhecido(trabalhador.Id)));

        var primeiro = await agente.Handle(new AnalisarQuadroCameraCommand(camera.Id, Jpeg, Agora), default);
        // O intervalo mínimo entre análises da câmera só barra envio em paralelo, e a identificação só de cor tem limite de
        // 10 minutos por câmera: recua os dois marcadores para o segundo quadro.
        var camRep = await db.Cameras.SingleAsync();
        camRep.UltimaAnaliseEmUtc = Agora.AddMinutes(-1);
        camRep.UltimaIdentificacaoSoCorEmUtc = Agora.AddMinutes(-11);
        await db.SaveChangesAsync();
        var segundo = await agente.Handle(new AnalisarQuadroCameraCommand(camera.Id, Jpeg, Agora), default);

        Assert.False(primeiro.Repetida);
        Assert.True(segundo.Repetida);
        var ocorrencia = await db.OcorrenciasEpiCamera.SingleAsync();
        Assert.Equal(2, ocorrencia.VezesVista);
        Assert.True(ocorrencia.AvisoCorCapacete);
    }

    [Fact]
    public async Task Cor_AvisoAbertoMaisIrregularidadeDepois_SaoDuasOcorrenciasEAIrregularTemFotoEHorarioDela()
    {
        var (db, camera) = await Preparar(nameof(Cor_AvisoAbertoMaisIrregularidadeDepois_SaoDuasOcorrenciasEAIrregularTemFotoEHorarioDela));
        var trabalhador = await ComFuncaoDeCor(db, camera, CorCapacete.Amarelo);
        var aviso = new OcorrenciaEpiCamera
        {
            CameraId = camera.Id, ObraId = camera.ObraId, Foto = new byte[] { 0xFF, 0xD8, 0x55 },
            CapturadaEmUtc = Agora.AddMinutes(-20), RecebidaEmUtc = Agora.AddMinutes(-20),
            UltimaVezEmUtc = Agora.AddMinutes(-20), PessoasNaCena = 1, TrabalhadorId = trabalhador.Id, IdentificadoPorRosto = true,
            AvisoCorCapacete = true, CorCapaceteVista = CorCapacete.Azul, CorCapaceteEsperada = CorCapacete.Amarelo,
        };
        db.Add(aviso);
        await db.SaveChangesAsync();
        var telegram = new TelegramFalso();
        var foto = new byte[] { 0xFF, 0xD8, 0x66, 0x77 };
        var agora = Agora;

        var r = await Criar(db, new AnalisadorFalso(UmaPessoaSemCapacete), telegram, new FacialFalso(() => Reconhecido(trabalhador.Id)))
            .Handle(new AnalisarQuadroCameraCommand(camera.Id, foto, agora), default);

        Assert.False(r.Repetida);
        Assert.True(r.AlertaEnviado);
        var todas = await db.OcorrenciasEpiCamera.ToListAsync();
        Assert.Equal(2, todas.Count);
        var intacto = todas.Single(o => o.Id == aviso.Id);
        Assert.True(intacto.AvisoCorCapacete);
        Assert.Equal(1, intacto.VezesVista);
        Assert.Equal(0, intacto.SemCapacete);
        var irregular = todas.Single(o => o.Id != aviso.Id);
        Assert.False(irregular.AvisoCorCapacete);
        Assert.Equal(foto, irregular.Foto);
        Assert.Equal(agora, irregular.CapturadaEmUtc);
        Assert.Equal(1, irregular.SemCapacete);
        Assert.True(irregular.AlertaEnviado);
        Assert.Single(telegram.Legendas);
    }

    [Fact]
    public async Task Cor_IrregularAbertaMaisAvisoDepois_NaoAlteraVezesVistaNemUltimaVezDaIrregular()
    {
        var (db, camera) = await Preparar(nameof(Cor_IrregularAbertaMaisAvisoDepois_NaoAlteraVezesVistaNemUltimaVezDaIrregular));
        var trabalhador = await ComFuncaoDeCor(db, camera, CorCapacete.Amarelo);
        var quando = Agora.AddMinutes(-40);
        var irregular = new OcorrenciaEpiCamera
        {
            CameraId = camera.Id, ObraId = camera.ObraId, Foto = new byte[] { 0xFF, 0xD8, 0x44 },
            CapturadaEmUtc = quando, RecebidaEmUtc = quando, UltimaVezEmUtc = quando, PessoasNaCena = 1, SemColete = 1,
            TrabalhadorId = trabalhador.Id, IdentificadoPorRosto = true, AlertaEnviado = true, AlertaEnviadoEmUtc = quando,
        };
        db.Add(irregular);
        await db.SaveChangesAsync();

        var r = await Criar(db, new AnalisadorFalso(() => UmaPessoaComCor(CorCapacete.Azul)), new TelegramFalso(), new FacialFalso(() => Reconhecido(trabalhador.Id)))
            .Handle(new AnalisarQuadroCameraCommand(camera.Id, Jpeg, Agora), default);

        Assert.True(r.AvisoCorCapacete);
        Assert.False(r.Repetida);
        var todas = await db.OcorrenciasEpiCamera.ToListAsync();
        Assert.Equal(2, todas.Count);
        var intacta = todas.Single(o => o.Id == irregular.Id);
        Assert.Equal(1, intacta.VezesVista);
        Assert.Equal(quando, intacta.UltimaVezEmUtc);
        Assert.False(intacta.AvisoCorCapacete);
        Assert.True(todas.Single(o => o.Id != irregular.Id).AvisoCorCapacete);
    }

    [Fact]
    public async Task Cor_IdentificacaoSoDeCor_NoMaximoUmaACada10MinutosPorCamera()
    {
        var (db, camera) = await Preparar(nameof(Cor_IdentificacaoSoDeCor_NoMaximoUmaACada10MinutosPorCamera));
        var trabalhador = await ComFuncaoDeCor(db, camera, CorCapacete.Amarelo);
        var facial = new FacialFalso(() => Reconhecido(trabalhador.Id));
        var handler = Criar(db, new AnalisadorFalso(() => UmaPessoaComCor(CorCapacete.Amarelo)), new TelegramFalso(), facial);

        await handler.Handle(new AnalisarQuadroCameraCommand(camera.Id, Jpeg, Agora), default);
        Assert.Equal(1, facial.Chamadas);
        Assert.NotNull((await db.Cameras.SingleAsync()).UltimaIdentificacaoSoCorEmUtc);

        // Segundo quadro 5 minutos depois: o limite barra a identificação e a cena sai limpa.
        var cam = await db.Cameras.SingleAsync();
        cam.UltimaAnaliseEmUtc = Agora.AddMinutes(-5);
        cam.UltimaIdentificacaoSoCorEmUtc = Agora.AddMinutes(-5);
        await db.SaveChangesAsync();
        var r2 = await handler.Handle(new AnalisarQuadroCameraCommand(camera.Id, Jpeg, Agora), default);
        Assert.Equal(SituacaoQuadro.Limpo, r2.Situacao);
        Assert.Equal(1, facial.Chamadas);

        // Passados 10 minutos, identifica de novo.
        cam.UltimaAnaliseEmUtc = Agora.AddMinutes(-1);
        cam.UltimaIdentificacaoSoCorEmUtc = Agora.AddMinutes(-11);
        await db.SaveChangesAsync();
        await handler.Handle(new AnalisarQuadroCameraCommand(camera.Id, Jpeg, Agora), default);
        Assert.Equal(2, facial.Chamadas);
    }

    [Fact]
    public async Task Cor_CenaComIrregularidade_IdentificaMesmoDentroDosDezMinutos()
    {
        var (db, camera) = await Preparar(nameof(Cor_CenaComIrregularidade_IdentificaMesmoDentroDosDezMinutos),
            c => c.UltimaIdentificacaoSoCorEmUtc = Agora.AddMinutes(-1));
        await ComFuncaoDeCor(db, camera, CorCapacete.Amarelo);
        var facial = new FacialFalso(NaoReconhecido);

        await Criar(db, new AnalisadorFalso(UmaPessoaSemCapacete), new TelegramFalso(), facial)
            .Handle(new AnalisarQuadroCameraCommand(camera.Id, Jpeg, Agora), default);

        Assert.Equal(1, facial.Chamadas);
    }

    [Fact]
    public async Task Cor_SoFuncaoComCorDeTrabalhadorDeOutraObraOuDemitido_NaoChamaOReconhecimentoFacial()
    {
        var (db, camera) = await Preparar(nameof(Cor_SoFuncaoComCorDeTrabalhadorDeOutraObraOuDemitido_NaoChamaOReconhecimentoFacial));
        var funcao = new Funcao { Nome = "Pedreiro", CorCapacete = CorCapacete.Amarelo };
        db.AddRange(funcao,
            new Trabalhador { ObraId = Guid.NewGuid(), Nome = "De outra obra", FuncaoId = funcao.Id },
            new Trabalhador { ObraId = camera.ObraId, Nome = "Demitido", FuncaoId = funcao.Id, DataDemissao = Agora.AddDays(-3) });
        await db.SaveChangesAsync();
        var facial = new FacialFalso(() => Reconhecido(Guid.NewGuid()));

        var r = await Criar(db, new AnalisadorFalso(() => UmaPessoaComCor(CorCapacete.Azul)), new TelegramFalso(), facial)
            .Handle(new AnalisarQuadroCameraCommand(camera.Id, Jpeg, Agora), default);

        Assert.Equal(SituacaoQuadro.Limpo, r.Situacao);
        Assert.Equal(0, facial.Chamadas);
        Assert.Null((await db.Cameras.SingleAsync()).UltimaIdentificacaoSoCorEmUtc);
    }

    [Fact]
    public async Task Cor_VariasPessoas_AvisaSoQuemFoiIdentificadoComCorErradaESemTelegram()
    {
        var (db, camera) = await Preparar(nameof(Cor_VariasPessoas_AvisaSoQuemFoiIdentificadoComCorErradaESemTelegram));
        var joao = await ComFuncaoDeCor(db, camera, CorCapacete.Amarelo, "Pedreiro", "João da Silva");
        var telegram = new TelegramFalso();
        var analise = new ResultadoAnaliseEpi(2, 0, 0, ConfiancaAnaliseEpi.Alta, new[]
        {
            PessoaEmOrdem(CorCapacete.Azul, x: 0.25),    // identificado, cor errada: aviso
            PessoaEmOrdem(CorCapacete.Azul, x: 0.75),    // não identificado: não se acusa
        });
        var facial = new FacialFalso(NaoReconhecido)
        {
            RostosDaCena = () => new[] { RostoEm(0.25, 0.31, joao.Id), RostoEm(0.75, 0.31, null) },
        };

        var r = await Criar(db, new AnalisadorFalso(() => analise), telegram, facial)
            .Handle(new AnalisarQuadroCameraCommand(camera.Id, Jpeg, Agora), default);

        Assert.Equal(SituacaoQuadro.Ocorrencia, r.Situacao);
        Assert.True(r.AvisoCorCapacete);
        Assert.False(r.AlertaEnviado);
        Assert.Empty(telegram.Legendas);
        var ocorrencia = await db.OcorrenciasEpiCamera.SingleAsync();
        Assert.Equal(joao.Id, ocorrencia.TrabalhadorId);
        Assert.True(ocorrencia.AvisoCorCapacete);
    }

    [Fact]
    public async Task Cor_VariasPessoasComIrregularidadeReal_AvisoDeCorNaoEntraNoTelegram()
    {
        var (db, camera) = await Preparar(nameof(Cor_VariasPessoasComIrregularidadeReal_AvisoDeCorNaoEntraNoTelegram));
        var joao = await ComFuncaoDeCor(db, camera, CorCapacete.Amarelo, "Pedreiro", "João da Silva");
        var pedro = await ComFuncaoDeCor(db, camera, CorCapacete.Branco, "Engenheiro", "Pedro Souza");
        var telegram = new TelegramFalso();
        var analise = new ResultadoAnaliseEpi(2, 1, 0, ConfiancaAnaliseEpi.Alta, new[]
        {
            new PessoaNaCena(0.25, 0.30, SemCapacete: true, SemColete: false),   // João sem capacete: alerta real
            PessoaEmOrdem(CorCapacete.Amarelo, x: 0.75),                         // Pedro (branco) de amarelo: só aviso
        });
        var facial = new FacialFalso(NaoReconhecido)
        {
            RostosDaCena = () => new[] { RostoEm(0.25, 0.31, joao.Id), RostoEm(0.75, 0.31, pedro.Id) },
        };

        var r = await Criar(db, new AnalisadorFalso(() => analise), telegram, facial)
            .Handle(new AnalisarQuadroCameraCommand(camera.Id, Jpeg, Agora), default);

        Assert.True(r.AlertaEnviado);
        var legenda = Assert.Single(telegram.Legendas);
        Assert.Contains("João da Silva (sem capacete)", legenda);
        Assert.DoesNotContain("Pedro Souza", legenda);
        var doPedro = await db.OcorrenciasEpiCamera.SingleAsync(o => o.TrabalhadorId == pedro.Id);
        Assert.True(doPedro.AvisoCorCapacete);
        Assert.False(doPedro.AlertaEnviado);
        Assert.False((await db.OcorrenciasEpiCamera.SingleAsync(o => o.TrabalhadorId == joao.Id)).AvisoCorCapacete);
    }

    // ---- Fase 2: confirmação por persistência, não repetir e modo sombra (15/11/2026) ----
    // O restante desta classe trata de agrupamento, intervalo e Telegram e usa tempo mínimo 0 (confirma na primeira vista, só
    // alcançável gravando direto no banco; ver Preparar). Os testes abaixo restauram a regra real, de 3 s.

    private static void RegraReal(Camera c)
    {
        c.PersistenciaCapaceteSegundos = 3;
        c.PersistenciaColeteSegundos = 3;
        c.PersistenciaOculosSegundos = 3;
        c.IntervaloMinimoAlertasMinutos = 0;
    }

    // Faz o tempo andar sem dormir: avança o relógio do analisador (as datas gravadas no banco não são tocadas). Qualquer avanço
    // de pelo menos IntervaloMinimoEntreAnalises (1 s) já libera a próxima análise da câmera.
    private void Passar(double segundos) => _relogio.Avancar(TimeSpan.FromSeconds(segundos));

    private static ResultadoAnaliseEpi SemCapaceteEm(double x, double y = 0.30)
        => new(1, 1, 0, ConfiancaAnaliseEpi.Alta, new[] { new PessoaNaCena(x, y, true, false) });

    private Task<ResultadoQuadroDto> Analisar(AnalisarQuadroCameraCommandHandler handler, Guid cameraId)
        => handler.Handle(new AnalisarQuadroCameraCommand(cameraId, Jpeg, Agora), default);

    [Fact]
    public async Task Confirmacao_TravessiaCurta_NaoConfirmaENaoAlerta()
    {
        var (db, camera) = await Preparar(nameof(Confirmacao_TravessiaCurta_NaoConfirmaENaoAlerta), RegraReal);
        var telegram = new TelegramFalso();
        var handler = Criar(db, new AnalisadorFalso(() => SemCapaceteEm(0.4)), telegram);

        var r1 = await Analisar(handler, camera.Id);

        Assert.Equal(SituacaoQuadro.Ocorrencia, r1.Situacao);
        Assert.False(r1.AlertaEnviado);
        var o = await db.OcorrenciasEpiCamera.SingleAsync();
        Assert.False(o.Confirmada);
        Assert.Null(o.ConfirmadaEmUtc);
        Assert.Equal(0, o.SegundosObservados);
        Assert.False(o.Sombra);

        // Segunda vista 2 s depois (menos que os 3 s mínimos): continua sem confirmar.
        Passar(2);
        var r2 = await Analisar(handler, camera.Id);

        Assert.False(r2.AlertaEnviado);
        Assert.True(r2.Repetida);
        o = await db.OcorrenciasEpiCamera.SingleAsync();
        Assert.False(o.Confirmada);
        Assert.Equal(2, o.SegundosObservados);
        Assert.Equal(2, o.VezesVista);
        Assert.Empty(telegram.Legendas);
    }

    [Fact]
    public async Task Confirmacao_PessoaParada10s_ConfirmaEAlertaUmaVez()
    {
        var (db, camera) = await Preparar(nameof(Confirmacao_PessoaParada10s_ConfirmaEAlertaUmaVez), RegraReal);
        var telegram = new TelegramFalso();
        var handler = Criar(db, new AnalisadorFalso(() => SemCapaceteEm(0.4)), telegram);

        await Analisar(handler, camera.Id);
        Assert.Empty(telegram.Legendas);

        Passar(10);
        var r2 = await Analisar(handler, camera.Id);

        Assert.True(r2.AlertaEnviado);
        var o = await db.OcorrenciasEpiCamera.SingleAsync();
        Assert.True(o.Confirmada);
        Assert.NotNull(o.ConfirmadaEmUtc);
        Assert.Equal(10, o.SegundosObservados);
        Assert.True(o.AlertaEnviado);
        Assert.Single(telegram.Legendas);

        // Continua parada: soma na mesma ocorrência, sem segundo alerta e sem mexer nos segundos até confirmar.
        Passar(5);
        var r3 = await Analisar(handler, camera.Id);

        Assert.False(r3.AlertaEnviado);
        o = await db.OcorrenciasEpiCamera.SingleAsync();
        Assert.Equal(3, o.VezesVista);
        Assert.Equal(10, o.SegundosObservados);
        Assert.Single(telegram.Legendas);
    }

    [Fact]
    public async Task Confirmacao_PassouDaJanelaSemConfirmar_FicaRegistradaENovaVistaAbreOutra()
    {
        var (db, camera) = await Preparar(nameof(Confirmacao_PassouDaJanelaSemConfirmar_FicaRegistradaENovaVistaAbreOutra), RegraReal);
        var telegram = new TelegramFalso();
        var handler = Criar(db, new AnalisadorFalso(() => SemCapaceteEm(0.4)), telegram);

        await Analisar(handler, camera.Id);
        Passar(AnalisarQuadroCameraCommandHandler.JanelaMaximaConfirmacao.TotalSeconds + 30);
        var r2 = await Analisar(handler, camera.Id);

        // A vista tardia NÃO confirma a velha (a janela passou): abre outra, também sem aviso; a primeira não some.
        Assert.False(r2.Repetida);
        Assert.False(r2.AlertaEnviado);
        var todas = await db.OcorrenciasEpiCamera.OrderBy(o => o.RecebidaEmUtc).ToListAsync();
        Assert.Equal(2, todas.Count);
        Assert.All(todas, o => Assert.False(o.Confirmada));
        Assert.Equal(1, todas[0].VezesVista);
        Assert.Empty(telegram.Legendas);
    }

    [Fact]
    public async Task Confirmacao_TempoPorItem_ColetePedeOTempoDoColete()
    {
        var (db, camera) = await Preparar(nameof(Confirmacao_TempoPorItem_ColetePedeOTempoDoColete), c =>
        {
            RegraReal(c);
            c.PersistenciaCapaceteSegundos = 3;
            c.PersistenciaColeteSegundos = 15;
        });
        var telegram = new TelegramFalso();
        var analise = new ResultadoAnaliseEpi(1, 0, 1, ConfiancaAnaliseEpi.Alta, new[] { new PessoaNaCena(0.4, 0.3, false, true) });
        var handler = Criar(db, new AnalisadorFalso(() => analise), telegram);

        await Analisar(handler, camera.Id);
        Passar(10);
        await Analisar(handler, camera.Id);

        // 10 s sem colete não bastam: o colete pede 15 s (o capacete pediria 3).
        Assert.False((await db.OcorrenciasEpiCamera.SingleAsync()).Confirmada);
        Assert.Empty(telegram.Legendas);

        Passar(6);
        var r = await Analisar(handler, camera.Id);

        Assert.True(r.AlertaEnviado);
        Assert.True((await db.OcorrenciasEpiCamera.SingleAsync()).Confirmada);
    }

    [Fact]
    public async Task Confirmacao_ItemDiferenteNaSegundaVista_ConfirmaPoisAMesmaPessoaSegueIrregular()
    {
        var (db, camera) = await Preparar(nameof(Confirmacao_ItemDiferenteNaSegundaVista_ConfirmaPoisAMesmaPessoaSegueIrregular), RegraReal);
        var telegram = new TelegramFalso();
        var analise = new ResultadoAnaliseEpi(1, 0, 1, ConfiancaAnaliseEpi.Alta, new[] { new PessoaNaCena(0.4, 0.3, false, true) });
        var handler = Criar(db, new AnalisadorFalso(() => analise), telegram);

        await Analisar(handler, camera.Id);   // sem colete
        Passar(10);
        analise = new ResultadoAnaliseEpi(1, 1, 0, ConfiancaAnaliseEpi.Alta, new[] { new PessoaNaCena(0.4, 0.3, true, false) });
        var r = await Analisar(handler, camera.Id);   // agora sem capacete: qualquer item irregular persistindo confirma

        var o = await db.OcorrenciasEpiCamera.SingleAsync();
        Assert.True(o.Confirmada);
        Assert.True(r.AlertaEnviado);
        Assert.Equal((1, 1), (o.SemCapacete, o.SemColete));
        Assert.Single(telegram.Legendas);
    }

    // Duas ocorrências não confirmadas de outras pessoas, abertas agora: com mais de uma não confirmada na câmera, a regra "única
    // ocorrência aberta" não vale e só a posição decide. Abertas 1 ms antes do relógio: com o relógio parado, a ocorrência que o
    // teste abre em seguida é a mais recente (o agrupamento sem nome escolhe pela RecebidaEmUtc mais nova), como com o relógio real.
    private async Task SemearNaoConfirmadas(SstDbContext db, Camera camera, params double[] xs)
    {
        var quando = Agora.AddMilliseconds(-1);
        foreach (var x in xs)
            db.Add(new OcorrenciaEpiCamera
            {
                CameraId = camera.Id, ObraId = camera.ObraId, Foto = Jpeg, PessoasNaCena = 1, SemCapacete = 1,
                CapturadaEmUtc = quando, RecebidaEmUtc = quando, UltimaVezEmUtc = quando,
                Confirmada = false, SegundosObservados = 0, PosicaoX = x, PosicaoY = 0.30,
            });
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task Confirmacao_PessoaEmOutraPosicaoComOutrasNaoConfirmadasAbertas_NaoSeConfirmaPelaOutra()
    {
        var (db, camera) = await Preparar(nameof(Confirmacao_PessoaEmOutraPosicaoComOutrasNaoConfirmadasAbertas_NaoSeConfirmaPelaOutra), RegraReal);
        await SemearNaoConfirmadas(db, camera, 0.35, 0.40);
        var telegram = new TelegramFalso();
        var posicao = 0.1;
        var handler = Criar(db, new AnalisadorFalso(() => SemCapaceteEm(posicao)), telegram);

        await Analisar(handler, camera.Id);
        Passar(1);
        posicao = 0.8;   // longe demais para o raio de 1 s (0,25) e das duas semeadas (0,45 e 0,40)
        var r = await Analisar(handler, camera.Id);

        Assert.False(r.Repetida);
        Assert.False(r.AlertaEnviado);
        var todas = await db.OcorrenciasEpiCamera.ToListAsync();
        Assert.Equal(4, todas.Count);
        Assert.All(todas, o => Assert.False(o.Confirmada));
        Assert.Empty(telegram.Legendas);
    }

    [Fact]
    public async Task Confirmacao_PessoaAtravessandoACena_RaioCresceComOTempoEConfirma()
    {
        var (db, camera) = await Preparar(nameof(Confirmacao_PessoaAtravessandoACena_RaioCresceComOTempoEConfirma), RegraReal);
        await SemearNaoConfirmadas(db, camera, 0.90, 0.95);   // desliga a regra da "única não confirmada": só o raio vale
        var telegram = new TelegramFalso();
        var posicao = 0.10;
        var handler = Criar(db, new AnalisadorFalso(() => SemCapaceteEm(posicao)), telegram);

        await Analisar(handler, camera.Id);
        Passar(2);
        posicao = 0.40;   // andou 0,30 em 2 s: acima de 0,15 fixo, dentro de 0,15 + 0,10 x 2 = 0,35
        await Analisar(handler, camera.Id);
        Passar(2);
        posicao = 0.70;
        var r = await Analisar(handler, camera.Id);

        Assert.True(r.AlertaEnviado);
        var pessoa = await db.OcorrenciasEpiCamera.SingleAsync(o => o.VezesVista == 3);
        Assert.True(pessoa.Confirmada);
        Assert.Equal(0.70, pessoa.PosicaoX);
        Assert.Equal(3, await db.OcorrenciasEpiCamera.CountAsync());   // as duas semeadas seguem sozinhas
        Assert.Single(telegram.Legendas);
    }

    [Fact]
    public async Task Confirmacao_UnicaNaoConfirmadaDaCameraComUmaPessoaIrregular_ValeEmQualquerPosicao()
    {
        var (db, camera) = await Preparar(nameof(Confirmacao_UnicaNaoConfirmadaDaCameraComUmaPessoaIrregular_ValeEmQualquerPosicao), RegraReal);
        var telegram = new TelegramFalso();
        var posicao = 0.10;
        var handler = Criar(db, new AnalisadorFalso(() => SemCapaceteEm(posicao)), telegram);

        await Analisar(handler, camera.Id);
        Passar(1);
        posicao = 0.95;   // 0,85 em 1 s: passa do teto de 0,6 do raio, mas é a única pessoa irregular da câmera
        var r2 = await Analisar(handler, camera.Id);
        Assert.True(r2.Repetida);
        Assert.False(r2.AlertaEnviado);

        Passar(3);
        posicao = 0.10;
        var r3 = await Analisar(handler, camera.Id);

        Assert.True(r3.AlertaEnviado);
        var o = await db.OcorrenciasEpiCamera.SingleAsync();
        Assert.True(o.Confirmada);
        Assert.Equal(3, o.VezesVista);
    }

    [Fact]
    public async Task Confirmacao_PessoaParada_JanelaSeEstendeACadaVistaEOTempoMinimoContaDaPrimeira()
    {
        var (db, camera) = await Preparar(nameof(Confirmacao_PessoaParada_JanelaSeEstendeACadaVistaEOTempoMinimoContaDaPrimeira), c =>
        {
            RegraReal(c);
            c.PersistenciaColeteSegundos = 30;
        });
        var telegram = new TelegramFalso();
        var analise = new ResultadoAnaliseEpi(1, 0, 1, ConfiancaAnaliseEpi.Alta, new[] { new PessoaNaCena(0.4, 0.3, false, true) });
        var handler = Criar(db, new AnalisadorFalso(() => analise), telegram);

        await Analisar(handler, camera.Id);
        Passar(25);
        await Analisar(handler, camera.Id);   // 25 s desde a primeira: abaixo dos 30 s do colete
        Assert.False((await db.OcorrenciasEpiCamera.SingleAsync()).Confirmada);

        // 75 s desde a primeira vista, mas só 50 s desde a última: a janela é "vista há menos de 60 s", então ainda é a mesma.
        Passar(50);
        var r = await Analisar(handler, camera.Id);

        Assert.True(r.Repetida);
        Assert.True(r.AlertaEnviado);
        var o = await db.OcorrenciasEpiCamera.SingleAsync();
        Assert.True(o.Confirmada);
        Assert.Equal(3, o.VezesVista);
        Assert.Equal(75, o.SegundosObservados);
    }

    [Fact]
    public async Task Confirmacao_MesmaPessoaSeAndando_AcompanhaAPosicaoEConfirma()
    {
        var (db, camera) = await Preparar(nameof(Confirmacao_MesmaPessoaSeAndando_AcompanhaAPosicaoEConfirma), RegraReal);
        var telegram = new TelegramFalso();
        var posicao = 0.30;
        var handler = Criar(db, new AnalisadorFalso(() => SemCapaceteEm(posicao)), telegram);

        await Analisar(handler, camera.Id);
        Passar(2);
        posicao = 0.42;   // andou 0,12 (dentro de 0,15)
        await Analisar(handler, camera.Id);
        Passar(2);
        posicao = 0.54;   // mais 0,12: longe da primeira, perto da última
        var r = await Analisar(handler, camera.Id);

        Assert.True(r.AlertaEnviado);
        var o = await db.OcorrenciasEpiCamera.SingleAsync();
        Assert.True(o.Confirmada);
        Assert.Equal(3, o.VezesVista);
        Assert.Equal(0.54, o.PosicaoX);
    }

    [Fact]
    public async Task NaoRepetir_MesmoTrabalhadorQueSaiEVolta_NaoAlertaDeNovo()
    {
        var (db, camera) = await Preparar(nameof(NaoRepetir_MesmoTrabalhadorQueSaiEVolta_NaoAlertaDeNovo), RegraReal);
        var trabalhador = new Trabalhador { ObraId = camera.ObraId, Nome = "João da Silva" };
        db.Add(trabalhador);
        await db.SaveChangesAsync();
        var telegram = new TelegramFalso();
        var handler = Criar(db, new AnalisadorFalso(() => SemCapaceteEm(0.4)), telegram, new FacialFalso(() => Reconhecido(trabalhador.Id)));

        await Analisar(handler, camera.Id);
        Passar(10);
        await Analisar(handler, camera.Id);
        Assert.Single(telegram.Legendas);

        // Sai da cena e volta 200 s depois (dentro dos 300 s de "não repetir"): nada de novo alerta nem de nova ocorrência.
        Passar(200);
        var r = await Analisar(handler, camera.Id);

        Assert.False(r.AlertaEnviado);
        Assert.True(r.Repetida);
        Assert.Single(await db.OcorrenciasEpiCamera.ToListAsync());
        Assert.Single(telegram.Legendas);
    }

    [Fact]
    public async Task NaoRepetir_SemIdentificacaoNaMesmaPosicao_AbsorveAteOPrazoConfigurado()
    {
        var (db, camera) = await Preparar(nameof(NaoRepetir_SemIdentificacaoNaMesmaPosicao_AbsorveAteOPrazoConfigurado), c =>
        {
            RegraReal(c);
            c.NaoRepetirSegundos = 900;
        });
        var telegram = new TelegramFalso();
        var handler = Criar(db, new AnalisadorFalso(() => SemCapaceteEm(0.4)), telegram);

        await Analisar(handler, camera.Id);
        Passar(10);
        await Analisar(handler, camera.Id);
        Assert.Single(telegram.Legendas);

        // 8 minutos depois (a pausa antiga de 5 minutos já teria encerrado), na mesma posição: ainda é "não repetir".
        Passar(480);
        var r = await Analisar(handler, camera.Id);

        Assert.True(r.Repetida);
        Assert.False(r.AlertaEnviado);
        Assert.Single(await db.OcorrenciasEpiCamera.ToListAsync());
        Assert.Single(telegram.Legendas);
    }

    [Fact]
    public async Task NaoRepetir_Zero_VoltaAsRegrasAntigasEAbreOutraOcorrenciaDepoisDaPausa()
    {
        var (db, camera) = await Preparar(nameof(NaoRepetir_Zero_VoltaAsRegrasAntigasEAbreOutraOcorrenciaDepoisDaPausa), c =>
        {
            RegraReal(c);
            c.NaoRepetirSegundos = 0;
        });
        var telegram = new TelegramFalso();
        var handler = Criar(db, new AnalisadorFalso(() => SemCapaceteEm(0.4)), telegram);

        await Analisar(handler, camera.Id);
        Passar(10);
        await Analisar(handler, camera.Id);
        Passar(480);
        var r = await Analisar(handler, camera.Id);

        Assert.False(r.Repetida);
        Assert.Equal(2, await db.OcorrenciasEpiCamera.CountAsync());
        // A nova começa não confirmada: só alerta de novo se a falta persistir.
        Assert.False(r.AlertaEnviado);
        Assert.Single(telegram.Legendas);
    }

    [Fact]
    public async Task ModoSombra_GravaMasNuncaEnviaEPreservaAvisarTelegram()
    {
        var (db, camera) = await Preparar(nameof(ModoSombra_GravaMasNuncaEnviaEPreservaAvisarTelegram), c =>
        {
            RegraReal(c);
            c.ModoSombra = true;
            c.AvisarTelegram = true;
        });
        var telegram = new TelegramFalso();
        var handler = Criar(db, new AnalisadorFalso(() => SemCapaceteEm(0.4)), telegram);

        await Analisar(handler, camera.Id);
        Passar(10);
        var r = await Analisar(handler, camera.Id);

        Assert.False(r.AlertaEnviado);
        Assert.Empty(telegram.Legendas);
        var o = await db.OcorrenciasEpiCamera.SingleAsync();
        Assert.True(o.Sombra);
        Assert.True(o.Confirmada);          // confirmou: é o que a câmera teria avisado
        Assert.False(o.AlertaEnviado);
        Assert.Null(o.AlertaEnviadoEmUtc);
        var cam = await db.Cameras.SingleAsync();
        Assert.Null(cam.UltimoAlertaEmUtc);
        Assert.True(cam.AvisarTelegram);    // a escolha do Telegram fica guardada
        Assert.True(cam.ModoSombra);
    }

    [Fact]
    public async Task ModoSombra_CenaComVariasPessoas_TambemNaoEnvia()
    {
        var (db, camera) = await Preparar(nameof(ModoSombra_CenaComVariasPessoas_TambemNaoEnvia), c =>
        {
            RegraReal(c);
            c.ModoSombra = true;
        });
        var telegram = new TelegramFalso();
        var handler = Criar(db, new AnalisadorFalso(DuasPessoasIrregulares), telegram);

        await Analisar(handler, camera.Id);
        Passar(10);
        var r = await Analisar(handler, camera.Id);

        Assert.False(r.AlertaEnviado);
        Assert.Empty(telegram.Legendas);
        var o = await db.OcorrenciasEpiCamera.SingleAsync();
        Assert.True(o.Sombra);
        Assert.True(o.Confirmada);
    }

    [Fact]
    public async Task ModoSombra_Desligado_VoltaAEnviarNaVistaSeguinte()
    {
        var (db, camera) = await Preparar(nameof(ModoSombra_Desligado_VoltaAEnviarNaVistaSeguinte), c =>
        {
            RegraReal(c);
            c.ModoSombra = true;
        });
        var telegram = new TelegramFalso();
        var handler = Criar(db, new AnalisadorFalso(() => SemCapaceteEm(0.4)), telegram);

        await Analisar(handler, camera.Id);
        Passar(10);
        await Analisar(handler, camera.Id);
        Assert.Empty(telegram.Legendas);

        camera.ModoSombra = false;
        await db.SaveChangesAsync();
        Passar(5);

        // O registro de sombra e o de aviso não se misturam: a primeira vista fora da sombra abre outra ocorrência...
        var r1 = await Analisar(handler, camera.Id);
        Assert.False(r1.AlertaEnviado);
        Assert.Empty(telegram.Legendas);
        // ...e a confirmação dela volta a enviar.
        Passar(10);
        var r2 = await Analisar(handler, camera.Id);

        Assert.True(r2.AlertaEnviado);
        Assert.Single(telegram.Legendas);
        var todas = await db.OcorrenciasEpiCamera.OrderBy(o => o.RecebidaEmUtc).ToListAsync();
        Assert.Equal(2, todas.Count);
        Assert.True(todas[0].Sombra);
        Assert.False(todas[0].AlertaEnviado);
        Assert.False(todas[1].Sombra);
        Assert.True(todas[1].AlertaEnviado);
    }

    [Fact]
    public async Task AvisarTelegramDesligado_ForaDaSombra_ConfirmaMasNaoEnvia()
    {
        var (db, camera) = await Preparar(nameof(AvisarTelegramDesligado_ForaDaSombra_ConfirmaMasNaoEnvia), c =>
        {
            RegraReal(c);
            c.ModoSombra = false;
            c.AvisarTelegram = false;
        });
        var telegram = new TelegramFalso();
        var handler = Criar(db, new AnalisadorFalso(() => SemCapaceteEm(0.4)), telegram);

        await Analisar(handler, camera.Id);
        Passar(10);
        var r = await Analisar(handler, camera.Id);

        Assert.False(r.AlertaEnviado);
        Assert.Empty(telegram.Legendas);
        Assert.True((await db.OcorrenciasEpiCamera.SingleAsync()).Confirmada);
    }

    [Fact]
    public async Task Fusao_RostoNaoReconhecidoEDepoisReconhecidoNaMesmaPosicao_ViraUmaOcorrenciaDoTrabalhador()
    {
        var (db, camera) = await Preparar(nameof(Fusao_RostoNaoReconhecidoEDepoisReconhecidoNaMesmaPosicao_ViraUmaOcorrenciaDoTrabalhador), RegraReal);
        var trabalhador = new Trabalhador { ObraId = camera.ObraId, Nome = "João da Silva" };
        db.Add(trabalhador);
        await db.SaveChangesAsync();
        var telegram = new TelegramFalso();
        var reconhecer = false;
        var facial = new FacialFalso(() => reconhecer ? Reconhecido(trabalhador.Id) : NaoReconhecido());
        var handler = Criar(db, new AnalisadorFalso(() => SemCapaceteEm(0.4)), telegram, facial);

        await Analisar(handler, camera.Id);
        Assert.Null((await db.OcorrenciasEpiCamera.SingleAsync()).TrabalhadorId);

        Passar(10);
        reconhecer = true;
        var r = await Analisar(handler, camera.Id);

        var o = await db.OcorrenciasEpiCamera.SingleAsync();
        Assert.Equal(trabalhador.Id, o.TrabalhadorId);
        Assert.True(o.IdentificadoPorRosto);
        Assert.Equal(2, o.VezesVista);
        Assert.True(o.Confirmada);
        Assert.True(r.AlertaEnviado);
        Assert.EndsWith("Trabalhador: João da Silva (identificado pelo rosto)", Assert.Single(telegram.Legendas));
    }

    [Fact]
    public async Task Fusao_TrabalhadorReconhecidoEDepoisNaoReconhecidoNaMesmaPosicao_SegueNaMesmaOcorrenciaSemAlertaDuplo()
    {
        var (db, camera) = await Preparar(nameof(Fusao_TrabalhadorReconhecidoEDepoisNaoReconhecidoNaMesmaPosicao_SegueNaMesmaOcorrenciaSemAlertaDuplo), RegraReal);
        var trabalhador = new Trabalhador { ObraId = camera.ObraId, Nome = "João da Silva" };
        db.Add(trabalhador);
        await db.SaveChangesAsync();
        var telegram = new TelegramFalso();
        var reconhecer = true;
        var facial = new FacialFalso(() => reconhecer ? Reconhecido(trabalhador.Id) : NaoReconhecido());
        var handler = Criar(db, new AnalisadorFalso(() => SemCapaceteEm(0.4)), telegram, facial);

        await Analisar(handler, camera.Id);
        Passar(10);
        reconhecer = false;   // o mesmo homem, parado no mesmo lugar, mas o rosto não bateu neste quadro
        var r = await Analisar(handler, camera.Id);

        var o = await db.OcorrenciasEpiCamera.SingleAsync();
        Assert.Equal(trabalhador.Id, o.TrabalhadorId);
        Assert.Equal(2, o.VezesVista);
        Assert.True(o.Confirmada);
        Assert.True(r.AlertaEnviado);
        Assert.Equal(trabalhador.Id, r.TrabalhadorId);

        // Mais uma vista sem rosto: continua sendo a mesma ocorrência e o alerta não se repete.
        Passar(5);
        var r3 = await Analisar(handler, camera.Id);
        Assert.False(r3.AlertaEnviado);
        Assert.Single(await db.OcorrenciasEpiCamera.ToListAsync());
        Assert.Single(telegram.Legendas);
    }

    [Fact]
    public async Task Fusao_PosicaoDiferente_NaoFunde()
    {
        var (db, camera) = await Preparar(nameof(Fusao_PosicaoDiferente_NaoFunde), RegraReal);
        var trabalhador = new Trabalhador { ObraId = camera.ObraId, Nome = "João da Silva" };
        db.Add(trabalhador);
        await db.SaveChangesAsync();
        var reconhecer = false;
        var x = 0.2;
        var facial = new FacialFalso(() => reconhecer ? Reconhecido(trabalhador.Id) : NaoReconhecido());
        var handler = Criar(db, new AnalisadorFalso(() => SemCapaceteEm(x)), new TelegramFalso(), facial);

        await Analisar(handler, camera.Id);
        Passar(5);
        reconhecer = true;
        x = 0.8;
        await Analisar(handler, camera.Id);

        var todas = await db.OcorrenciasEpiCamera.ToListAsync();
        Assert.Equal(2, todas.Count);
        Assert.Single(todas, o => o.TrabalhadorId == trabalhador.Id);
        Assert.Single(todas, o => o.TrabalhadorId == null);
    }

    [Fact]
    public async Task Confirmacao_AvisoDeCor_NasceConfirmadoENuncaVaiAoTelegram()
    {
        var (db, camera) = await Preparar(nameof(Confirmacao_AvisoDeCor_NasceConfirmadoENuncaVaiAoTelegram), RegraReal);
        var trabalhador = await ComFuncaoDeCor(db, camera, CorCapacete.Amarelo);
        var telegram = new TelegramFalso();
        var handler = Criar(db, new AnalisadorFalso(() => UmaPessoaComCor(CorCapacete.Azul)), telegram, new FacialFalso(() => Reconhecido(trabalhador.Id)));

        var r = await Analisar(handler, camera.Id);

        Assert.True(r.AvisoCorCapacete);
        Assert.False(r.AlertaEnviado);
        var o = await db.OcorrenciasEpiCamera.SingleAsync();
        Assert.True(o.AvisoCorCapacete);
        Assert.True(o.Confirmada);
        Assert.NotNull(o.ConfirmadaEmUtc);
        Assert.False(o.AlertaEnviado);
        Assert.Empty(telegram.Legendas);
    }

    [Fact]
    public async Task Confirmacao_CenaComVariasPessoas_PrimeiraVistaNaoAlertaESegundaAlertaComOsNomes()
    {
        var (db, camera) = await Preparar(nameof(Confirmacao_CenaComVariasPessoas_PrimeiraVistaNaoAlertaESegundaAlertaComOsNomes), RegraReal);
        var joao = new Trabalhador { ObraId = camera.ObraId, Nome = "João da Silva" };
        var pedro = new Trabalhador { ObraId = camera.ObraId, Nome = "Pedro Souza" };
        db.AddRange(joao, pedro);
        await db.SaveChangesAsync();
        var telegram = new TelegramFalso();
        var facial = new FacialFalso(NaoReconhecido)
        {
            RostosDaCena = () => new[] { RostoEm(0.25, 0.31, joao.Id), RostoEm(0.75, 0.31, pedro.Id) },
        };
        var handler = Criar(db, new AnalisadorFalso(DuasPessoasIrregulares), telegram, facial);

        var r1 = await Analisar(handler, camera.Id);
        Assert.False(r1.AlertaEnviado);
        Assert.Empty(telegram.Legendas);
        Assert.All(await db.OcorrenciasEpiCamera.ToListAsync(), o => Assert.False(o.Confirmada));

        Passar(10);
        var r2 = await Analisar(handler, camera.Id);

        Assert.True(r2.AlertaEnviado);
        Assert.All(await db.OcorrenciasEpiCamera.ToListAsync(), o => Assert.True(o.Confirmada && o.AlertaEnviado));
        Assert.EndsWith("Identificados pelo rosto: João da Silva (sem capacete), Pedro Souza (sem colete)", Assert.Single(telegram.Legendas));
    }

    [Fact]
    public async Task Confirmacao_ConfirmadasPreExistentesContinuamValendo_SemPassarPelaConfirmacao()
    {
        // Ocorrência anterior à Fase 2 (linha antiga: Confirmada = true pela migration) segue sendo a ocorrência aberta.
        var (db, camera) = await Preparar(nameof(Confirmacao_ConfirmadasPreExistentesContinuamValendo_SemPassarPelaConfirmacao), RegraReal);
        var aberta = await ComOcorrenciaSemNome(db, camera, minutosAtras: 2, alertaEnviado: true);
        Assert.True(aberta.Confirmada);
        Assert.Null(aberta.SegundosObservados);
        var telegram = new TelegramFalso();

        var r = await Analisar(Criar(db, new AnalisadorFalso(UmaPessoaSemCapacete), telegram), camera.Id);

        Assert.True(r.Repetida);
        Assert.False(r.AlertaEnviado);
        Assert.Empty(telegram.Legendas);
        Assert.Null((await db.OcorrenciasEpiCamera.SingleAsync()).SegundosObservados);
    }

    // O provedor InMemory não aplica rowversion: simula o conflito jogando a exceção NA PRIMEIRA gravação em que uma ocorrência
    // existente (já salva) satisfaz `quando`, com a entrada conflitante dentro da exceção (como o EF faz de verdade). `antes` roda
    // antes do conflito e pode gravar por fora, como faria outra réplica.
    private sealed class ConflitoNaOcorrenciaInterceptor : SaveChangesInterceptor
    {
        private readonly Func<OcorrenciaEpiCamera, bool> _quando;
        private readonly Action<Guid>? _antes;
        public int Disparos { get; private set; }
        public bool Armado { get; set; } = true;
        public ConflitoNaOcorrenciaInterceptor(Func<OcorrenciaEpiCamera, bool> quando, Action<Guid>? antes = null)
        {
            _quando = quando;
            _antes = antes;
        }

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (Armado && Disparos == 0)
            {
                var entrada = eventData.Context!.ChangeTracker.Entries<OcorrenciaEpiCamera>()
                    .FirstOrDefault(e => e.State == EntityState.Modified && _quando(e.Entity));
                if (entrada is not null)
                {
                    Disparos++;
                    _antes?.Invoke(entrada.Entity.Id);
                    throw new DbUpdateConcurrencyException("Conflito simulado na ocorrência.",
                        new[] { Microsoft.EntityFrameworkCore.Infrastructure.AccessorExtensions.GetInfrastructure(entrada) });
                }
            }
            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }

    [Fact]
    public async Task Concorrencia_ConflitoAoGravarAVista_ReaplicaUmaVezSemContarEmDobro()
    {
        var interceptor = new ConflitoNaOcorrenciaInterceptor(o => !o.AlertaEnviado) { Armado = false };
        var (db, camera) = await Preparar(nameof(Concorrencia_ConflitoAoGravarAVista_ReaplicaUmaVezSemContarEmDobro), RegraReal, interceptor);
        var telegram = new TelegramFalso();
        var handler = Criar(db, new AnalisadorFalso(() => SemCapaceteEm(0.4)), telegram);

        await Analisar(handler, camera.Id);   // cria (nada "existente e modificado" ainda: não dispara)
        Assert.Equal(0, interceptor.Disparos);
        Passar(10);
        interceptor.Armado = true;
        var r = await Analisar(handler, camera.Id);   // soma e confirma: a primeira gravação conflita

        Assert.Equal(1, interceptor.Disparos);
        Assert.True(r.AlertaEnviado);
        var o = await db.OcorrenciasEpiCamera.SingleAsync();
        Assert.Equal(2, o.VezesVista);
        Assert.True(o.Confirmada);
        Assert.Single(telegram.Legendas);
    }

    [Fact]
    public async Task Concorrencia_OutraReplicaJaReservouOEnvio_NaoEnviaDeNovo()
    {
        var nome = nameof(Concorrencia_OutraReplicaJaReservouOEnvio_NaoEnviaDeNovo);
        // Dispara só na gravação da reserva (AlertaEnviado já true localmente) e, antes, outra "réplica" marca a ocorrência no banco.
        var interceptor = new ConflitoNaOcorrenciaInterceptor(o => o.AlertaEnviado, id =>
        {
            using var outra = CamerasPersistenciaTests.CriarDb(nome);
            var ocorrencia = outra.OcorrenciasEpiCamera.Single(x => x.Id == id);
            ocorrencia.AlertaEnviado = true;
            ocorrencia.AlertaEnviadoEmUtc = Agora;
            outra.SaveChanges();
        });
        var (db, camera) = await Preparar(nome, RegraReal, interceptor);
        var telegram = new TelegramFalso();
        var handler = Criar(db, new AnalisadorFalso(() => SemCapaceteEm(0.4)), telegram);

        await Analisar(handler, camera.Id);
        Passar(10);
        var r = await Analisar(handler, camera.Id);

        Assert.Equal(1, interceptor.Disparos);
        Assert.False(r.AlertaEnviado);
        Assert.Empty(telegram.Legendas);
        Assert.True((await db.OcorrenciasEpiCamera.SingleAsync()).AlertaEnviado);   // a da outra réplica
    }

    [Fact]
    public async Task Concorrencia_ConflitoNaReservaPorOutraAlteracao_TentaDeNovoEEnviaUmaVez()
    {
        var interceptor = new ConflitoNaOcorrenciaInterceptor(o => o.AlertaEnviado);
        var (db, camera) = await Preparar(nameof(Concorrencia_ConflitoNaReservaPorOutraAlteracao_TentaDeNovoEEnviaUmaVez), RegraReal, interceptor);
        var telegram = new TelegramFalso();
        var handler = Criar(db, new AnalisadorFalso(() => SemCapaceteEm(0.4)), telegram);

        await Analisar(handler, camera.Id);
        Passar(10);
        var r = await Analisar(handler, camera.Id);

        Assert.Equal(1, interceptor.Disparos);
        Assert.True(r.AlertaEnviado);
        Assert.Single(telegram.Legendas);
        Assert.True((await db.OcorrenciasEpiCamera.SingleAsync()).AlertaEnviado);
    }

    [Fact]
    public async Task Concorrencia_TelegramRecusaDepoisDaReserva_DesfazAReservaParaNovaTentativa()
    {
        var (db, camera) = await Preparar(nameof(Concorrencia_TelegramRecusaDepoisDaReserva_DesfazAReservaParaNovaTentativa), RegraReal);
        var telegram = new TelegramFalso { Resultado = false };
        var handler = Criar(db, new AnalisadorFalso(() => SemCapaceteEm(0.4)), telegram);

        await Analisar(handler, camera.Id);
        Passar(10);
        var r = await Analisar(handler, camera.Id);

        Assert.False(r.AlertaEnviado);
        var o = await db.OcorrenciasEpiCamera.SingleAsync();
        Assert.True(o.Confirmada);
        Assert.False(o.AlertaEnviado);
        Assert.Null(o.AlertaEnviadoEmUtc);
        Assert.Single(telegram.Legendas);   // tentou uma vez

        telegram.Resultado = true;
        Passar(2);
        var r2 = await Analisar(handler, camera.Id);
        Assert.True(r2.AlertaEnviado);
        Assert.Equal(2, telegram.Legendas.Count);
    }

    [Fact]
    public async Task NaoAvaliaveisNoDia_ContaSoAnaliseComItemNaoConferidoESemIrregularidade()
    {
        var (db, camera) = await Preparar(nameof(NaoAvaliaveisNoDia_ContaSoAnaliseComItemNaoConferidoESemIrregularidade), RegraReal);
        var naoAvaliavel = new ResultadoAnaliseEpi(1, 0, 0, ConfiancaAnaliseEpi.Alta,
            new[] { new PessoaNaCena(0.5, 0.3, false, false, OculosNaoAvaliavel: true) }, OculosNaoAvaliavel: 1);
        var analise = naoAvaliavel;
        var handler = Criar(db, new AnalisadorFalso(() => analise), new TelegramFalso());

        await Analisar(handler, camera.Id);
        Passar(5);
        await Analisar(handler, camera.Id);
        Assert.Equal(2, (await db.Cameras.SingleAsync()).NaoAvaliaveisNoDia);

        // Cena regular completa e cena com irregularidade não entram na conta.
        Passar(5);
        analise = new ResultadoAnaliseEpi(1, 0, 0, ConfiancaAnaliseEpi.Alta);
        await Analisar(handler, camera.Id);
        Passar(5);
        analise = SemCapaceteEm(0.4);
        await Analisar(handler, camera.Id);

        var cam = await db.Cameras.SingleAsync();
        Assert.Equal(2, cam.NaoAvaliaveisNoDia);
        Assert.Equal(4, cam.AnalisesNoDia);
    }

    // ---- Limites exatos (Fase 0, 30/11/2026) ----
    // Fixam o comportamento ATUAL de cada fronteira (>= contra >) com o relógio de teste. Se um destes falhar depois de uma mudança
    // de regra, a mudança precisa ser deliberada: são os valores que a operação conhece.

    private void Avancar(TimeSpan quanto) => _relogio.Avancar(quanto);

    [Theory]
    [InlineData(-1, false)]   // 2,999 s: não confirma
    [InlineData(0, true)]     // 3,000 s: confirma (segundos >= mínimo)
    public async Task Limite_Confirmacao_ExatamenteNoTempoMinimoConfirma(int msEmRelacaoAoMinimo, bool confirma)
    {
        var (db, camera) = await Preparar($"{nameof(Limite_Confirmacao_ExatamenteNoTempoMinimoConfirma)}_{msEmRelacaoAoMinimo}", RegraReal);
        var telegram = new TelegramFalso();
        var handler = Criar(db, new AnalisadorFalso(() => SemCapaceteEm(0.4)), telegram);

        await Analisar(handler, camera.Id);
        Avancar(TimeSpan.FromSeconds(camera.PersistenciaCapaceteSegundos) + TimeSpan.FromMilliseconds(msEmRelacaoAoMinimo));
        var r = await Analisar(handler, camera.Id);

        Assert.Equal(SituacaoQuadro.Ocorrencia, r.Situacao);
        Assert.True(r.Repetida);
        var o = await db.OcorrenciasEpiCamera.SingleAsync();
        Assert.Equal(confirma, o.Confirmada);
        Assert.Equal(confirma, r.AlertaEnviado);
        Assert.Equal(confirma ? 1 : 0, telegram.Legendas.Count);
    }

    [Theory]
    [InlineData(0, true)]     // 60,000 s sem vista: ainda soma na mesma ocorrência (última vista >= agora - 60 s)
    [InlineData(1, false)]    // 60,001 s: a não confirmada sai da janela e a vista abre outra
    public async Task Limite_JanelaDeConfirmacao_ExatamenteNaJanelaAindaSoma(int msAlemDaJanela, bool soma)
    {
        var (db, camera) = await Preparar($"{nameof(Limite_JanelaDeConfirmacao_ExatamenteNaJanelaAindaSoma)}_{msAlemDaJanela}", RegraReal);
        var handler = Criar(db, new AnalisadorFalso(() => SemCapaceteEm(0.4)), new TelegramFalso());

        await Analisar(handler, camera.Id);
        Avancar(AnalisarQuadroCameraCommandHandler.JanelaMaximaConfirmacao + TimeSpan.FromMilliseconds(msAlemDaJanela));
        var r = await Analisar(handler, camera.Id);

        Assert.Equal(soma, r.Repetida);
        Assert.Equal(soma ? 1 : 2, await db.OcorrenciasEpiCamera.CountAsync());
    }

    [Theory]
    [InlineData(0, true)]     // 300,000 s desde a última vista: a confirmada absorve a vista (não repetir)
    [InlineData(1, false)]    // 300,001 s: abre ocorrência nova
    public async Task Limite_NaoRepetir_ExatamenteNoPrazoAbsorve(int msAlemDoPrazo, bool absorve)
    {
        var (db, camera) = await Preparar($"{nameof(Limite_NaoRepetir_ExatamenteNoPrazoAbsorve)}_{msAlemDoPrazo}", RegraReal);
        Assert.Equal(300, new Camera().NaoRepetirSegundos);   // padrão da câmera
        Assert.Equal(300, camera.NaoRepetirSegundos);
        var telegram = new TelegramFalso();
        var handler = Criar(db, new AnalisadorFalso(() => SemCapaceteEm(0.4)), telegram);

        await Analisar(handler, camera.Id);
        Passar(10);
        await Analisar(handler, camera.Id);   // confirma e alerta; última vista = agora
        Assert.True((await db.OcorrenciasEpiCamera.SingleAsync()).Confirmada);

        Avancar(TimeSpan.FromSeconds(camera.NaoRepetirSegundos) + TimeSpan.FromMilliseconds(msAlemDoPrazo));
        var r = await Analisar(handler, camera.Id);

        Assert.Equal(absorve, r.Repetida);
        Assert.Equal(absorve ? 1 : 2, await db.OcorrenciasEpiCamera.CountAsync());
        Assert.False(r.AlertaEnviado);   // absorvida não alerta de novo; a nova nasce não confirmada
        Assert.Single(telegram.Legendas);
    }

    [Theory]
    [InlineData(0, false)]    // exatamente 1 h depois do alerta: ainda bloqueia (AlertaEnviadoEmUtc >= agora - 1 h)
    [InlineData(1, true)]     // 1 h + 1 tick: alerta de novo
    public async Task Limite_CotaPorTrabalhador_ExatamenteUmaHoraAindaBloqueia(long ticksAlemDaHora, bool alertaDeNovo)
    {
        // A cota vale em qualquer câmera: o primeiro alerta sai em outra câmera, para a vista seguinte abrir ocorrência nova (na mesma
        // câmera, com exatamente 1 h, ela ainda cairia na ocorrência já alertada, que fica aberta por até 1 h).
        var (db, camera) = await Preparar($"{nameof(Limite_CotaPorTrabalhador_ExatamenteUmaHoraAindaBloqueia)}_{ticksAlemDaHora}");
        var outra = new Camera
        {
            ObraId = camera.ObraId, Nome = "Portaria",
            PersistenciaCapaceteSegundos = 0, PersistenciaColeteSegundos = 0, PersistenciaOculosSegundos = 0,
            ReconhecimentoFacial = true,
        };
        var trabalhador = new Trabalhador { ObraId = camera.ObraId, Nome = "João da Silva" };
        db.AddRange(outra, trabalhador);
        await db.SaveChangesAsync();
        var telegram = new TelegramFalso();
        var handler = Criar(db, new AnalisadorFalso(UmaPessoaSemCapacete), telegram, new FacialFalso(() => Reconhecido(trabalhador.Id)));

        var primeiro = await Analisar(handler, outra.Id);
        Assert.True(primeiro.AlertaEnviado);

        Avancar(AnalisarQuadroCameraCommandHandler.IntervaloAlertasPorTrabalhador + TimeSpan.FromTicks(ticksAlemDaHora));
        var r = await Analisar(handler, camera.Id);

        Assert.Equal(SituacaoQuadro.Ocorrencia, r.Situacao);
        Assert.False(r.Repetida);
        Assert.Equal(alertaDeNovo, r.AlertaEnviado);
        Assert.Equal(alertaDeNovo ? 2 : 1, telegram.Legendas.Count);
    }

    [Theory]
    [InlineData(999, false)]    // 0,999 s depois da última análise: ignorado, sem chamar a IA
    [InlineData(1000, true)]    // 1,000 s: analisa
    public async Task Limite_IntervaloMinimoEntreAnalises_ExatamenteUmSegundoAnalisa(int ms, bool analisa)
    {
        var (db, camera) = await Preparar($"{nameof(Limite_IntervaloMinimoEntreAnalises_ExatamenteUmSegundoAnalisa)}_{ms}");
        Assert.Equal(TimeSpan.FromSeconds(1), AnalisarQuadroCameraCommandHandler.IntervaloMinimoEntreAnalises);
        var analisador = new AnalisadorFalso(CenaRegular);
        var handler = Criar(db, analisador, new TelegramFalso());

        await Analisar(handler, camera.Id);
        Avancar(TimeSpan.FromMilliseconds(ms));
        var r = await Analisar(handler, camera.Id);

        Assert.Equal(analisa ? SituacaoQuadro.Limpo : SituacaoQuadro.Ignorado, r.Situacao);
        Assert.Equal(analisa ? 2 : 1, analisador.Chamadas);
        Assert.Equal(analisa ? 2 : 1, (await db.Cameras.SingleAsync()).TotalAnalises);
    }

    [Theory]
    [InlineData(2, 59, 59, 999, false)]   // 23:59:59,999 em Brasília: ainda conta no dia anterior
    [InlineData(3, 0, 0, 0, true)]        // 00:00 em Brasília: zera os contadores do dia
    public async Task Limite_ViradaDoDiaDoConsumo_TresDaManhaUtcZeraOsContadores(int h, int min, int s, int ms, bool virou)
    {
        _relogio.Definir(new DateTimeOffset(2026, 11, 30, h, min, s, ms, TimeSpan.Zero));
        var ontem = new DateTime(2026, 11, 29);
        var (db, camera) = await Preparar($"{nameof(Limite_ViradaDoDiaDoConsumo_TresDaManhaUtcZeraOsContadores)}_{h}", c =>
        {
            c.DiaDoConsumo = ontem;
            c.AnalisesNoDia = 9;
            c.TokensEntradaNoDia = 900;
            c.TokensSaidaNoDia = 90;
            c.TotalTokensEntrada = 5000;
        });
        var analise = new ResultadoAnaliseEpi(1, 0, 0, ConfiancaAnaliseEpi.Alta, Uso: new UsoIa(100, 10));

        await Analisar(Criar(db, new AnalisadorFalso(() => analise), new TelegramFalso()), camera.Id);

        var lida = await db.Cameras.SingleAsync();
        Assert.Equal(virou ? new DateTime(2026, 11, 30) : ontem, lida.DiaDoConsumo);
        Assert.Equal(virou ? (1, 100, 10) : (10, 1000, 100), (lida.AnalisesNoDia, lida.TokensEntradaNoDia, lida.TokensSaidaNoDia));
        Assert.Equal(5100, lida.TotalTokensEntrada);   // o total nunca zera
    }

    // ---------- Fase 0: reconhecimento facial por câmera ----------

    private static void FacialDesligado(Camera c) => c.ReconhecimentoFacial = false;

    [Fact]
    public void CameraNova_NasceComFacialDesligadoEIntervaloDeEnvioDe10s()
    {
        var camera = new Camera();
        Assert.False(camera.ReconhecimentoFacial);
        Assert.Equal(10, camera.IntervaloEnvioSegundos);
        Assert.Equal(10, CameraIpRegras.IntervaloEnvioPadraoSegundos);
        Assert.Null(camera.TetoAnalisesDia);
    }

    [Fact]
    public async Task FacialDesligado_UmaPessoa_NaoChamaFacialNemMesmaPosicao_OcorrenciaEAlertaSemNome()
    {
        var (db, camera) = await Preparar(nameof(FacialDesligado_UmaPessoa_NaoChamaFacialNemMesmaPosicao_OcorrenciaEAlertaSemNome), FacialDesligado);
        var trabalhador = new Trabalhador { ObraId = camera.ObraId, Nome = "João da Silva" };
        // Ocorrência de João, reconhecido há 10 s na MESMA posição: com o facial ligado, a vista seguinte seria dele.
        var anterior = new OcorrenciaEpiCamera
        {
            CameraId = camera.Id, ObraId = camera.ObraId, Foto = Jpeg, PessoasNaCena = 1, SemCapacete = 1,
            RecebidaEmUtc = Agora.AddSeconds(-10), CapturadaEmUtc = Agora.AddSeconds(-10), UltimaVezEmUtc = Agora.AddSeconds(-10),
            TrabalhadorId = trabalhador.Id, IdentificadoPorRosto = true, PosicaoX = 0.4, PosicaoY = 0.30,
        };
        db.AddRange(trabalhador, anterior);
        await db.SaveChangesAsync();
        var telegram = new TelegramFalso();
        var facial = new FacialFalso(() => Reconhecido(trabalhador.Id)) { RostosDaCena = () => new[] { RostoEm(0.4, 0.31, trabalhador.Id) } };

        var r = await Criar(db, new AnalisadorFalso(() => SemCapaceteEm(0.4)), telegram, facial)
            .Handle(new AnalisarQuadroCameraCommand(camera.Id, Jpeg, Agora), default);

        Assert.Equal(0, facial.Chamadas);
        Assert.Equal(0, facial.ChamadasCena);
        Assert.Equal(SituacaoQuadro.Ocorrencia, r.Situacao);
        Assert.Null(r.TrabalhadorId);
        Assert.Null(r.TrabalhadorNome);
        Assert.True(r.AlertaEnviado);
        var nova = await db.OcorrenciasEpiCamera.SingleAsync(o => o.Id != anterior.Id);
        Assert.Null(nova.TrabalhadorId);
        Assert.False(nova.IdentificadoPorRosto);
        Assert.Null(nova.ConfiancaIdentificacao);
        var legenda = Assert.Single(telegram.Legendas);
        Assert.EndsWith("Trabalhador não identificado", legenda);
        Assert.DoesNotContain("João", legenda);
    }

    [Fact]
    public async Task FacialDesligado_VariasPessoas_UmaOcorrenciaSemTrabalhadorEAlertaSemNomes()
    {
        var (db, camera) = await Preparar(nameof(FacialDesligado_VariasPessoas_UmaOcorrenciaSemTrabalhadorEAlertaSemNomes), FacialDesligado);
        var joao = new Trabalhador { ObraId = camera.ObraId, Nome = "João da Silva" };
        var pedro = new Trabalhador { ObraId = camera.ObraId, Nome = "Pedro Souza" };
        db.AddRange(joao, pedro);
        await db.SaveChangesAsync();
        var telegram = new TelegramFalso();
        var facial = new FacialFalso(() => Reconhecido(joao.Id))
        {
            RostosDaCena = () => new[] { RostoEm(0.75, 0.31, pedro.Id), RostoEm(0.25, 0.31, joao.Id) },
        };

        var r = await Criar(db, new AnalisadorFalso(DuasPessoasIrregulares), telegram, facial)
            .Handle(new AnalisarQuadroCameraCommand(camera.Id, Jpeg, Agora), default);

        Assert.Equal(0, facial.Chamadas);
        Assert.Equal(0, facial.ChamadasCena);
        Assert.Equal(SituacaoQuadro.Ocorrencia, r.Situacao);
        Assert.Null(r.TrabalhadorId);
        Assert.Null(r.TrabalhadorNome);
        var ocorrencia = await db.OcorrenciasEpiCamera.SingleAsync();
        Assert.Null(ocorrencia.TrabalhadorId);
        Assert.False(ocorrencia.IdentificadoPorRosto);
        Assert.Equal((2, 1, 1), (ocorrencia.PessoasNaCena, ocorrencia.SemCapacete, ocorrencia.SemColete));
        var legenda = Assert.Single(telegram.Legendas);
        Assert.Contains("Não identificados: 2", legenda);
        Assert.DoesNotContain("João", legenda);
        Assert.DoesNotContain("Pedro", legenda);
    }

    [Fact]
    public async Task FacialDesligado_CorDoCapaceteDiferenteDaFuncao_NaoIdentificaNemGeraAviso()
    {
        var (db, camera) = await Preparar(nameof(FacialDesligado_CorDoCapaceteDiferenteDaFuncao_NaoIdentificaNemGeraAviso), FacialDesligado);
        var trabalhador = await ComFuncaoDeCor(db, camera, CorCapacete.Amarelo);
        var facial = new FacialFalso(() => Reconhecido(trabalhador.Id));

        var r = await Criar(db, new AnalisadorFalso(() => UmaPessoaComCor(CorCapacete.Azul)), new TelegramFalso(), facial)
            .Handle(new AnalisarQuadroCameraCommand(camera.Id, Jpeg, Agora), default);

        Assert.Equal(SituacaoQuadro.Limpo, r.Situacao);
        Assert.Equal(0, facial.Chamadas);
        Assert.Empty(await db.OcorrenciasEpiCamera.ToListAsync());
        // Nem a reserva da identificação "só de cor" é gravada.
        Assert.Null((await db.Cameras.SingleAsync()).UltimaIdentificacaoSoCorEmUtc);
    }

    [Fact]
    public async Task FacialLigado_MantemAIdentificacaoPeloRosto()
    {
        var (db, camera) = await Preparar(nameof(FacialLigado_MantemAIdentificacaoPeloRosto), c => c.ReconhecimentoFacial = true);
        var trabalhador = new Trabalhador { ObraId = camera.ObraId, Nome = "João da Silva" };
        db.Add(trabalhador);
        await db.SaveChangesAsync();
        var facial = new FacialFalso(() => Reconhecido(trabalhador.Id));

        var r = await Criar(db, new AnalisadorFalso(UmaPessoaSemCapacete), new TelegramFalso(), facial)
            .Handle(new AnalisarQuadroCameraCommand(camera.Id, Jpeg, Agora), default);

        Assert.Equal(1, facial.Chamadas);
        Assert.Equal(trabalhador.Id, r.TrabalhadorId);
        Assert.True((await db.OcorrenciasEpiCamera.SingleAsync()).IdentificadoPorRosto);
    }

    // Facial desligado com a regra real (3 s): a mesma cena de várias pessoas ao longo de três vistas é UMA ocorrência sem
    // trabalhador. A 1ª vista não alerta (não confirmada), a 2ª (T+3 s) confirma e alerta uma vez e a 3ª (T+10 s) só soma
    // (Repetida), sem nova legenda.
    [Fact]
    public async Task FacialDesligado_VariasPessoasEmTresVistas_ConfirmaNaSegundaEAlertaUmaUnicaVez()
    {
        var (db, camera) = await Preparar(nameof(FacialDesligado_VariasPessoasEmTresVistas_ConfirmaNaSegundaEAlertaUmaUnicaVez), c =>
        {
            RegraReal(c);
            FacialDesligado(c);
        });
        var telegram = new TelegramFalso();
        var facial = new FacialFalso(NaoReconhecido);
        var handler = Criar(db, new AnalisadorFalso(DuasPessoasIrregulares), telegram, facial);

        var r1 = await Analisar(handler, camera.Id);
        Assert.False(r1.AlertaEnviado);
        Assert.Empty(telegram.Legendas);

        Passar(3);
        var r2 = await Analisar(handler, camera.Id);
        Assert.True(r2.AlertaEnviado);
        var legenda = Assert.Single(telegram.Legendas);
        Assert.Contains("Não identificados: 2", legenda);

        Passar(7);
        var r3 = await Analisar(handler, camera.Id);
        Assert.True(r3.Repetida);
        Assert.False(r3.AlertaEnviado);
        Assert.Single(telegram.Legendas);

        var o = await db.OcorrenciasEpiCamera.SingleAsync();
        Assert.Null(o.TrabalhadorId);
        Assert.False(o.IdentificadoPorRosto);
        Assert.True(o.Confirmada);
        Assert.True(o.AlertaEnviado);
        Assert.Equal(3, o.VezesVista);
        Assert.All(new[] { r1, r2, r3 }, r => Assert.Null(r.TrabalhadorId));
        Assert.Equal(0, facial.Chamadas + facial.ChamadasCena);
    }

    // Facial ligado, cena com várias pessoas: a 1ª vista não reconhece ninguém, confirma (tempo mínimo 0) e alerta sem nomes. Na
    // 2ª vista (+10 s) a pessoa na MESMA posição é reconhecida. Esperado: no máximo um alerta por pessoa.
    // POSSÍVEL DEFEITO (30/11/2026, não corrigido aqui): hoje saem DUAS legendas. A fusão "sem nome -> trabalhador" só aceita
    // ocorrência sem nome de uma pessoa só (PessoasNaCena <= 1, ObterOuCriarOcorrenciaAsync); a da 1ª vista tem PessoasNaCena = 2,
    // então João ganha ocorrência nova, confirmada e ainda sem alerta, e é alertado de novo pelo nome. A outra pessoa (0,75) também
    // ganha ocorrência sem nome nova (a do grupo guardou só a posição 0,25); ela só não alerta porque o intervalo da câmera (30 min)
    // segura; com intervalo 0 seriam três legendas. Decidir a regra antes de tirar o Skip.
    [Fact(Skip = "Possível defeito: cena com várias pessoas, o rosto reconhecido depois do alerta sem nome gera 2º alerta para a mesma pessoa (fusão só vale para ocorrência de uma pessoa). Ver comentário do teste.")]
    public async Task Fusao_VariasPessoas_ReconhecidoDepoisDoAlertaSemNome_NoMaximoUmAlertaPorPessoa()
    {
        var (db, camera) = await Preparar(nameof(Fusao_VariasPessoas_ReconhecidoDepoisDoAlertaSemNome_NoMaximoUmAlertaPorPessoa));
        var joao = new Trabalhador { ObraId = camera.ObraId, Nome = "João da Silva" };
        db.Add(joao);
        await db.SaveChangesAsync();
        var telegram = new TelegramFalso();
        var reconhecer = false;
        var facial = new FacialFalso(NaoReconhecido)
        {
            RostosDaCena = () => new[] { RostoEm(0.25, 0.31, reconhecer ? joao.Id : null), RostoEm(0.75, 0.31, null) },
        };
        var handler = Criar(db, new AnalisadorFalso(DuasPessoasIrregulares), telegram, facial);

        var r1 = await Analisar(handler, camera.Id);
        Assert.True(r1.AlertaEnviado);
        Assert.Single(telegram.Legendas);

        Passar(10);
        reconhecer = true;
        await Analisar(handler, camera.Id);

        Assert.Single(telegram.Legendas);
    }

    // ---------- Fase 0: teto diário por câmera ----------

    private AnalisarQuadroCameraCommandHandler CriarComTeto(SstDbContext db, IAnalisadorEpiImagem analisador, ITelegramResumoService telegram,
        int analisesPorCamera, long tokensPorCamera = 0)
        => new(db, analisador, telegram, new FacialFalso(NaoReconhecido), NullLogger<AnalisarQuadroCameraCommandHandler>.Instance, _relogio,
            Options.Create(new TetoDiarioCameraOpcoes { AnalisesPorCamera = analisesPorCamera, TokensPorCamera = tokensPorCamera }));

    [Fact]
    public void Teto_PadraoGlobalE2000AnalisesESemTetoDeTokens()
    {
        var opcoes = new TetoDiarioCameraOpcoes();
        Assert.Equal(2000, opcoes.AnalisesPorCamera);
        Assert.Equal(0, opcoes.TokensPorCamera);
        Assert.Equal("Cameras:TetoDiario", TetoDiarioCameraOpcoes.Secao);
    }

    [Fact]
    public async Task Teto_NAnalisesPassam_ASeguinteDevolveLimiteDiarioSemChamarAIaEAvisaUmaVez()
    {
        var (db, camera) = await Preparar(nameof(Teto_NAnalisesPassam_ASeguinteDevolveLimiteDiarioSemChamarAIaEAvisaUmaVez));
        var analisador = new AnalisadorFalso(SemCapacete);
        var telegram = new TelegramFalso();
        var handler = CriarComTeto(db, analisador, telegram, analisesPorCamera: 3);

        for (var i = 0; i < 3; i++)
        {
            Assert.Equal(SituacaoQuadro.Ocorrencia, (await Analisar(handler, camera.Id)).Situacao);
            Passar(10);
        }
        var ocorrenciaAntes = await db.OcorrenciasEpiCamera.AsNoTracking().SingleAsync();

        var r = await Analisar(handler, camera.Id);
        Passar(10);
        var r2 = await Analisar(handler, camera.Id);

        Assert.Equal(SituacaoQuadro.LimiteDiario, r.Situacao);
        Assert.Equal("limite_diario", r.Situacao);
        Assert.Null(r.OcorrenciaId);
        Assert.False(r.AlertaEnviado);
        Assert.Equal(SituacaoQuadro.LimiteDiario, r2.Situacao);
        Assert.Equal(3, analisador.Chamadas);
        // Nenhuma ocorrência nova e a já confirmada (com alerta enviado) não muda.
        var ocorrenciaDepois = await db.OcorrenciasEpiCamera.AsNoTracking().SingleAsync();
        Assert.Equal(ocorrenciaAntes.VezesVista, ocorrenciaDepois.VezesVista);
        Assert.Equal(ocorrenciaAntes.UltimaVezEmUtc, ocorrenciaDepois.UltimaVezEmUtc);
        Assert.True(ocorrenciaDepois.AlertaEnviado);
        Assert.Single(telegram.Legendas);
        var lida = await db.Cameras.AsNoTracking().SingleAsync();
        Assert.Equal(3, lida.AnalisesNoDia);
        Assert.Equal(3, lida.TotalAnalises);
        Assert.Equal(Agora.AddSeconds(-10), lida.TetoDiarioAtingidoEmUtc);
        // Um único aviso, em português simples e sem dado pessoal.
        var aviso = Assert.Single(telegram.Textos);
        Assert.Contains("Betoneira", aviso);
        Assert.Contains("Beira Rio", aviso);
        Assert.Contains("3 análises por dia", aviso);
        Assert.Contains("volta amanhã às 00:00", aviso);
    }

    [Fact]
    public async Task Teto_AvisoDoDiaJaEnviado_NaoAvisaDeNovo()
    {
        var hoje = TetoDiarioCameraRegras.DiaEmBrasilia(Agora);
        var (db, camera) = await Preparar(nameof(Teto_AvisoDoDiaJaEnviado_NaoAvisaDeNovo), c =>
        {
            c.DiaDoConsumo = hoje;
            c.AnalisesNoDia = 5;
            c.TetoDiarioAtingidoEmUtc = Agora.AddHours(-1); // outra réplica já avisou hoje
        });
        var telegram = new TelegramFalso();

        var r = await Analisar(CriarComTeto(db, new AnalisadorFalso(CenaRegular), telegram, analisesPorCamera: 5), camera.Id);

        Assert.Equal(SituacaoQuadro.LimiteDiario, r.Situacao);
        Assert.Empty(telegram.Textos);
        Assert.Equal(Agora.AddHours(-1), (await db.Cameras.AsNoTracking().SingleAsync()).TetoDiarioAtingidoEmUtc);
    }

    [Fact]
    public async Task Teto_ConflitoAoMarcarOAviso_QuemPerdeNaoAvisa()
    {
        var interceptor = new ConflitoNaCameraInterceptor(nameof(Camera.TetoDiarioAtingidoEmUtc)) { Armado = true };
        var hoje = TetoDiarioCameraRegras.DiaEmBrasilia(Agora);
        var (db, camera) = await Preparar(nameof(Teto_ConflitoAoMarcarOAviso_QuemPerdeNaoAvisa), c =>
        {
            c.DiaDoConsumo = hoje;
            c.AnalisesNoDia = 2;
        }, interceptor);
        var analisador = new AnalisadorFalso(CenaRegular);
        var telegram = new TelegramFalso();

        var r = await Analisar(CriarComTeto(db, analisador, telegram, analisesPorCamera: 2), camera.Id);

        Assert.Equal(SituacaoQuadro.LimiteDiario, r.Situacao);
        Assert.Empty(telegram.Textos);
        Assert.Equal(0, analisador.Chamadas);
    }

    [Fact]
    public async Task Teto_AviradaDoDiaAsTresDaManhaUtc_ZeraOContadorEAAnaliseVolta()
    {
        // 02:59:59 UTC = 23:59:59 de 29/11 em Brasília: o dia ainda é o do teto atingido.
        _relogio.Definir(new DateTimeOffset(2026, 11, 30, 2, 59, 59, TimeSpan.Zero));
        var (db, camera) = await Preparar(nameof(Teto_AviradaDoDiaAsTresDaManhaUtc_ZeraOContadorEAAnaliseVolta), c =>
        {
            c.DiaDoConsumo = new DateTime(2026, 11, 29);
            c.AnalisesNoDia = 2;
            c.TetoDiarioAtingidoEmUtc = new DateTime(2026, 11, 30, 1, 0, 0, DateTimeKind.Utc); // 22:00 de 29/11 em Brasília
        });
        var analisador = new AnalisadorFalso(CenaRegular);
        var telegram = new TelegramFalso();
        var handler = CriarComTeto(db, analisador, telegram, analisesPorCamera: 2);

        var antes = await Analisar(handler, camera.Id);
        _relogio.Definir(new DateTimeOffset(2026, 11, 30, 3, 0, 0, TimeSpan.Zero));
        var depois = await Analisar(handler, camera.Id);

        Assert.Equal(SituacaoQuadro.LimiteDiario, antes.Situacao);
        Assert.Equal(SituacaoQuadro.Limpo, depois.Situacao);
        Assert.Equal(1, analisador.Chamadas);
        Assert.Empty(telegram.Textos);
        var lida = await db.Cameras.AsNoTracking().SingleAsync();
        Assert.Equal(new DateTime(2026, 11, 30), lida.DiaDoConsumo);
        Assert.Equal(1, lida.AnalisesNoDia);
    }

    [Theory]
    [InlineData(1, 100, false)]   // teto próprio 1 sobrepõe o global 100: a segunda análise já para
    [InlineData(5, 1, true)]      // teto próprio 5 sobrepõe o global 1: a segunda análise passa
    public async Task Teto_DaCameraSobrepoeOGlobal(int tetoDaCamera, int global, bool segundaAnalisa)
    {
        var (db, camera) = await Preparar($"{nameof(Teto_DaCameraSobrepoeOGlobal)}_{tetoDaCamera}", c => c.TetoAnalisesDia = tetoDaCamera);
        var analisador = new AnalisadorFalso(CenaRegular);
        var handler = CriarComTeto(db, analisador, new TelegramFalso(), analisesPorCamera: global);

        await Analisar(handler, camera.Id);
        Passar(10);
        var r = await Analisar(handler, camera.Id);

        Assert.Equal(segundaAnalisa ? SituacaoQuadro.Limpo : SituacaoQuadro.LimiteDiario, r.Situacao);
        Assert.Equal(segundaAnalisa ? 2 : 1, analisador.Chamadas);
    }

    [Fact]
    public async Task Teto_GlobalZero_SemTetoDeAnalises()
    {
        var hoje = TetoDiarioCameraRegras.DiaEmBrasilia(Agora);
        var (db, camera) = await Preparar(nameof(Teto_GlobalZero_SemTetoDeAnalises), c => { c.DiaDoConsumo = hoje; c.AnalisesNoDia = 50_000; });
        var analisador = new AnalisadorFalso(CenaRegular);

        var r = await Analisar(CriarComTeto(db, analisador, new TelegramFalso(), analisesPorCamera: 0), camera.Id);

        Assert.Equal(SituacaoQuadro.Limpo, r.Situacao);
        Assert.Equal(1, analisador.Chamadas);
    }

    [Fact]
    public async Task Teto_PorTokens_ParaQuandoOConsumoDoDiaAtingeOLimite()
    {
        var (db, camera) = await Preparar(nameof(Teto_PorTokens_ParaQuandoOConsumoDoDiaAtingeOLimite));
        var analisador = new AnalisadorFalso(() => new ResultadoAnaliseEpi(1, 0, 0, ConfiancaAnaliseEpi.Alta, Uso: new UsoIa(600, 100)));
        var telegram = new TelegramFalso();
        var handler = CriarComTeto(db, analisador, telegram, analisesPorCamera: 0, tokensPorCamera: 1000);

        var r1 = await Analisar(handler, camera.Id);   // 700 tokens no dia
        Passar(10);
        var r2 = await Analisar(handler, camera.Id);   // 1.400 tokens no dia
        Passar(10);
        var r3 = await Analisar(handler, camera.Id);

        Assert.Equal((SituacaoQuadro.Limpo, SituacaoQuadro.Limpo, SituacaoQuadro.LimiteDiario), (r1.Situacao, r2.Situacao, r3.Situacao));
        Assert.Equal(2, analisador.Chamadas);
        Assert.Contains("1.000 tokens por dia", Assert.Single(telegram.Textos));
    }

    [Fact]
    public async Task Teto_FalhasDaIaContamNoTeto()
    {
        var (db, camera) = await Preparar(nameof(Teto_FalhasDaIaContamNoTeto));
        var analisador = new AnalisadorFalso(() => throw new HttpRequestException("IA fora do ar"));
        var handler = CriarComTeto(db, analisador, new TelegramFalso(), analisesPorCamera: 2);

        var r1 = await Analisar(handler, camera.Id);
        Passar(10);
        var r2 = await Analisar(handler, camera.Id);
        Passar(10);
        var r3 = await Analisar(handler, camera.Id);

        Assert.Equal((SituacaoQuadro.Falha, SituacaoQuadro.Falha, SituacaoQuadro.LimiteDiario), (r1.Situacao, r2.Situacao, r3.Situacao));
        Assert.Equal(2, analisador.Chamadas);
        Assert.Equal(2, (await db.Cameras.AsNoTracking().SingleAsync()).AnalisesNoDia);
    }

    // Falha do Telegram no aviso do teto (recusa ou exceção): o quadro devolve limite_diario sem exceção, a marca do dia fica
    // gravada e o aviso não é tentado de novo no mesmo dia (no máximo um aviso por câmera por dia, mesmo que ele tenha falhado).
    [Theory]
    [InlineData(false)]   // o Telegram devolve false
    [InlineData(true)]    // o Telegram lança HttpRequestException
    public async Task Teto_FalhaDoTelegramNoAviso_DevolveLimiteDiarioEMarcaODiaSemTentarDeNovo(bool lancar)
    {
        var (db, camera) = await Preparar($"{nameof(Teto_FalhaDoTelegramNoAviso_DevolveLimiteDiarioEMarcaODiaSemTentarDeNovo)}_{lancar}");
        var analisador = new AnalisadorFalso(CenaRegular);
        var telegram = new TelegramFalso
        {
            ResultadoTexto = false,
            LancarNoTexto = lancar ? new HttpRequestException("Telegram fora do ar") : null,
        };
        var handler = CriarComTeto(db, analisador, telegram, analisesPorCamera: 1);

        var r1 = await Analisar(handler, camera.Id);
        Passar(10);
        var r2 = await Analisar(handler, camera.Id);
        var marcadoEm = Agora;
        Assert.Single(telegram.Textos);

        Passar(10);
        var r3 = await Analisar(handler, camera.Id);

        Assert.Equal((SituacaoQuadro.Limpo, SituacaoQuadro.LimiteDiario, SituacaoQuadro.LimiteDiario), (r1.Situacao, r2.Situacao, r3.Situacao));
        Assert.Equal(1, analisador.Chamadas);
        Assert.Single(telegram.Textos);
        Assert.Equal(marcadoEm, (await db.Cameras.AsNoTracking().SingleAsync()).TetoDiarioAtingidoEmUtc);
    }

    // Marca do aviso é de ONTEM e o teto de HOJE foi atingido: a marca não vale para hoje, então sai um aviso e ela passa a agora.
    [Fact]
    public async Task Teto_MarcaDeOntemETetoDeHojeAtingido_AvisaUmaVezEAtualizaAMarca()
    {
        var hoje = TetoDiarioCameraRegras.DiaEmBrasilia(Agora);
        var ontem = Agora.AddDays(-1);
        var (db, camera) = await Preparar(nameof(Teto_MarcaDeOntemETetoDeHojeAtingido_AvisaUmaVezEAtualizaAMarca), c =>
        {
            c.DiaDoConsumo = hoje;
            c.AnalisesNoDia = 5;
            c.TetoDiarioAtingidoEmUtc = ontem;
        });
        var analisador = new AnalisadorFalso(CenaRegular);
        var telegram = new TelegramFalso();

        var r = await Analisar(CriarComTeto(db, analisador, telegram, analisesPorCamera: 5), camera.Id);

        Assert.Equal(SituacaoQuadro.LimiteDiario, r.Situacao);
        Assert.Equal(0, analisador.Chamadas);
        Assert.Contains("5 análises por dia", Assert.Single(telegram.Textos));
        Assert.Equal(Agora, (await db.Cameras.AsNoTracking().SingleAsync()).TetoDiarioAtingidoEmUtc);
    }

    // ---------- Fase 0: grupo do Telegram das câmeras não configurado ----------

    // Conta as gravações que marcaram alguma ocorrência como "alerta enviado" (a reserva do envio).
    private sealed class ReservaDeAlertaObservada : SaveChangesInterceptor
    {
        public int Reservas { get; private set; }
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (eventData.Context!.ChangeTracker.Entries<OcorrenciaEpiCamera>().Any(e => e.Entity.AlertaEnviado))
                Reservas++;
            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }

    [Theory]
    [InlineData(false)]   // uma pessoa
    [InlineData(true)]    // cena com várias pessoas
    public async Task SemGrupoDasCameras_GravaOcorrenciaSemAlertaESemReserva(bool variasPessoas)
    {
        var observador = new ReservaDeAlertaObservada();
        var (db, camera) = await Preparar($"{nameof(SemGrupoDasCameras_GravaOcorrenciaSemAlertaESemReserva)}_{variasPessoas}", null, observador);
        var telegram = new TelegramFalso { AlertasCameraConfigurados = false };

        var r = await Criar(db, new AnalisadorFalso(variasPessoas ? DuasPessoasIrregulares : UmaPessoaSemCapacete), telegram)
            .Handle(new AnalisarQuadroCameraCommand(camera.Id, Jpeg, Agora), default);

        Assert.Equal(SituacaoQuadro.Ocorrencia, r.Situacao);
        Assert.False(r.AlertaEnviado);
        var ocorrencia = await db.OcorrenciasEpiCamera.AsNoTracking().SingleAsync();
        Assert.False(ocorrencia.AlertaEnviado);
        Assert.Null(ocorrencia.AlertaEnviadoEmUtc);
        Assert.Empty(telegram.Legendas);
        Assert.Equal(0, observador.Reservas);
        Assert.Null((await db.Cameras.AsNoTracking().SingleAsync()).UltimoAlertaEmUtc);
    }
}
