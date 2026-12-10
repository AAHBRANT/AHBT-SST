using AAHBRANT.SST.Application.Common;
using AAHBRANT.SST.Application.Dds.Queries;
using AAHBRANT.SST.Application.Relatorios;
using AAHBRANT.SST.Application.Tests.TestSupport;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Domain.Enums;
using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Infrastructure.Persistencia;
using AAHBRANT.SST.Infrastructure.Seguranca;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using DdsEntidade = AAHBRANT.SST.Domain.Entidades.Dds;

namespace AAHBRANT.SST.Application.Tests.Relatorios;

public class GerarListasEAgendamentoTests
{
    private sealed class ImagemSimulada : IImagemListaPresencaService
    {
        public List<ListaPresencaDados> Gerados { get; } = new();
        public Func<ListaPresencaDados, Exception?>? Falha { get; init; }

        public byte[] Gerar(ListaPresencaDados dados)
        {
            Gerados.Add(dados);
            if (Falha?.Invoke(dados) is { } ex) throw ex;
            return new byte[] { 0x89, 0x50, 0x4E, 0x47 };
        }
    }

    private sealed class PublicadorSimulado : IPublicadorRelatorio
    {
        public List<NovoRelatorio> Publicados { get; } = new();
        public Task<Guid?> PublicarAsync(NovoRelatorio relatorio, CancellationToken ct = default)
        {
            Publicados.Add(relatorio);
            return Task.FromResult<Guid?>(Guid.NewGuid());
        }
    }

    private static ListaPresencaDados Dados(Guid ddsId, int total = 5) => new(
        ddsId, "Obra Sul", new DateTime(2026, 10, 7), null, new DateTime(2026, 10, 8, 8, 0, 0), total,
        Enumerable.Range(0, total).Select(i => new PresencaLinha($"P{i}", $"{i}", null)).ToList(), Array.Empty<AusenteLinha>(),
        null, null, null, null, null);

    private static async Task<(SstDbContext Db, Obra Obra, Guid ResponsavelId)> NovoBanco()
    {
        var db = DbContextFactory.Criar();
        var obra = new Obra { Nome = "Obra Sul", Codigo = "S" };
        var usuario = new Usuario { Nome = "R", Email = "r@example.test" };
        db.AddRange(obra, usuario);
        await db.SaveChangesAsync();
        return (db, obra, usuario.Id);
    }

    private static DdsEntidade NovoDds(Obra obra, Guid responsavel, DateTime data, StatusDds status = StatusDds.Concluido, bool semExpediente = false) => new()
    {
        ObraId = obra.Id, ResponsavelUsuarioId = responsavel, Data = data, Status = status, SemExpediente = semExpediente,
    };

    private static GerarListasDePresencaCommandHandler Criar(SstDbContext db, PublicadorSimulado publicador, Func<object, object?>? responder = null) =>
        Criar(db, publicador, new MediatorSimulado(responder ?? RespostaPadrao));

    private static object? RespostaPadrao(object r) => r switch
    {
        ConstruirListaPresencaQuery q => Dados(q.DdsId),
        ExportarDdsPdfQuery => new byte[] { 0x25, 0x50, 0x44, 0x46 },
        _ => null,
    };

    private static GerarListasDePresencaCommandHandler Criar(
        SstDbContext db, IPublicadorRelatorio publicador, MediatorSimulado mediator,
        ConfrontoPontoOpcoes? opcoes = null, PontoGrhSimulado? ponto = null, TelegramSimulado? telegram = null,
        LoggerSimulado<GerarListasDePresencaCommandHandler>? logger = null, ImagemSimulada? imagem = null,
        ControleFalhasListaPresenca? falhas = null) =>
        new(db, mediator, imagem ?? new ImagemSimulada(), publicador, ponto ?? new PontoGrhSimulado(), new CpfHashService(),
            telegram ?? new TelegramSimulado(), Options.Create(opcoes ?? new ConfrontoPontoOpcoes()),
            falhas ?? new ControleFalhasListaPresenca(),
            logger ?? (Microsoft.Extensions.Logging.ILogger<GerarListasDePresencaCommandHandler>)NullLogger<GerarListasDePresencaCommandHandler>.Instance);

    [Fact]
    public async Task PublicaSoOsDdsEncerradosComExpedienteEAindaNaoInformados()
    {
        var (db, obra, resp) = await NovoBanco();
        var hoje = FusoBrasilia.Hoje();
        var ontem = NovoDds(obra, resp, hoje.AddDays(-1));
        var jaInformado = NovoDds(obra, resp, hoje.AddDays(-1));
        var emAndamento = NovoDds(obra, resp, hoje, StatusDds.EmAndamento);
        var semExpediente = NovoDds(obra, resp, hoje.AddDays(-1), semExpediente: true);
        db.AddRange(ontem, jaInformado, emAndamento, semExpediente);
        db.RelatoriosGerados.Add(new RelatorioGerado { ChaveUnica = GerarListasDePresencaCommandHandler.ChaveDoDds(jaInformado.Id), Titulo = "x", Resumo = "x", GeradoEm = DateTime.UtcNow });
        await db.SaveChangesAsync();
        var publicador = new PublicadorSimulado();

        var quantos = await Criar(db, publicador).Handle(new GerarListasDePresencaCommand(), CancellationToken.None);

        Assert.Equal(1, quantos);
        var publicado = Assert.Single(publicador.Publicados);
        Assert.Equal(ontem.Id, publicado.ReferenciaId);
        Assert.Equal(obra.Id, publicado.ObraId);
        Assert.Equal(TipoRelatorio.ListaPresencaDds, publicado.Tipo);
        Assert.Equal($"dds:{ontem.Id}", publicado.ChaveUnica);
        Assert.NotNull(publicado.Pdf);
        Assert.StartsWith("Lista-de-Presenca_ObraSul_", publicado.PdfNome);
    }

    [Fact]
    public async Task APartirDeAgora_OHistoricoAntigoNaoInundaOChat()
    {
        var (db, obra, resp) = await NovoBanco();
        var hoje = FusoBrasilia.Hoje();
        var antigo = NovoDds(obra, resp, hoje.AddDays(-30));
        var anteontem = NovoDds(obra, resp, hoje.AddDays(-2));
        var ontem = NovoDds(obra, resp, hoje.AddDays(-1));
        db.AddRange(antigo, anteontem, ontem);
        await db.SaveChangesAsync();
        var publicador = new PublicadorSimulado();

        await Criar(db, publicador).Handle(new GerarListasDePresencaCommand(), CancellationToken.None);

        // Sem execução anterior, o corte é o dia anterior a hoje.
        Assert.Equal(new[] { ontem.Id }, publicador.Publicados.Select(p => p.ReferenciaId!.Value));
    }

    [Fact]
    public async Task DepoisDoPrimeiroDisparo_ODiaAnteriorAoPrimeiroDisparoContinuaValendo()
    {
        var (db, obra, resp) = await NovoBanco();
        var hoje = FusoBrasilia.Hoje();
        db.ExecucoesRelatorioAgendado.Add(new ExecucaoRelatorioAgendado { Tipo = TipoRelatorio.ListaPresencaDds, Data = hoje.AddDays(-5), ExecutadoEm = DateTime.UtcNow });
        var antesDoCorte = NovoDds(obra, resp, hoje.AddDays(-7));
        var noCorte = NovoDds(obra, resp, hoje.AddDays(-6)); // dia anterior ao primeiro disparo
        db.AddRange(antesDoCorte, noCorte);
        await db.SaveChangesAsync();
        var publicador = new PublicadorSimulado();

        await Criar(db, publicador).Handle(new GerarListasDePresencaCommand(), CancellationToken.None);

        Assert.Equal(new[] { noCorte.Id }, publicador.Publicados.Select(p => p.ReferenciaId!.Value));
    }

    [Fact]
    public async Task DdsSemNinguem_NaoGeraRelatorio()
    {
        var (db, obra, resp) = await NovoBanco();
        db.Add(NovoDds(obra, resp, FusoBrasilia.Hoje().AddDays(-1)));
        await db.SaveChangesAsync();
        var publicador = new PublicadorSimulado();

        var quantos = await Criar(db, publicador, r => r is ConstruirListaPresencaQuery q ? Dados(q.DdsId, total: 0) : new byte[] { 1 })
            .Handle(new GerarListasDePresencaCommand(), CancellationToken.None);

        Assert.Equal(0, quantos);
        Assert.Empty(publicador.Publicados);
    }

    [Fact]
    public async Task UmDdsComProblema_NaoImpedeOsOutros()
    {
        var (db, obra, resp) = await NovoBanco();
        var hoje = FusoBrasilia.Hoje();
        var quebrado = NovoDds(obra, resp, hoje.AddDays(-1));
        var bom = NovoDds(obra, resp, hoje.AddDays(-1));
        db.AddRange(quebrado, bom);
        await db.SaveChangesAsync();
        var publicador = new PublicadorSimulado();

        var quantos = await Criar(db, publicador, r => r switch
        {
            ConstruirListaPresencaQuery q when q.DdsId == quebrado.Id => throw new InvalidOperationException("dado inconsistente"),
            ConstruirListaPresencaQuery q => Dados(q.DdsId),
            _ => new byte[] { 1 },
        }).Handle(new GerarListasDePresencaCommand(), CancellationToken.None);

        Assert.Equal(1, quantos);
        Assert.Equal(bom.Id, Assert.Single(publicador.Publicados).ReferenciaId);
    }

    [Theory]
    [InlineData(1, "1 min")]
    [InlineData(39, "39 min")]
    [InlineData(60, "1h00")]
    [InlineData(112, "1h52")]
    public void FormataADuracao(int minutos, string esperado) =>
        Assert.Equal(esperado, GerarListasDePresencaCommandHandler.FormatarDuracao(minutos));

    [Fact]
    public void ResumoEmTexto_TemPresentesAusentesEDuracao()
    {
        var dados = Dados(Guid.NewGuid(), 28) with
        {
            Ausentes = new[] { new AusenteLinha("A", "1", 1), new AusenteLinha("B", "2", 3) }, DuracaoMinutos = 39,
        };

        var texto = GerarListasDePresencaCommandHandler.Resumo(dados);

        Assert.Equal("Presença do DDS, Obra Sul, quarta 07/10: 28 de 28 presentes, 2 ausentes. Duração do DDS: 39 min.", texto);
    }

    // ---- agendamento das 08:00 ----

    private static ExecutarRelatoriosAgendadosCommandHandler Agendador(SstDbContext db, MediatorSimulado mediator, ConfrontoPontoOpcoes? opcoes = null,
        LoggerSimulado<ExecutarRelatoriosAgendadosCommandHandler>? logger = null, TelegramSimulado? telegram = null) =>
        new(db, mediator, Options.Create(opcoes ?? new ConfrontoPontoOpcoes()), telegram ?? new TelegramSimulado(),
            logger ?? (Microsoft.Extensions.Logging.ILogger<ExecutarRelatoriosAgendadosCommandHandler>)NullLogger<ExecutarRelatoriosAgendadosCommandHandler>.Instance);

    private static MediatorSimulado Gerador(int publicados = 3) => new(r => r is GerarListasDePresencaCommand ? publicados : null);

    private static readonly DateTime Hoje = new(2026, 10, 8);

    [Fact]
    public async Task Antes_Das_0800_NaoFazNada()
    {
        var (db, _, _) = await NovoBanco();
        var mediator = Gerador();

        var n = await Agendador(db, mediator).Handle(new ExecutarRelatoriosAgendadosCommand(Hoje.AddHours(7).AddMinutes(59)), CancellationToken.None);

        Assert.Equal(0, n);
        Assert.Empty(mediator.Requisicoes);
        Assert.Empty(db.ExecucoesRelatorioAgendado);
    }

    [Fact]
    public async Task As_0800_Dispara_EAnotaQueHojeJaFoi()
    {
        var (db, _, _) = await NovoBanco();
        var mediator = Gerador(3);

        var n = await Agendador(db, mediator).Handle(new ExecutarRelatoriosAgendadosCommand(Hoje.AddHours(8)), CancellationToken.None);

        Assert.Equal(3, n);
        var execucao = await db.ExecucoesRelatorioAgendado.SingleAsync();
        Assert.Equal((Hoje, 3, TipoRelatorio.ListaPresencaDds), (execucao.Data, execucao.RelatoriosGerados, execucao.Tipo));
    }

    [Fact]
    public async Task NoMesmoDia_NaoDisparaDeNovo()
    {
        var (db, _, _) = await NovoBanco();
        var mediator = Gerador();
        var agendador = Agendador(db, mediator);

        await agendador.Handle(new ExecutarRelatoriosAgendadosCommand(Hoje.AddHours(8).AddMinutes(1)), CancellationToken.None);
        var segunda = await agendador.Handle(new ExecutarRelatoriosAgendadosCommand(Hoje.AddHours(8).AddMinutes(6)), CancellationToken.None);

        Assert.Equal(0, segunda);
        Assert.Single(mediator.Requisicoes);
        Assert.Equal(1, await db.ExecucoesRelatorioAgendado.CountAsync());
    }

    [Fact]
    public async Task SeOWorkerEstavaForaDoAr_RecuperaOAtrasoNoMesmoDia()
    {
        var (db, _, _) = await NovoBanco();
        var mediator = Gerador(2);

        var n = await Agendador(db, mediator).Handle(new ExecutarRelatoriosAgendadosCommand(Hoje.AddHours(15)), CancellationToken.None);

        Assert.Equal(2, n); // voltou às 15:00 e ainda mandou a lista de hoje
    }

    [Fact]
    public async Task NoDiaSeguinte_DisparaDeNovo()
    {
        var (db, _, _) = await NovoBanco();
        var mediator = Gerador();
        var agendador = Agendador(db, mediator);

        await agendador.Handle(new ExecutarRelatoriosAgendadosCommand(Hoje.AddHours(8)), CancellationToken.None);
        await agendador.Handle(new ExecutarRelatoriosAgendadosCommand(Hoje.AddDays(1).AddHours(8)), CancellationToken.None);

        Assert.Equal(2, mediator.Requisicoes.Count);
        Assert.Equal(2, await db.ExecucoesRelatorioAgendado.CountAsync());
    }

    // ---- confronto com o ponto: gatilho após o fechamento ----
    // DDS de 30/11 fechado às 10:00Z = 07:00 de Brasília; com atraso padrão de 300 min, sai a partir das 12:00.

    private static readonly DateTime DiaDds = new(2026, 11, 30);
    private static DateTime Utc(DateTime dia, int hora, int minuto) => DateTime.SpecifyKind(dia.AddHours(hora).AddMinutes(minuto), DateTimeKind.Utc);
    private static DateTime Brasilia(int hora, int minuto) => DiaDds.AddHours(hora).AddMinutes(minuto);
    private static ConfrontoPontoOpcoes Ligado(DateTime? inicioEm = null) => new() { Habilitado = true, InicioEm = inicioEm };

    // DDS concluído com um convocado (sem isso o gatilho novo nem considera o DDS).
    private static async Task<DdsEntidade> NovoDdsFechado(SstDbContext db, Obra obra, Guid responsavel, DateTime data, DateTime? encerradoUtc)
    {
        var dds = NovoDds(obra, responsavel, data);
        dds.EncerradoEm = encerradoUtc;
        var convocado = new Trabalhador { Nome = $"Convocado {Guid.NewGuid():N}"[..14], Matricula = Guid.NewGuid().ToString("N")[..6], ObraId = obra.Id };
        db.AddRange(dds, convocado);
        db.DdsFuncionariosSelecionados.Add(new DdsFuncionarioSelecionado { DdsId = dds.Id, TrabalhadorId = convocado.Id });
        await db.SaveChangesAsync();
        return dds;
    }

    // Mediador com os handlers reais de montagem (ConstruirListaPresencaQuery e ObterDdsDetalheQuery).
    private static MediatorSimulado MediadorReal(SstDbContext db, PontoGrhSimulado ponto, ConfrontoPontoOpcoes opcoes)
    {
        MediatorSimulado mediator = null!;
        mediator = new MediatorSimulado(r => r switch
        {
            ConstruirListaPresencaQuery q => new ConstruirListaPresencaQueryHandler(mediator, db, ponto, new CpfHashService(), Options.Create(opcoes),
                NullLogger<ConstruirListaPresencaQueryHandler>.Instance).Handle(q, CancellationToken.None).GetAwaiter().GetResult(),
            ObterDdsDetalheQuery q => new ObterDdsDetalheQueryHandler(db).Handle(q, CancellationToken.None).GetAwaiter().GetResult(),
            ExportarDdsPdfQuery => new byte[] { 0x25, 0x50, 0x44, 0x46 },
            _ => null,
        });
        return mediator;
    }

    // Posição padrão 12:00: cobre DDS fechados até 07:55 (fim + latência de 245 min).
    private static PontoGrhSimulado PontoComBatidas(int horaPosicao = 12, int minutoPosicao = 0) => new()
    {
        Responder = data => new PontoDiaGrhResultado(
            new[] { new EntradaPontoGrhDto("12345678909", data, data.ToDateTime(new TimeOnly(6, 50)), false, SituacaoDiaPonto.Trabalhado) },
            data.ToDateTime(new TimeOnly(horaPosicao, minutoPosicao))),
    };

    private static GerarListasDePresencaCommand AposFechamento(DateTime agora) => new(agora, GatilhoListaPresenca.AposFechamento);

    [Fact]
    public async Task GatilhoAposFechamento_PublicaSoDepoisDoFechamentoMaisOAtraso_ComConfronto()
    {
        var (db, obra, resp) = await NovoBanco();
        var dds = await NovoDdsFechado(db, obra, resp, DiaDds, Utc(DiaDds, 10, 0));
        var publicador = new PublicadorSimulado();
        var mediator = new MediatorSimulado(RespostaPadrao);
        var handler = Criar(db, publicador, mediator, Ligado());

        var antes = await handler.Handle(AposFechamento(Brasilia(11, 59)), CancellationToken.None);
        var depois = await handler.Handle(AposFechamento(Brasilia(12, 0)), CancellationToken.None);

        Assert.Equal((0, 1), (antes, depois));
        Assert.Equal(dds.Id, Assert.Single(publicador.Publicados).ReferenciaId);
        var consulta = Assert.Single(mediator.Requisicoes.OfType<ConstruirListaPresencaQuery>());
        Assert.True(consulta.ComConfrontoPonto);
        Assert.NotNull(consulta.LeitorPonto);
    }

    [Fact]
    public async Task FlagDesligada_ComportamentoAntigo_SemGatilhoNovoESemChamarOGrh()
    {
        var (db, obra, resp) = await NovoBanco();
        var dds = await NovoDdsFechado(db, obra, resp, DiaDds, Utc(DiaDds, 10, 0));
        var ponto = PontoComBatidas();
        var opcoes = new ConfrontoPontoOpcoes(); // Habilitado = false
        var publicador = new PublicadorSimulado();
        var mediator = MediadorReal(db, ponto, opcoes);
        var handler = Criar(db, publicador, mediator, opcoes, ponto);

        var aposFechamento = await handler.Handle(AposFechamento(Brasilia(23, 0)), CancellationToken.None);
        var diario = await handler.Handle(new GerarListasDePresencaCommand(Brasilia(8, 0).AddDays(1)), CancellationToken.None);

        Assert.Equal((0, 1), (aposFechamento, diario));
        Assert.Empty(ponto.Consultas);
        Assert.Equal(new ConstruirListaPresencaQuery(dds.Id), Assert.Single(mediator.Requisicoes.OfType<ConstruirListaPresencaQuery>()));
        Assert.DoesNotContain("Ponto", Assert.Single(publicador.Publicados).Resumo);
    }

    [Fact]
    public async Task VariosDdsNaRodada_LeOGrhUmaVezPorData()
    {
        var (db, obra, resp) = await NovoBanco();
        var outraObra = new Obra { Nome = "Obra Norte", Codigo = "N" };
        db.Add(outraObra);
        await db.SaveChangesAsync();
        await NovoDdsFechado(db, obra, resp, DiaDds, Utc(DiaDds, 10, 0));
        await NovoDdsFechado(db, outraObra, resp, DiaDds, Utc(DiaDds, 10, 30));
        await NovoDdsFechado(db, obra, resp, DiaDds.AddDays(-1), Utc(DiaDds.AddDays(-1), 10, 0));
        var ponto = PontoComBatidas();
        var publicador = new PublicadorSimulado();

        var n = await Criar(db, publicador, MediadorReal(db, ponto, Ligado()), Ligado(), ponto)
            .Handle(AposFechamento(Brasilia(16, 0)), CancellationToken.None);

        Assert.Equal(3, n);
        Assert.Equal(new[] { DateOnly.FromDateTime(DiaDds.AddDays(-1)), DateOnly.FromDateTime(DiaDds) }, ponto.Consultas.OrderBy(d => d));
        Assert.All(publicador.Publicados, p => Assert.Contains("Ponto x DDS:", p.Resumo));
    }

    // Fechado às 07:00: sai a partir das 12:00 (atraso 300); se o ponto estiver indisponível, espera até as 15:00
    // (EsperaMaximaPontoMinutos 180) e só então publica com o aviso.
    [Fact]
    public async Task GrhFalhando_AdiaAteOLimite_DepoisPublicaComAvisoDeIndisponivel()
    {
        var (db, obra, resp) = await NovoBanco();
        var dds = await NovoDdsFechado(db, obra, resp, DiaDds, Utc(DiaDds, 10, 0));
        var ponto = new PontoGrhSimulado { Falha = new TimeoutException("G-RH fora do ar") };
        var publicador = new PublicadorSimulado();
        var handler = Criar(db, publicador, MediadorReal(db, ponto, Ligado()), Ligado(), ponto);

        var rodadas = new List<int>();
        foreach (var (hora, minuto) in new[] { (12, 0), (13, 30), (14, 55), (15, 0) })
            rodadas.Add(await handler.Handle(AposFechamento(Brasilia(hora, minuto)), CancellationToken.None));

        Assert.Equal(new[] { 0, 0, 0, 1 }, rodadas);
        var publicado = Assert.Single(publicador.Publicados);
        Assert.Equal(dds.Id, publicado.ReferenciaId);
        Assert.EndsWith(" Confronto com o ponto indisponível.", publicado.Resumo);
        Assert.Equal(4, ponto.Consultas.Count); // nova leitura a cada rodada até publicar
    }

    [Fact]
    public async Task GrhVoltaDentroDaEspera_PublicaComConfronto()
    {
        var (db, obra, resp) = await NovoBanco();
        await NovoDdsFechado(db, obra, resp, DiaDds, Utc(DiaDds, 10, 0));
        var ponto = new PontoGrhSimulado
        {
            Falha = new TimeoutException("G-RH fora do ar"),
            Responder = data => PontoComBatidas().Responder!(data),
        };
        var publicador = new PublicadorSimulado();
        var handler = Criar(db, publicador, MediadorReal(db, ponto, Ligado()), Ligado(), ponto);

        var primeira = await handler.Handle(AposFechamento(Brasilia(12, 0)), CancellationToken.None);
        ponto.Falha = null; // o G-RH voltou
        var segunda = await handler.Handle(AposFechamento(Brasilia(12, 5)), CancellationToken.None);

        Assert.Equal((0, 1), (primeira, segunda));
        Assert.Contains("Ponto x DDS:", Assert.Single(publicador.Publicados).Resumo);
    }

    [Fact]
    public async Task PontoDesatualizado_Adia_EAposOLimitePublicaComAviso()
    {
        var (db, obra, resp) = await NovoBanco();
        await NovoDdsFechado(db, obra, resp, DiaDds, Utc(DiaDds, 10, 0)); // fechado 07:00 -> ponto precisa de 11:05
        var ponto = PontoComBatidas(horaPosicao: 10, minutoPosicao: 0);   // ponto parado nas 10:00
        var publicador = new PublicadorSimulado();
        var handler = Criar(db, publicador, MediadorReal(db, ponto, Ligado()), Ligado(), ponto);

        var adiada = await handler.Handle(AposFechamento(Brasilia(12, 0)), CancellationToken.None);
        var noLimite = await handler.Handle(AposFechamento(Brasilia(15, 0)), CancellationToken.None);

        Assert.Equal((0, 1), (adiada, noLimite));
        Assert.EndsWith(" Confronto com o ponto indisponível.", Assert.Single(publicador.Publicados).Resumo);
    }

    [Fact]
    public async Task PontoAtualizado_PublicaNaPrimeiraRodada_ComConfronto()
    {
        var (db, obra, resp) = await NovoBanco();
        await NovoDdsFechado(db, obra, resp, DiaDds, Utc(DiaDds, 10, 0));
        var ponto = PontoComBatidas(horaPosicao: 11, minutoPosicao: 5); // exatamente 07:00 + 245 min
        var publicador = new PublicadorSimulado();

        var n = await Criar(db, publicador, MediadorReal(db, ponto, Ligado()), Ligado(), ponto)
            .Handle(AposFechamento(Brasilia(12, 0)), CancellationToken.None);

        Assert.Equal(1, n);
        Assert.Contains("Ponto x DDS:", Assert.Single(publicador.Publicados).Resumo);
    }

    // ---- A1: listas nominais só para grupo de Telegram dedicado ----

    // R3: sem grupo dedicado o gatilho novo não é usado de jeito nenhum (como a flag desligada).
    [Fact]
    public async Task DestinoDoTelegramNaoDedicado_GatilhoNovoNaoPublica_EODiarioPublicaComoAntes_SemChamarOGrh()
    {
        var (db, obra, resp) = await NovoBanco();
        var a = await NovoDdsFechado(db, obra, resp, DiaDds, Utc(DiaDds, 10, 0));
        var b = await NovoDdsFechado(db, obra, resp, DiaDds, Utc(DiaDds, 10, 20));
        var ponto = PontoComBatidas();
        var publicador = new PublicadorSimulado();
        var mediator = MediadorReal(db, ponto, Ligado());
        var logger = new LoggerSimulado<GerarListasDePresencaCommandHandler>();
        var handler = Criar(db, publicador, mediator, Ligado(), ponto, new TelegramSimulado { DestinoDedicadoParaResumo = false }, logger);

        var aposFechamento = await handler.Handle(AposFechamento(Brasilia(12, 30)), CancellationToken.None);
        var diario = await handler.Handle(new GerarListasDePresencaCommand(Brasilia(8, 0).AddDays(1)), CancellationToken.None);

        Assert.Equal((0, 2), (aposFechamento, diario));
        Assert.Empty(ponto.Consultas);
        Assert.Equal(new[] { new ConstruirListaPresencaQuery(a.Id), new ConstruirListaPresencaQuery(b.Id) },
            mediator.Requisicoes.OfType<ConstruirListaPresencaQuery>());
        Assert.All(publicador.Publicados, p => Assert.DoesNotContain("Ponto", p.Resumo));
        var aviso = Assert.Single(logger.Registros, r => r.Nivel == Microsoft.Extensions.Logging.LogLevel.Warning);
        Assert.Equal(ConfrontoPontoOpcoes.AvisoSemGrupoDedicado, aviso.Mensagem);
    }

    [Fact]
    public async Task DestinoDoTelegramDedicado_PublicaComConfronto()
    {
        var (db, obra, resp) = await NovoBanco();
        await NovoDdsFechado(db, obra, resp, DiaDds, Utc(DiaDds, 10, 0));
        var ponto = PontoComBatidas();
        var publicador = new PublicadorSimulado();

        var n = await Criar(db, publicador, MediadorReal(db, ponto, Ligado()), Ligado(), ponto, new TelegramSimulado { DestinoDedicadoParaResumo = true })
            .Handle(AposFechamento(Brasilia(12, 0)), CancellationToken.None);

        Assert.Equal(1, n);
        Assert.Single(ponto.Consultas);
        Assert.Contains("Ponto x DDS:", Assert.Single(publicador.Publicados).Resumo);
    }

    // ---- B4: vários DDS na mesma obra e dia ----

    [Fact]
    public async Task VariosDdsNaMesmaObraEDia_SoPublicaQuandoTodosEstiveremConcluidos()
    {
        var (db, obra, resp) = await NovoBanco();
        var fechado = await NovoDdsFechado(db, obra, resp, DiaDds, Utc(DiaDds, 10, 0));
        var emAndamento = NovoDds(obra, resp, DiaDds, StatusDds.EmAndamento);
        var excluido = NovoDds(obra, resp, DiaDds, StatusDds.EmAndamento);
        excluido.Ativo = false; // DDS excluído não segura a publicação
        var deOutroDia = NovoDds(obra, resp, DiaDds.AddDays(1), StatusDds.EmAndamento);
        db.AddRange(emAndamento, excluido, deOutroDia);
        await db.SaveChangesAsync();
        var publicador = new PublicadorSimulado();
        var handler = Criar(db, publicador, new MediatorSimulado(RespostaPadrao), Ligado());

        var comOutroAberto = await handler.Handle(AposFechamento(Brasilia(12, 0)), CancellationToken.None);
        emAndamento.Status = StatusDds.Concluido;
        emAndamento.EncerradoEm = Utc(DiaDds, 16, 0); // fechado às 13:00 de Brasília
        await db.SaveChangesAsync();
        var depoisDeFechar = await handler.Handle(AposFechamento(Brasilia(12, 5)), CancellationToken.None);

        Assert.Equal((0, 1), (comOutroAberto, depoisDeFechar));
        Assert.Equal(fechado.Id, Assert.Single(publicador.Publicados).ReferenciaId);
    }

    // ---- B5: filtros do gatilho no banco ----

    [Fact]
    public async Task Gatilho_JanelaDeDias_IgnoraDdsFechadoHaMaisDeSeteDias()
    {
        var (db, obra, resp) = await NovoBanco();
        db.ExecucoesRelatorioAgendado.Add(new ExecucaoRelatorioAgendado { Tipo = TipoRelatorio.ListaPresencaDds, Data = DiaDds.AddDays(-30), ExecutadoEm = DateTime.UtcNow });
        var dentro = await NovoDdsFechado(db, obra, resp, DiaDds.AddDays(-7), Utc(DiaDds.AddDays(-7), 15, 0)); // 12:00 de 7 dias atrás
        await NovoDdsFechado(db, obra, resp, DiaDds.AddDays(-8), Utc(DiaDds.AddDays(-8), 10, 0));
        var mediator = new MediatorSimulado(RespostaPadrao);
        var publicador = new PublicadorSimulado();

        var n = await Criar(db, publicador, mediator, Ligado()).Handle(AposFechamento(Brasilia(12, 0)), CancellationToken.None);

        Assert.Equal(1, n);
        Assert.Equal(new[] { dentro.Id }, mediator.Requisicoes.OfType<ConstruirListaPresencaQuery>().Select(q => q.DdsId));
    }

    [Fact]
    public async Task Gatilho_DdsJaPublicado_NaoEReprocessado()
    {
        var (db, obra, resp) = await NovoBanco();
        var dds = await NovoDdsFechado(db, obra, resp, DiaDds, Utc(DiaDds, 10, 0));
        db.RelatoriosGerados.Add(new RelatorioGerado { ChaveUnica = GerarListasDePresencaCommandHandler.ChaveDoDds(dds.Id), Titulo = "x", Resumo = "x", GeradoEm = DateTime.UtcNow });
        await db.SaveChangesAsync();
        var mediator = new MediatorSimulado(RespostaPadrao);

        var n = await Criar(db, new PublicadorSimulado(), mediator, Ligado()).Handle(AposFechamento(Brasilia(12, 0)), CancellationToken.None);

        Assert.Equal(0, n);
        Assert.Empty(mediator.Requisicoes);
    }

    [Fact]
    public async Task Gatilho_DdsSoComOResponsavelOuAssinaturaCancelada_NaoEConsiderado()
    {
        var (db, obra, resp) = await NovoBanco();
        var tecnico = new Trabalhador { Nome = "Técnico", Matricula = "900", ObraId = obra.Id };
        db.Add(tecnico);
        (await db.Usuarios.FindAsync(resp))!.TrabalhadorId = tecnico.Id;
        // DDS 1: só o responsável assinou e está na lista.
        var soResponsavel = NovoDds(obra, resp, DiaDds);
        soResponsavel.EncerradoEm = Utc(DiaDds, 10, 0);
        var docResponsavel = new DocumentoAssinatura { EntidadeTipo = "Dds", EntidadeId = soResponsavel.Id, Status = StatusDocumentoAssinatura.Finalizado };
        db.AddRange(soResponsavel, docResponsavel);
        db.DocumentoSignatarios.Add(new DocumentoSignatario { DocumentoAssinaturaId = docResponsavel.Id, TrabalhadorId = tecnico.Id, AssinadoEm = Utc(DiaDds, 9, 50) });
        db.DdsFuncionariosSelecionados.Add(new DdsFuncionarioSelecionado { DdsId = soResponsavel.Id, TrabalhadorId = tecnico.Id });
        db.DdsParticipantes.Add(new DdsParticipante { DdsId = soResponsavel.Id, TrabalhadorId = tecnico.Id });
        // DDS 2: a única assinatura de participante está num documento cancelado.
        var cancelado = NovoDds(obra, resp, DiaDds);
        cancelado.EncerradoEm = Utc(DiaDds, 10, 5);
        var participante = new Trabalhador { Nome = "Participante", Matricula = "901", ObraId = obra.Id };
        var docCancelado = new DocumentoAssinatura { EntidadeTipo = "Dds", EntidadeId = cancelado.Id, Status = StatusDocumentoAssinatura.Cancelado };
        db.AddRange(cancelado, participante, docCancelado);
        db.DocumentoSignatarios.Add(new DocumentoSignatario { DocumentoAssinaturaId = docCancelado.Id, TrabalhadorId = participante.Id, AssinadoEm = Utc(DiaDds, 9, 55) });
        await db.SaveChangesAsync();
        var mediator = new MediatorSimulado(RespostaPadrao);

        var n = await Criar(db, new PublicadorSimulado(), mediator, Ligado()).Handle(AposFechamento(Brasilia(12, 30)), CancellationToken.None);

        Assert.Equal(0, n);
        Assert.Empty(mediator.Requisicoes); // nem chega a montar a lista (e a ler o ponto)
    }

    [Fact]
    public async Task DdsVazio_NaoConsultaOGrh()
    {
        var (db, obra, resp) = await NovoBanco();
        var vazio = NovoDds(obra, resp, DiaDds);
        vazio.EncerradoEm = Utc(DiaDds, 10, 0);
        db.Add(vazio);
        await db.SaveChangesAsync();
        var ponto = PontoComBatidas();
        var publicador = new PublicadorSimulado();

        var n = await Criar(db, publicador, MediadorReal(db, ponto, Ligado()), Ligado(), ponto)
            .Handle(AposFechamento(Brasilia(12, 0)), CancellationToken.None);

        Assert.Equal(0, n);
        Assert.Empty(ponto.Consultas);
        Assert.Empty(publicador.Publicados);
    }

    // DDS de 30/11 fechado às 22:00 de Brasília (01:00Z de 01/12): com atraso de 300 min, sai às 03:00 de 01/12.
    [Fact]
    public async Task ViradaDaMeiaNoite_DdsFechadoAs22h_SaiAs03hDoDiaSeguinte()
    {
        var (db, obra, resp) = await NovoBanco();
        var dds = await NovoDdsFechado(db, obra, resp, DiaDds, Utc(DiaDds.AddDays(1), 1, 0));
        var publicador = new PublicadorSimulado();
        var handler = Criar(db, publicador, new MediatorSimulado(RespostaPadrao), Ligado());

        var antes = await handler.Handle(AposFechamento(DiaDds.AddDays(1).AddHours(2).AddMinutes(59)), CancellationToken.None);
        var depois = await handler.Handle(AposFechamento(DiaDds.AddDays(1).AddHours(3)), CancellationToken.None);

        Assert.Equal((0, 1), (antes, depois));
        Assert.Equal(dds.Id, Assert.Single(publicador.Publicados).ReferenciaId);
    }

    // ---- opções ----

    [Fact]
    public async Task AtrasoNegativo_ValeComoZero()
    {
        var (db, obra, resp) = await NovoBanco();
        await NovoDdsFechado(db, obra, resp, DiaDds, Utc(DiaDds, 10, 0)); // 07:00
        var publicador = new PublicadorSimulado();
        var handler = Criar(db, publicador, new MediatorSimulado(RespostaPadrao), new ConfrontoPontoOpcoes { Habilitado = true, AtrasoMinutosAposFechamento = -120 });

        var antes = await handler.Handle(AposFechamento(Brasilia(6, 59)), CancellationToken.None);
        var noFechamento = await handler.Handle(AposFechamento(Brasilia(7, 0)), CancellationToken.None);

        Assert.Equal((0, 1), (antes, noFechamento));
    }

    [Theory]
    [InlineData("AAHBRANT.SST.Api")]
    [InlineData("AAHBRANT.SST.Worker")]
    public void Appsettings_SecaoDoConfronto_PadraoDesligadoComAsChavesNovas(string projeto)
    {
        var raiz = new DirectoryInfo(AppContext.BaseDirectory);
        while (raiz is not null && !Directory.Exists(Path.Combine(raiz.FullName, "src", projeto))) raiz = raiz.Parent;
        Assert.NotNull(raiz);
        var caminho = Path.Combine(raiz!.FullName, "src", projeto, "appsettings.json");
        using var json = System.Text.Json.JsonDocument.Parse(File.ReadAllText(caminho),
            new System.Text.Json.JsonDocumentOptions { CommentHandling = System.Text.Json.JsonCommentHandling.Skip, AllowTrailingCommas = true });
        var valores = new Dictionary<string, string?>();
        void Achatar(System.Text.Json.JsonElement e, string prefixo)
        {
            if (e.ValueKind == System.Text.Json.JsonValueKind.Object)
                foreach (var p in e.EnumerateObject()) Achatar(p.Value, prefixo.Length == 0 ? p.Name : $"{prefixo}:{p.Name}");
            else if (e.ValueKind != System.Text.Json.JsonValueKind.Array)
                valores[prefixo] = e.ValueKind == System.Text.Json.JsonValueKind.Null ? null : e.ToString();
        }
        Achatar(json.RootElement, "");
        var secao = new Microsoft.Extensions.Configuration.ConfigurationBuilder().AddInMemoryCollection(valores).Build()
            .GetSection(ConfrontoPontoOpcoes.Secao);

        var opcoes = Microsoft.Extensions.Configuration.ConfigurationBinder.Get<ConfrontoPontoOpcoes>(secao)!;

        Assert.False(opcoes.Habilitado);
        Assert.Null(opcoes.InicioEm);
        Assert.Equal((300, 10, false), (opcoes.AtrasoMinutosAposFechamento, opcoes.ToleranciaMinutos, opcoes.MostrarDdsAntesDoPonto));
        Assert.Equal((245, 180, 7), (opcoes.LatenciaPontoMinutos, opcoes.EsperaMaximaPontoMinutos, opcoes.JanelaDiasGatilho));
        // As chaves existem de fato no arquivo (não é só o padrão da classe).
        foreach (var chave in new[] { "Habilitado", "InicioEm", "LatenciaPontoMinutos", "EsperaMaximaPontoMinutos", "JanelaDiasGatilho" })
            Assert.True(valores.ContainsKey($"{ConfrontoPontoOpcoes.Secao}:{chave}"), chave);
    }

    // ---- B1: o gatilho novo não derruba a rodada diária ----

    [Fact]
    public async Task Agendador_FalhaNoGatilhoAposFechamento_NaoImpedeARodadaDiaria()
    {
        var (db, _, _) = await NovoBanco();
        var mediator = new MediatorSimulado(r => r switch
        {
            GerarListasDePresencaCommand { Gatilho: GatilhoListaPresenca.AposFechamento } => throw new InvalidOperationException("banco fora"),
            GerarListasDePresencaCommand => 2,
            _ => null,
        });
        var logger = new LoggerSimulado<ExecutarRelatoriosAgendadosCommandHandler>();

        var n = await Agendador(db, mediator, Ligado(), logger).Handle(new ExecutarRelatoriosAgendadosCommand(Hoje.AddHours(8)), CancellationToken.None);

        Assert.Equal(2, n); // só o diário (o gatilho novo contou 0)
        Assert.Equal(new[] { GatilhoListaPresenca.AposFechamento, GatilhoListaPresenca.Diario },
            mediator.Requisicoes.Cast<GerarListasDePresencaCommand>().Select(c => c.Gatilho));
        Assert.Equal(1, await db.ExecucoesRelatorioAgendado.CountAsync());
        var erro = Assert.Single(logger.Registros);
        Assert.Equal(Microsoft.Extensions.Logging.LogLevel.Error, erro.Nivel);
    }

    [Fact]
    public async Task Agendador_CancelamentoNoGatilhoAposFechamento_Propaga()
    {
        var (db, _, _) = await NovoBanco();
        using var cts = new CancellationTokenSource();
        var mediator = new MediatorSimulado(r =>
        {
            cts.Cancel();
            throw new OperationCanceledException(cts.Token);
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            Agendador(db, mediator, Ligado()).Handle(new ExecutarRelatoriosAgendadosCommand(Hoje.AddHours(8)), cts.Token));
    }

    [Fact]
    public async Task DdsSemEncerradoEm_SegueARegraAntiga_EODiarioNaoPegaOsDoGatilhoNovo()
    {
        var (db, obra, resp) = await NovoBanco();
        var antigo = await NovoDdsFechado(db, obra, resp, DiaDds, encerradoUtc: null);
        var novo = await NovoDdsFechado(db, obra, resp, DiaDds, Utc(DiaDds, 10, 0));
        var publicador = new PublicadorSimulado();
        var mediator = new MediatorSimulado(RespostaPadrao);
        var handler = Criar(db, publicador, mediator, Ligado());

        // Às 11:00 do dia seguinte: o diário só pega o antigo; o novo, ainda não publicado, sai pelo gatilho novo.
        var diario = await handler.Handle(new GerarListasDePresencaCommand(Brasilia(11, 0).AddDays(1)), CancellationToken.None);
        var aposFechamento = await handler.Handle(AposFechamento(Brasilia(11, 0).AddDays(1)), CancellationToken.None);

        Assert.Equal((1, 1), (diario, aposFechamento));
        Assert.Equal(new[] { antigo.Id, novo.Id }, publicador.Publicados.Select(p => p.ReferenciaId!.Value));
        var consultas = mediator.Requisicoes.OfType<ConstruirListaPresencaQuery>().ToList();
        Assert.Equal(new[] { false, true }, consultas.Select(q => q.ComConfrontoPonto));
    }

    [Fact]
    public async Task InicioEm_DdsFechadoAntesSegueODiario_EDepoisSegueOGatilhoNovo()
    {
        var (db, obra, resp) = await NovoBanco();
        var inicio = Brasilia(8, 0);
        var antesDoInicio = await NovoDdsFechado(db, obra, resp, DiaDds, Utc(DiaDds, 10, 0));  // 07:00
        var depoisDoInicio = await NovoDdsFechado(db, obra, resp, DiaDds, Utc(DiaDds, 11, 30)); // 08:30
        var publicador = new PublicadorSimulado();
        var handler = Criar(db, publicador, new MediatorSimulado(RespostaPadrao), Ligado(inicio));

        var aposFechamento = await handler.Handle(AposFechamento(Brasilia(13, 30)), CancellationToken.None);
        var diario = await handler.Handle(new GerarListasDePresencaCommand(Brasilia(13, 30)), CancellationToken.None);

        Assert.Equal((1, 1), (aposFechamento, diario));
        Assert.Equal(new[] { depoisDoInicio.Id, antesDoInicio.Id }, publicador.Publicados.Select(p => p.ReferenciaId!.Value));
    }

    [Fact]
    public async Task OMesmoDdsNuncaEPublicadoDuasVezes()
    {
        var (db, obra, resp) = await NovoBanco();
        await NovoDdsFechado(db, obra, resp, DiaDds, Utc(DiaDds, 10, 0));
        var telegram = new TelegramSimulado();
        var publicador = new PublicadorRelatorioService(db, telegram, new SininhoSimulado(), NullLogger<PublicadorRelatorioService>.Instance);
        var handler = Criar(db, publicador, new MediatorSimulado(RespostaPadrao), Ligado());

        var rodadas = new List<int>();
        foreach (var hora in new[] { 12, 13, 14 })
            rodadas.Add(await handler.Handle(AposFechamento(Brasilia(hora, 0)), CancellationToken.None));
        rodadas.Add(await handler.Handle(new GerarListasDePresencaCommand(Brasilia(8, 0).AddDays(1)), CancellationToken.None));

        Assert.Equal(new[] { 1, 0, 0, 0 }, rodadas);
        Assert.Single(telegram.Imagens);
        Assert.Equal(1, await db.RelatoriosGerados.CountAsync());
    }

    [Fact]
    public async Task Agendador_ComConfrontoLigado_RodaOGatilhoNovoEmTodaChamada_EODiarioUmaVezSo()
    {
        var (db, _, _) = await NovoBanco();
        var mediator = Gerador(1);
        var agendador = Agendador(db, mediator, Ligado());

        var madrugada = await agendador.Handle(new ExecutarRelatoriosAgendadosCommand(Hoje.AddHours(4)), CancellationToken.None);
        var oito = await agendador.Handle(new ExecutarRelatoriosAgendadosCommand(Hoje.AddHours(8)), CancellationToken.None);
        var oitoECinco = await agendador.Handle(new ExecutarRelatoriosAgendadosCommand(Hoje.AddHours(8).AddMinutes(5)), CancellationToken.None);

        Assert.Equal((1, 2, 1), (madrugada, oito, oitoECinco));
        var gatilhos = mediator.Requisicoes.Cast<GerarListasDePresencaCommand>().Select(c => c.Gatilho).ToList();
        Assert.Equal(new[]
        {
            GatilhoListaPresenca.AposFechamento,
            GatilhoListaPresenca.AposFechamento, GatilhoListaPresenca.Diario,
            GatilhoListaPresenca.AposFechamento,
        }, gatilhos);
        Assert.Equal(1, await db.ExecucoesRelatorioAgendado.CountAsync());
    }

    [Fact]
    public async Task Agendador_AntesDoInicioEm_FicaComoSeEstivesseDesligado()
    {
        var (db, _, _) = await NovoBanco();
        var mediator = Gerador(1);

        await Agendador(db, mediator, Ligado(inicioEm: Hoje.AddDays(1))).Handle(new ExecutarRelatoriosAgendadosCommand(Hoje.AddHours(9)), CancellationToken.None);

        Assert.Equal(new GerarListasDePresencaCommand(), Assert.Single(mediator.Requisicoes));
    }

    // ---- R1: nunca silenciar um relatório ----

    // Fechado às 07:00: atraso 300 + espera 180 = 15:00. Até lá espera o irmão; depois sai mesmo com ele aberto.
    [Fact]
    public async Task IrmaoAbertoParaSempre_PassadaAEsperaMaxima_PublicaComAContagemNaLegenda()
    {
        var (db, obra, resp) = await NovoBanco();
        var fechado = await NovoDdsFechado(db, obra, resp, DiaDds, Utc(DiaDds, 10, 0));
        db.Add(NovoDds(obra, resp, DiaDds, StatusDds.EmAndamento)); // nunca será concluído
        await db.SaveChangesAsync();
        var publicador = new PublicadorSimulado();
        var imagem = new ImagemSimulada();
        var handler = Criar(db, publicador, new MediatorSimulado(RespostaPadrao), Ligado(), imagem: imagem);

        var rodadas = new List<int>();
        foreach (var (hora, minuto) in new[] { (12, 0), (14, 55), (15, 0) })
            rodadas.Add(await handler.Handle(AposFechamento(Brasilia(hora, minuto)), CancellationToken.None));

        Assert.Equal(new[] { 0, 0, 1 }, rodadas);
        var publicado = Assert.Single(publicador.Publicados);
        Assert.Equal(fechado.Id, publicado.ReferenciaId);
        Assert.EndsWith(" 1 DDS da obra ainda em andamento.", publicado.Resumo);
        Assert.Equal(1, Assert.Single(imagem.Gerados).DdsEmAndamentoNaObra);
    }

    [Fact]
    public async Task IrmaoAberto_EPontoIndisponivel_SaiNoLimiteComOsDoisAvisos()
    {
        var (db, obra, resp) = await NovoBanco();
        await NovoDdsFechado(db, obra, resp, DiaDds, Utc(DiaDds, 10, 0));
        db.Add(NovoDds(obra, resp, DiaDds, StatusDds.EmAndamento));
        await db.SaveChangesAsync();
        var ponto = new PontoGrhSimulado { Falha = new TimeoutException("G-RH fora do ar") };
        var publicador = new PublicadorSimulado();
        var handler = Criar(db, publicador, MediadorReal(db, ponto, Ligado()), Ligado(), ponto);

        var antes = await handler.Handle(AposFechamento(Brasilia(12, 0)), CancellationToken.None);
        var noLimite = await handler.Handle(AposFechamento(Brasilia(15, 0)), CancellationToken.None);

        Assert.Equal((0, 1), (antes, noLimite));
        Assert.EndsWith(" 1 DDS da obra ainda em andamento. Confronto com o ponto indisponível.", Assert.Single(publicador.Publicados).Resumo);
        Assert.Single(ponto.Consultas); // às 12:00 o irmão aberto segurou o DDS antes de ler o ponto
    }

    [Fact]
    public async Task DdsQuePassouDaJanelaSemSair_VoltaAoDiarioSemConfronto_ComAvisoSoComOId()
    {
        var (db, obra, resp) = await NovoBanco();
        db.ExecucoesRelatorioAgendado.Add(new ExecucaoRelatorioAgendado { Tipo = TipoRelatorio.ListaPresencaDds, Data = DiaDds.AddDays(-30), ExecutadoEm = DateTime.UtcNow });
        var orfao = await NovoDdsFechado(db, obra, resp, DiaDds.AddDays(-8), Utc(DiaDds.AddDays(-8), 10, 0));
        var dentroDaJanela = await NovoDdsFechado(db, obra, resp, DiaDds.AddDays(-1), Utc(DiaDds.AddDays(-1), 10, 0));
        var ponto = PontoComBatidas();
        var publicador = new PublicadorSimulado();
        var mediator = new MediatorSimulado(RespostaPadrao);
        var logger = new LoggerSimulado<GerarListasDePresencaCommandHandler>();
        var handler = Criar(db, publicador, mediator, Ligado(), ponto, logger: logger);

        var diario = await handler.Handle(new GerarListasDePresencaCommand(Brasilia(8, 0)), CancellationToken.None);

        Assert.Equal(1, diario);
        Assert.Equal(orfao.Id, Assert.Single(publicador.Publicados).ReferenciaId);
        Assert.Equal(new ConstruirListaPresencaQuery(orfao.Id), Assert.Single(mediator.Requisicoes.OfType<ConstruirListaPresencaQuery>()));
        Assert.Empty(ponto.Consultas);
        Assert.DoesNotContain("Ponto", publicador.Publicados[0].Resumo);
        var aviso = Assert.Single(logger.Registros, r => r.Nivel == Microsoft.Extensions.Logging.LogLevel.Warning);
        Assert.Contains(orfao.Id.ToString(), aviso.Mensagem);
        Assert.DoesNotContain(dentroDaJanela.Id.ToString(), aviso.Mensagem);
        Assert.DoesNotContain("Convocado", aviso.Mensagem);
    }

    [Fact]
    public async Task DdsQuePassouDaJanela_ComFlagDesligada_SaiNoDiarioSemAviso()
    {
        var (db, obra, resp) = await NovoBanco();
        db.ExecucoesRelatorioAgendado.Add(new ExecucaoRelatorioAgendado { Tipo = TipoRelatorio.ListaPresencaDds, Data = DiaDds.AddDays(-30), ExecutadoEm = DateTime.UtcNow });
        await NovoDdsFechado(db, obra, resp, DiaDds.AddDays(-8), Utc(DiaDds.AddDays(-8), 10, 0));
        var logger = new LoggerSimulado<GerarListasDePresencaCommandHandler>();

        var n = await Criar(db, new PublicadorSimulado(), new MediatorSimulado(RespostaPadrao), logger: logger)
            .Handle(new GerarListasDePresencaCommand(Brasilia(8, 0)), CancellationToken.None);

        Assert.Equal(1, n);
        Assert.Empty(logger.Registros);
    }

    // ---- falha persistente na montagem com o confronto ----

    private static ImagemSimulada ImagemQueQuebraComConfronto() =>
        new() { Falha = d => d.Confronto is { Indisponivel: false } ? new InvalidOperationException("falha ao desenhar") : null };

    [Fact]
    public async Task FalhaPersistenteNaMontagem_LimitaAsLeiturasDoGrh_EAposAEsperaPublicaSemConfronto()
    {
        var (db, obra, resp) = await NovoBanco();
        var dds = await NovoDdsFechado(db, obra, resp, DiaDds, Utc(DiaDds, 10, 0));
        var ponto = PontoComBatidas();
        var imagem = ImagemQueQuebraComConfronto();
        var publicador = new PublicadorSimulado();
        var handler = Criar(db, publicador, MediadorReal(db, ponto, Ligado()), Ligado(), ponto, imagem: imagem);

        var rodadas = new List<int>();
        foreach (var (hora, minuto) in new[] { (12, 0), (12, 5), (12, 10), (12, 15), (12, 20), (12, 55), (15, 0) })
            rodadas.Add(await handler.Handle(AposFechamento(Brasilia(hora, minuto)), CancellationToken.None));

        Assert.Equal(new[] { 0, 0, 0, 0, 0, 0, 1 }, rodadas);
        // 3 leituras na primeira hora (limite) + 1 às 15:00, que falha e cai na tentativa sem o confronto.
        Assert.Equal(ControleFalhasListaPresenca.MaximoFalhasPorHora + 1, ponto.Consultas.Count);
        var publicado = Assert.Single(publicador.Publicados);
        Assert.Equal(dds.Id, publicado.ReferenciaId);
        Assert.EndsWith(" Confronto com o ponto indisponível.", publicado.Resumo);
        Assert.Equal(ConfrontoPontoDds.MotivoFalhaNaMontagem, imagem.Gerados[^1].Confronto!.MotivoIndisponivel);
    }

    [Fact]
    public async Task AposAEspera_FalhaComConfronto_TentaUmaVezSemConfrontoNaMesmaRodada()
    {
        var (db, obra, resp) = await NovoBanco();
        var dds = await NovoDdsFechado(db, obra, resp, DiaDds, Utc(DiaDds, 10, 0));
        var ponto = PontoComBatidas();
        var publicador = new PublicadorSimulado();
        var logger = new LoggerSimulado<GerarListasDePresencaCommandHandler>();
        var handler = Criar(db, publicador, MediadorReal(db, ponto, Ligado()), Ligado(), ponto, logger: logger, imagem: ImagemQueQuebraComConfronto());

        var n = await handler.Handle(AposFechamento(Brasilia(15, 0)), CancellationToken.None);

        Assert.Equal(1, n);
        Assert.Single(ponto.Consultas);
        Assert.EndsWith(" Confronto com o ponto indisponível.", Assert.Single(publicador.Publicados).Resumo);
        var aviso = Assert.Single(logger.Registros, r => r.Nivel == Microsoft.Extensions.Logging.LogLevel.Warning);
        Assert.Contains(dds.Id.ToString(), aviso.Mensagem);
        Assert.DoesNotContain("falha ao desenhar", aviso.Mensagem); // só o tipo do erro
        Assert.DoesNotContain(logger.Registros, r => r.Nivel == Microsoft.Extensions.Logging.LogLevel.Error);
    }

    [Fact]
    public async Task FalhaNaParteBaseDaLista_NaoLeOGrh()
    {
        var (db, obra, resp) = await NovoBanco();
        await NovoDdsFechado(db, obra, resp, DiaDds, Utc(DiaDds, 10, 0));
        var ponto = PontoComBatidas();
        MediatorSimulado mediator = null!;
        mediator = new MediatorSimulado(r => r switch
        {
            ConstruirListaPresencaQuery q => new ConstruirListaPresencaQueryHandler(mediator, db, ponto, new CpfHashService(), Options.Create(Ligado()),
                NullLogger<ConstruirListaPresencaQueryHandler>.Instance).Handle(q, CancellationToken.None).GetAwaiter().GetResult(),
            ObterDdsDetalheQuery => throw new InvalidOperationException("detalhe quebrado"),
            _ => null,
        });

        var n = await Criar(db, new PublicadorSimulado(), mediator, Ligado(), ponto).Handle(AposFechamento(Brasilia(12, 0)), CancellationToken.None);

        Assert.Equal(0, n);
        Assert.Empty(ponto.Consultas);
    }

    [Fact]
    public void ControleDeFalhas_BloqueiaNoLimite_LiberaDepoisDeUmaHora_EPorDds()
    {
        var controle = new ControleFalhasListaPresenca();
        var dds = Guid.NewGuid();
        var outro = Guid.NewGuid();
        var t0 = Brasilia(12, 0);

        for (var i = 0; i < ControleFalhasListaPresenca.MaximoFalhasPorHora; i++)
        {
            Assert.True(controle.PodeLerPonto(dds, t0.AddMinutes(5 * i)));
            controle.RegistrarFalha(dds, t0.AddMinutes(5 * i));
        }

        Assert.False(controle.PodeLerPonto(dds, t0.AddMinutes(59)));
        Assert.True(controle.PodeLerPonto(outro, t0.AddMinutes(59)));
        Assert.True(controle.PodeLerPonto(dds, t0.AddHours(1))); // a 1ª falha saiu da janela

        controle.RegistrarFalha(dds, t0.AddHours(1));
        controle.Esquecer(dds);
        Assert.True(controle.PodeLerPonto(dds, t0.AddHours(1)));
    }

    // ---- R3: agendador sem grupo de Telegram dedicado ----

    [Fact]
    public async Task Agendador_ConfrontoLigadoSemGrupoDedicado_FicaComoDesligado_ComUmAvisoPorRodada()
    {
        var (db, _, _) = await NovoBanco();
        var mediator = Gerador(1);
        var logger = new LoggerSimulado<ExecutarRelatoriosAgendadosCommandHandler>();
        var agendador = Agendador(db, mediator, Ligado(), logger, new TelegramSimulado { DestinoDedicadoParaResumo = false });

        var madrugada = await agendador.Handle(new ExecutarRelatoriosAgendadosCommand(Hoje.AddHours(4)), CancellationToken.None);
        var oito = await agendador.Handle(new ExecutarRelatoriosAgendadosCommand(Hoje.AddHours(8)), CancellationToken.None);

        Assert.Equal((0, 1), (madrugada, oito));
        Assert.Equal(new GerarListasDePresencaCommand(), Assert.Single(mediator.Requisicoes)); // idêntico à flag desligada
        Assert.Equal(2, logger.Registros.Count);
        Assert.All(logger.Registros, r =>
        {
            Assert.Equal(Microsoft.Extensions.Logging.LogLevel.Warning, r.Nivel);
            Assert.Equal(ConfrontoPontoOpcoes.AvisoSemGrupoDedicado, r.Mensagem);
        });
    }

    [Fact]
    public async Task Agendador_FlagDesligada_NaoAvisaMesmoSemGrupoDedicado()
    {
        var (db, _, _) = await NovoBanco();
        var mediator = Gerador(1);
        var logger = new LoggerSimulado<ExecutarRelatoriosAgendadosCommandHandler>();

        await Agendador(db, mediator, new ConfrontoPontoOpcoes(), logger, new TelegramSimulado { DestinoDedicadoParaResumo = false })
            .Handle(new ExecutarRelatoriosAgendadosCommand(Hoje.AddHours(8)), CancellationToken.None);

        Assert.Equal(new GerarListasDePresencaCommand(), Assert.Single(mediator.Requisicoes));
        Assert.Empty(logger.Registros);
    }

    // ---- R2: o pré-filtro traduz para SQL Server (os outros testes usam o EF InMemory, que não traduz) ----

    [Fact]
    public void PreFiltroDoGatilhoNovo_EAContagemDeIrmaosAbertos_TraduzemParaSqlServer()
    {
        ChavesCpfDeTeste.Configurar();
        // Connection string fictícia: ToQueryString só traduz, não abre conexão.
        var opcoes = new DbContextOptionsBuilder<SstDbContext>()
            .UseSqlServer("Server=servidor-ficticio.invalid;Database=ficticio;Integrated Security=true;TrustServerCertificate=true")
            .Options;
        using var db = new SstDbContext(opcoes, new CurrentUserService());
        var agora = Brasilia(12, 0);
        var corte = DiaDds.AddDays(-30);

        var consulta = db.Dds.Where(d => d.Status == StatusDds.Concluido && !d.SemExpediente && d.Data >= corte);
        var sql = GerarListasDePresencaCommandHandler.FiltrarPendentesDoGatilhoNovo(db, consulta, agora, Ligado())
            .OrderBy(d => d.Data)
            .ThenBy(d => d.EncerradoEm)
            .Select(d => new { d.Id, d.EncerradoEm, d.ObraId, d.Data })
            .ToQueryString();
        var sqlEmAndamento = GerarListasDePresencaCommandHandler
            .ConsultarDdsEmAndamento(db, new[] { Guid.NewGuid(), Guid.NewGuid() }, DiaDds, DiaDds.AddDays(1))
            .Select(o => new { o.ObraId, o.Data })
            .ToQueryString();

        Assert.Contains("EXISTS", sql);
        Assert.Contains("SELECT", sqlEmAndamento);
    }

    // ---- legenda com o confronto ----

    private static readonly ConfrontoPontoResultado ConfrontoDeExemplo = new()
    {
        BateuPontoSemDds = new[] { new LinhaPontoSemDds("Nome Fictício", "1", false), new LinhaPontoSemDds("Outro Nome", "2", true) },
        DdsSemPonto = new[] { new LinhaConfrontoPonto("Mais Um", "3") },
    };

    [Fact]
    public void Resumo_ComConfronto_AcrescentaSoNumeros()
    {
        var dados = Dados(Guid.NewGuid(), 28) with { DuracaoMinutos = 39, Confronto = ConfrontoDeExemplo };

        var texto = GerarListasDePresencaCommandHandler.Resumo(dados);

        Assert.Equal("Presença do DDS, Obra Sul, quarta 07/10: 28 de 28 presentes, 0 ausentes. Duração do DDS: 39 min. " +
            "Ponto x DDS: 2 bateram ponto sem DDS, 1 no DDS sem ponto.", texto);
        Assert.DoesNotContain("Nome", texto);
    }

    [Fact]
    public void Resumo_ComChegadaDepois_ESingular()
    {
        var confronto = new ConfrontoPontoResultado
        {
            BateuPontoSemDds = new[] { new LinhaPontoSemDds("A", "1", false) },
            ChegouAposDds = new[] { new LinhaConfrontoPonto("B", "2") },
        };

        Assert.Equal("Ponto x DDS: 1 bateu ponto sem DDS, 0 no DDS sem ponto, 1 chegou depois do DDS.",
            GerarListasDePresencaCommandHandler.ResumoDoConfronto(confronto));
    }

    [Fact]
    public void Resumo_ConfrontoIndisponivel()
    {
        var dados = Dados(Guid.NewGuid(), 3) with { Confronto = ConfrontoPontoDds.Indisponivel(ConfrontoPontoDds.MotivoPontoForaDoAr) };

        Assert.Equal("Presença do DDS, Obra Sul, quarta 07/10: 3 de 3 presentes, 0 ausentes. Confronto com o ponto indisponível.",
            GerarListasDePresencaCommandHandler.Resumo(dados));
    }

    [Fact]
    public void Resumo_ComObraDeNomeEnorme_CabeNoLimite_ENaoPerdeOTrechoDoPonto()
    {
        var dados = Dados(Guid.NewGuid(), 3) with { Obra = new string('X', 1500), Confronto = ConfrontoDeExemplo };

        var texto = GerarListasDePresencaCommandHandler.Resumo(dados);

        Assert.True(texto.Length <= GerarListasDePresencaCommandHandler.LimiteDaLegenda);
        Assert.EndsWith("… Ponto x DDS: 2 bateram ponto sem DDS, 1 no DDS sem ponto.", texto);
    }

    [Fact]
    public void Resumo_ComIrmaosAbertos_SoONumero_ENaoECortado()
    {
        var dados = Dados(Guid.NewGuid(), 3) with { Obra = new string('X', 1500), Confronto = ConfrontoDeExemplo, DdsEmAndamentoNaObra = 2 };

        var texto = GerarListasDePresencaCommandHandler.Resumo(dados);

        Assert.True(texto.Length <= GerarListasDePresencaCommandHandler.LimiteDaLegenda);
        Assert.EndsWith("… 2 DDS da obra ainda em andamento. Ponto x DDS: 2 bateram ponto sem DDS, 1 no DDS sem ponto.", texto);
    }

    [Fact]
    public void Resumo_SemIrmaosESemConfronto_IgualAoAntigo()
    {
        var dados = Dados(Guid.NewGuid(), 3);

        Assert.Equal("Presença do DDS, Obra Sul, quarta 07/10: 3 de 3 presentes, 0 ausentes.", GerarListasDePresencaCommandHandler.Resumo(dados));
    }

    [Fact]
    public void LegendaTituloEPdf_NaoDependemDaCulturaDoServidor()
    {
        using var _ = new CulturaHostil(); // separador de data "-" e de hora "."
        var dados = Dados(Guid.NewGuid(), 28) with { DuracaoMinutos = 112, Confronto = ConfrontoDeExemplo };

        Assert.Equal("Presença do DDS · Obra Sul · 07/10", GerarListasDePresencaCommandHandler.Titulo(dados));
        Assert.StartsWith("Presença do DDS, Obra Sul, quarta 07/10: 28 de 28 presentes, 0 ausentes. Duração do DDS: 1h52.",
            GerarListasDePresencaCommandHandler.Resumo(dados));
        Assert.Equal("Lista-de-Presenca_ObraSul_2026-10-07.pdf", GerarListasDePresencaCommandHandler.NomeDoPdf(dados));
    }
}
