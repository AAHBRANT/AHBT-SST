using AAHBRANT.SST.Application.Dds;
using AAHBRANT.SST.Application.Dds.Queries;
using AAHBRANT.SST.Application.Relatorios;
using AAHBRANT.SST.Application.Tests.TestSupport;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Domain.Enums;
using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Infrastructure.Persistencia;
using AAHBRANT.SST.Infrastructure.Seguranca;
using Microsoft.Extensions.Options;
using DdsEntidade = AAHBRANT.SST.Domain.Entidades.Dds;

namespace AAHBRANT.SST.Application.Tests.Relatorios;

// Brasília é UTC-3: 10:02Z = 07:02. A duração do DDS vai da 1ª à última assinatura de participante.
public class ConstruirListaPresencaTests
{
    private sealed record Cenario(SstDbContext Db, DdsEntidade Dds, Obra Obra, Trabalhador Ana, Trabalhador Bruno, Trabalhador Carla);

    private static readonly DateTime Dia = new(2026, 10, 7);

    private static async Task<Cenario> CriarAsync(DateTime? encerradoEm = null)
    {
        var db = DbContextFactory.Criar();
        var obra = new Obra { Nome = "Obra Sul", Codigo = "S" };
        var usuario = new Usuario { Nome = "Responsável", Email = "r@example.test" };
        var dds = new DdsEntidade
        {
            Obra = obra, ObraId = obra.Id, ResponsavelUsuario = usuario, ResponsavelUsuarioId = usuario.Id,
            Data = Dia, Status = StatusDds.Concluido, EncerradoEm = encerradoEm,
        };
        var ana = new Trabalhador { Nome = "Ana", Matricula = "101", Obra = obra, ObraId = obra.Id };
        var bruno = new Trabalhador { Nome = "Bruno", Matricula = "102", Obra = obra, ObraId = obra.Id };
        var carla = new Trabalhador { Nome = "Carla", Matricula = "103", Obra = obra, ObraId = obra.Id };
        db.AddRange(obra, usuario, dds, ana, bruno, carla);
        await db.SaveChangesAsync();
        return new Cenario(db, dds, obra, ana, bruno, carla);
    }

    private static DdsDetalheDto Detalhe(Cenario c, IEnumerable<(Trabalhador T, DateTime? Assinou)> presentes, IEnumerable<Trabalhador> ausentes, string? temaLivre = null) => new()
    {
        Dds = new DdsDto { Id = c.Dds.Id, ObraId = c.Obra.Id, ObraNome = c.Obra.Nome, Data = Dia, TemaLivreNome = temaLivre },
        Participantes = presentes.Select(p => new DdsParticipanteDto { TrabalhadorId = p.T.Id, TrabalhadorNome = p.T.Nome, AssinadoEm = p.Assinou }).ToList(),
        FuncionariosSelecionados = ausentes.Select(a => new DdsFuncionarioDto(a.Id, a.Nome, a.Matricula)).ToList(),
    };

    private static ConstruirListaPresencaQueryHandler Handler(
        Cenario c, DdsDetalheDto detalhe, PontoGrhSimulado? ponto = null, ConfrontoPontoOpcoes? opcoes = null,
        LoggerSimulado<ConstruirListaPresencaQueryHandler>? logger = null) =>
        new(new MediatorSimulado(_ => detalhe), c.Db, ponto ?? new PontoGrhSimulado(), new CpfHashService(),
            Options.Create(opcoes ?? new ConfrontoPontoOpcoes()), logger ?? new LoggerSimulado<ConstruirListaPresencaQueryHandler>());

    [Fact]
    public async Task Duracao_VaiDaPrimeiraAUltimaAssinatura_EmHorarioDeBrasilia()
    {
        var c = await CriarAsync(encerradoEm: new DateTime(2026, 10, 7, 11, 10, 0, DateTimeKind.Utc));
        var detalhe = Detalhe(c, new[]
        {
            (c.Ana, (DateTime?)new DateTime(2026, 10, 7, 10, 41, 0, DateTimeKind.Utc)),
            (c.Bruno, new DateTime(2026, 10, 7, 10, 2, 0, DateTimeKind.Utc)),
        }, new[] { c.Carla });

        var d = (await Handler(c, detalhe).Handle(new ConstruirListaPresencaQuery(c.Dds.Id), CancellationToken.None))!;

        Assert.Equal(39, d.DuracaoMinutos);
        Assert.Equal(new DateTime(2026, 10, 7, 7, 2, 0), d.PrimeiraAssinatura);
        Assert.Equal(new DateTime(2026, 10, 7, 7, 41, 0), d.UltimaAssinatura);
        Assert.Equal(new DateTime(2026, 10, 7, 8, 10, 0), d.FechadoEm);
        Assert.Equal(68, d.MinutosAteFechar); // da 1ª assinatura ao fechamento
        Assert.Equal((2, 3, 1), (d.QuantidadePresentes, d.Total, d.Ausentes.Count));
    }

    [Fact]
    public async Task ComUmaSoAssinatura_NaoHaComoCalcularADuracao()
    {
        var c = await CriarAsync();
        var detalhe = Detalhe(c, new[] { (c.Ana, (DateTime?)new DateTime(2026, 10, 7, 10, 2, 0, DateTimeKind.Utc)) }, Array.Empty<Trabalhador>());

        var d = (await Handler(c, detalhe).Handle(new ConstruirListaPresencaQuery(c.Dds.Id), CancellationToken.None))!;

        Assert.Null(d.DuracaoMinutos);
        Assert.Equal(new DateTime(2026, 10, 7, 7, 2, 0), d.PrimeiraAssinatura);
        Assert.Null(d.FechadoEm); // DDS antigo, sem o registro de fechamento
        Assert.Null(d.MinutosAteFechar);
    }

    [Fact]
    public async Task PresencaSemAssinatura_NaoEntraNaDuracao()
    {
        var c = await CriarAsync();
        var detalhe = Detalhe(c, new[] { (c.Ana, (DateTime?)null), (c.Bruno, null) }, Array.Empty<Trabalhador>());

        var d = (await Handler(c, detalhe).Handle(new ConstruirListaPresencaQuery(c.Dds.Id), CancellationToken.None))!;

        Assert.Null(d.PrimeiraAssinatura);
        Assert.Null(d.DuracaoMinutos);
        Assert.All(d.Presentes, p => Assert.Null(p.AssinadoEm));
    }

    [Fact]
    public async Task PresentesSaemEmOrdemDeAssinatura_ComMatricula()
    {
        var c = await CriarAsync();
        var detalhe = Detalhe(c, new[]
        {
            (c.Carla, (DateTime?)new DateTime(2026, 10, 7, 10, 30, 0, DateTimeKind.Utc)),
            (c.Ana, new DateTime(2026, 10, 7, 10, 2, 0, DateTimeKind.Utc)),
            (c.Bruno, new DateTime(2026, 10, 7, 10, 15, 0, DateTimeKind.Utc)),
        }, Array.Empty<Trabalhador>());

        var d = (await Handler(c, detalhe).Handle(new ConstruirListaPresencaQuery(c.Dds.Id), CancellationToken.None))!;

        Assert.Equal(new[] { "Ana", "Bruno", "Carla" }, d.Presentes.Select(p => p.Nome));
        Assert.Equal(new[] { "101", "102", "103" }, d.Presentes.Select(p => p.Matricula));
    }

    [Fact]
    public async Task FaltaRepetida_ContaOsDdsSeguidosEmQueEstavaNaListaESemPresenca()
    {
        var c = await CriarAsync();
        // Dois DDS anteriores: Carla estava na lista e faltou nos dois; Bruno compareceu no mais recente.
        for (var i = 1; i <= 2; i++)
        {
            var anterior = new DdsEntidade
            {
                ObraId = c.Obra.Id, ResponsavelUsuarioId = c.Dds.ResponsavelUsuarioId, Data = Dia.AddDays(-i), Status = StatusDds.Concluido,
            };
            c.Db.Dds.Add(anterior);
            c.Db.DdsFuncionariosSelecionados.Add(new DdsFuncionarioSelecionado { DdsId = anterior.Id, TrabalhadorId = c.Carla.Id });
            c.Db.DdsFuncionariosSelecionados.Add(new DdsFuncionarioSelecionado { DdsId = anterior.Id, TrabalhadorId = c.Bruno.Id });
            if (i == 1) c.Db.DdsParticipantes.Add(new DdsParticipante { DdsId = anterior.Id, TrabalhadorId = c.Bruno.Id });
        }
        await c.Db.SaveChangesAsync();
        var detalhe = Detalhe(c, new[] { (c.Ana, (DateTime?)new DateTime(2026, 10, 7, 10, 2, 0, DateTimeKind.Utc)) }, new[] { c.Bruno, c.Carla });

        var d = (await Handler(c, detalhe).Handle(new ConstruirListaPresencaQuery(c.Dds.Id), CancellationToken.None))!;

        Assert.Equal(3, d.Ausentes.Single(a => a.Nome == "Carla").FaltasSeguidas); // hoje + 2 anteriores
        Assert.Equal(1, d.Ausentes.Single(a => a.Nome == "Bruno").FaltasSeguidas); // compareceu no DDS anterior
    }

    [Fact]
    public async Task DdsAnteriorSemExpedienteOuNaoEncerrado_NaoEntraNaContagem()
    {
        var c = await CriarAsync();
        var semExpediente = new DdsEntidade { ObraId = c.Obra.Id, ResponsavelUsuarioId = c.Dds.ResponsavelUsuarioId, Data = Dia.AddDays(-1), Status = StatusDds.Concluido, SemExpediente = true };
        var emAndamento = new DdsEntidade { ObraId = c.Obra.Id, ResponsavelUsuarioId = c.Dds.ResponsavelUsuarioId, Data = Dia.AddDays(-2), Status = StatusDds.EmAndamento };
        c.Db.AddRange(semExpediente, emAndamento);
        c.Db.DdsFuncionariosSelecionados.Add(new DdsFuncionarioSelecionado { DdsId = semExpediente.Id, TrabalhadorId = c.Carla.Id });
        c.Db.DdsFuncionariosSelecionados.Add(new DdsFuncionarioSelecionado { DdsId = emAndamento.Id, TrabalhadorId = c.Carla.Id });
        await c.Db.SaveChangesAsync();
        var detalhe = Detalhe(c, Array.Empty<(Trabalhador, DateTime?)>(), new[] { c.Carla });

        var d = (await Handler(c, detalhe).Handle(new ConstruirListaPresencaQuery(c.Dds.Id), CancellationToken.None))!;

        Assert.Equal(1, Assert.Single(d.Ausentes).FaltasSeguidas);
    }

    [Fact]
    public async Task DdsInexistente_DevolveNulo()
    {
        var c = await CriarAsync();
        var handler = Handler(c, null!);

        Assert.Null(await handler.Handle(new ConstruirListaPresencaQuery(Guid.NewGuid()), CancellationToken.None));
    }

    // ---- confronto com o ponto de entrada (G-RH) ----
    // DDS de 07/10: Ana assinou 07:02 e Bruno 07:41 (fim do DDS = 07:41, tolerância 10 min); Carla foi convocada e faltou.
    // Ponto na posição de 12:30: cobre o fim do DDS (ou o fechamento, 08:10, quando ninguém assinou) + 245 min.

    private static readonly DateTime Fechamento = new(2026, 10, 7, 11, 10, 0, DateTimeKind.Utc);
    private static DateTime H(int hora, int minuto) => new(2026, 10, 7, hora, minuto, 0);
    private static readonly ConfrontoPontoOpcoes Ligado = new() { Habilitado = true };

    private static async Task<Trabalhador> NovoTrabalhador(Cenario c, string nome, string matricula, string? cpf,
        TipoVinculo vinculo = TipoVinculo.Clt, Guid? obraId = null)
    {
        var t = new Trabalhador { Nome = nome, Matricula = matricula, Cpf = cpf ?? string.Empty, Vinculo = vinculo, ObraId = obraId ?? c.Obra.Id };
        c.Db.Trabalhadores.Add(t);
        await c.Db.SaveChangesAsync();
        return t;
    }

    private static async Task DefinirCpf(Cenario c, Trabalhador t, string cpf)
    {
        t.Cpf = cpf;
        await c.Db.SaveChangesAsync();
    }

    private static EntradaPontoGrhDto Entrada(string cpf, DateTime? hora, bool editada = false) =>
        new(cpf, DateOnly.FromDateTime(Dia), hora, editada, hora is null ? SituacaoDiaPonto.Desconhecida : SituacaoDiaPonto.Trabalhado);

    private static PontoGrhSimulado Ponto(params EntradaPontoGrhDto[] entradas) =>
        new() { Responder = _ => new PontoDiaGrhResultado(entradas, H(12, 30)) };

    private static DdsDetalheDto DetalhePadrao(Cenario c) => Detalhe(c, new[]
    {
        (c.Ana, (DateTime?)new DateTime(2026, 10, 7, 10, 2, 0, DateTimeKind.Utc)),
        (c.Bruno, new DateTime(2026, 10, 7, 10, 41, 0, DateTimeKind.Utc)),
    }, new[] { c.Carla });

    [Fact]
    public async Task ComConfronto_ListaQuemBateuPontoSemDds_SemPonto_EChegouDepois_SoComNomeEMatricula()
    {
        var c = await CriarAsync(encerradoEm: Fechamento);
        await DefinirCpf(c, c.Ana, "11111111111");
        await DefinirCpf(c, c.Bruno, "22222222222");
        await DefinirCpf(c, c.Carla, "33333333333");
        await NovoTrabalhador(c, "Davi", "104", "44444444444");  // da obra, não convocado
        await NovoTrabalhador(c, "Elisa", "105", "55555555555"); // da obra, entrou depois do DDS
        await NovoTrabalhador(c, "Fábio", "106", "66666666666", obraId: Guid.NewGuid()); // outra obra: ignorado
        var ponto = Ponto(
            Entrada("111.111.111-11", H(6, 58)),            // Ana: presente e com ponto (CPF formatado também casa)
            Entrada("33333333333", H(6, 55)),               // Carla: faltou ao DDS, bateu ponto
            Entrada("44444444444", H(7, 0), editada: true), // Davi: bateu ponto, fora da lista
            Entrada("55555555555", H(8, 30)),               // Elisa: chegou depois do DDS
            Entrada("66666666666", H(7, 5)),                // Fábio: outra obra
            Entrada("99999999999", H(7, 10)));              // sem cadastro no SST

        var d = (await Handler(c, DetalhePadrao(c), ponto, Ligado)
            .Handle(new ConstruirListaPresencaQuery(c.Dds.Id, ComConfrontoPonto: true), CancellationToken.None))!;

        var confronto = Assert.IsType<ConfrontoPontoResultado>(d.Confronto);
        Assert.False(confronto.Indisponivel);
        Assert.Equal(new[] { new LinhaPontoSemDds("Carla", "103", false), new LinhaPontoSemDds("Davi", "104", true) }, confronto.BateuPontoSemDds);
        Assert.Equal(new[] { new LinhaConfrontoPonto("Bruno", "102") }, confronto.DdsSemPonto);
        Assert.Equal(new[] { new LinhaConfrontoPonto("Elisa", "105") }, confronto.ChegouAposDds);
        Assert.Empty(confronto.DdsAntesDoPonto);
        Assert.Equal((1, 1), (confronto.PontosSemCadastro, confronto.EntradasEditadas));
        Assert.Equal(H(12, 30), confronto.PosicaoEmBrasilia);
        // Bateram ponto: Ana, Carla, Davi, Elisa. Dos ausentes deste DDS (Carla), 1 bateu ponto sem DDS.
        Assert.Equal(new NumerosConfrontoPonto(4, 1, 0), d.NumerosConfronto);
        Assert.Equal(1, ponto.Consultas.Count);
        // O resto do relatório continua igual.
        Assert.Equal((2, 3, 1), (d.QuantidadePresentes, d.Total, d.Ausentes.Count));
    }

    [Fact]
    public async Task Confronto_ConsideraPresencaEmOutroDdsDaObraNoMesmoDia_EIgnoraOTecnicoResponsavel()
    {
        var c = await CriarAsync(encerradoEm: Fechamento);
        await DefinirCpf(c, c.Carla, "33333333333");
        var tecnico = await NovoTrabalhador(c, "Técnico", "900", "77777777777");
        var usuario = await c.Db.Usuarios.FindAsync(c.Dds.ResponsavelUsuarioId);
        usuario!.TrabalhadorId = tecnico.Id;
        // Carla faltou a este DDS, mas esteve no outro DDS da mesma obra no mesmo dia.
        var outro = new DdsEntidade { ObraId = c.Obra.Id, ResponsavelUsuarioId = usuario.Id, Data = Dia, Status = StatusDds.Concluido };
        c.Db.Dds.Add(outro);
        c.Db.DdsParticipantes.Add(new DdsParticipante { DdsId = outro.Id, TrabalhadorId = c.Carla.Id });
        await c.Db.SaveChangesAsync();
        var ponto = Ponto(Entrada("33333333333", H(6, 55)), Entrada("77777777777", H(6, 40)));

        var d = (await Handler(c, Detalhe(c, Array.Empty<(Trabalhador, DateTime?)>(), new[] { c.Carla }), ponto, Ligado)
            .Handle(new ConstruirListaPresencaQuery(c.Dds.Id, ComConfrontoPonto: true), CancellationToken.None))!;

        Assert.Empty(d.Confronto!.BateuPontoSemDds);
        Assert.Equal(0, d.NumerosConfronto!.AusentesComPontoSemDds);
    }

    [Theory]
    [InlineData(TipoVinculo.Estagiario, 1, 0)]
    [InlineData(TipoVinculo.Terceirizado, 0, 1)]
    [InlineData(TipoVinculo.Autonomo, 0, 1)]
    [InlineData(TipoVinculo.PrestadorServico, 0, 1)]
    public async Task Confronto_SoOsPropriosEntram_TerceirosSoSaoContados(TipoVinculo vinculo, int semPonto, int terceiros)
    {
        var c = await CriarAsync(encerradoEm: Fechamento);
        var pessoa = await NovoTrabalhador(c, "Gil", "107", "88888888888", vinculo);
        var ponto = Ponto(Entrada("12312312312", H(6, 50))); // dia com batidas, nenhuma do Gil

        var d = (await Handler(c, Detalhe(c, new[] { (pessoa, (DateTime?)new DateTime(2026, 10, 7, 10, 2, 0, DateTimeKind.Utc)) },
                Array.Empty<Trabalhador>()), ponto, Ligado)
            .Handle(new ConstruirListaPresencaQuery(c.Dds.Id, ComConfrontoPonto: true), CancellationToken.None))!;

        Assert.Equal(semPonto, d.Confronto!.DdsSemPonto.Count);
        Assert.Equal(terceiros, d.Confronto.TerceirosSemConfronto);
    }

    [Theory]
    [InlineData(false, true)]  // flag desligada, mesmo pedindo o confronto
    [InlineData(true, false)]  // flag ligada, mas a consulta não pediu (gatilho diário)
    public async Task SemConfronto_NaoConsultaOPonto_ERelatorioFicaComoAntes(bool habilitado, bool pedir)
    {
        var c = await CriarAsync(encerradoEm: Fechamento);
        var ponto = Ponto(Entrada("33333333333", H(6, 55)));

        var d = (await Handler(c, DetalhePadrao(c), ponto, new ConfrontoPontoOpcoes { Habilitado = habilitado })
            .Handle(new ConstruirListaPresencaQuery(c.Dds.Id, ComConfrontoPonto: pedir), CancellationToken.None))!;

        Assert.Null(d.Confronto);
        Assert.Null(d.NumerosConfronto);
        Assert.Empty(ponto.Consultas);
        Assert.Equal((2, 3, 39), (d.QuantidadePresentes, d.Total, d.DuracaoMinutos));
    }

    [Fact]
    public async Task DdsSemEncerradoEm_NaoTemConfronto()
    {
        var c = await CriarAsync(encerradoEm: null);
        var ponto = Ponto(Entrada("33333333333", H(6, 55)));

        var d = (await Handler(c, DetalhePadrao(c), ponto, Ligado)
            .Handle(new ConstruirListaPresencaQuery(c.Dds.Id, ComConfrontoPonto: true), CancellationToken.None))!;

        Assert.Null(d.Confronto);
        Assert.Empty(ponto.Consultas);
    }

    [Fact]
    public async Task GrhFalhando_RelatorioSaiNormal_ComConfrontoIndisponivel_ESemCpfNoLog()
    {
        var c = await CriarAsync(encerradoEm: Fechamento);
        var ponto = new PontoGrhSimulado { Falha = new InvalidOperationException("Linha inválida para o CPF 33333333333") };
        var logger = new LoggerSimulado<ConstruirListaPresencaQueryHandler>();

        var d = (await Handler(c, DetalhePadrao(c), ponto, Ligado, logger)
            .Handle(new ConstruirListaPresencaQuery(c.Dds.Id, ComConfrontoPonto: true), CancellationToken.None))!;

        Assert.True(d.Confronto!.Indisponivel);
        Assert.Equal(ConfrontoPontoDds.MotivoPontoForaDoAr, d.Confronto.MotivoIndisponivel);
        Assert.Null(d.NumerosConfronto);
        Assert.Equal((2, 3, 1), (d.QuantidadePresentes, d.Total, d.Ausentes.Count));
        var aviso = Assert.Single(logger.Registros);
        Assert.Equal(Microsoft.Extensions.Logging.LogLevel.Warning, aviso.Nivel);
        Assert.Null(aviso.Excecao);
        Assert.DoesNotContain("33333333333", aviso.Mensagem);
    }

    [Fact]
    public async Task DiaSemNenhumaBatida_ConfrontoIndisponivel()
    {
        var c = await CriarAsync(encerradoEm: Fechamento);

        var d = (await Handler(c, DetalhePadrao(c), Ponto(), Ligado)
            .Handle(new ConstruirListaPresencaQuery(c.Dds.Id, ComConfrontoPonto: true), CancellationToken.None))!;

        Assert.True(d.Confronto!.Indisponivel);
        Assert.Equal(ConfrontoPontoDds.MotivoSemBatidas, d.Confronto.MotivoIndisponivel);
    }

    [Fact]
    public async Task LeitorDaRodada_LeOPontoUmaVezSoPorData()
    {
        var c = await CriarAsync(encerradoEm: Fechamento);
        var ponto = Ponto(Entrada("33333333333", H(6, 55)));
        var leitor = new LeitorPontoDoDia(ponto, new CpfHashService(), c.Db, new LoggerSimulado<LeitorPontoDoDia>());
        var handler = Handler(c, DetalhePadrao(c), ponto, Ligado);

        await handler.Handle(new ConstruirListaPresencaQuery(c.Dds.Id, true, leitor), CancellationToken.None);
        await handler.Handle(new ConstruirListaPresencaQuery(c.Dds.Id, true, leitor), CancellationToken.None);

        Assert.Single(ponto.Consultas);
    }

    private static Task<ListaPresencaDados?> Confrontar(Cenario c, DdsDetalheDto detalhe, PontoGrhSimulado ponto,
        ConfrontoPontoOpcoes? opcoes = null, LoggerSimulado<ConstruirListaPresencaQueryHandler>? logger = null) =>
        Handler(c, detalhe, ponto, opcoes ?? Ligado, logger)
            .Handle(new ConstruirListaPresencaQuery(c.Dds.Id, ComConfrontoPonto: true), CancellationToken.None);

    // Carla foi convocada, faltou e bateu ponto: aparece em "bateu ponto sem DDS" só quando o DDS avalia os próprios.
    [Theory]
    [InlineData(null, 1)]                                    // sem DDS semanal: assume Proprios
    [InlineData(TipoDdsSemanal.Proprios, 1)]
    [InlineData(TipoDdsSemanal.ProprioseTerceirizados, 1)]
    [InlineData(TipoDdsSemanal.Terceirizados, 0)]            // DDS de terceirizados não cobra o DDS dos próprios
    public async Task TipoDoDdsSemanal_DefineSeAvaliaBateuPontoSemDds(TipoDdsSemanal? tipo, int esperados)
    {
        var c = await CriarAsync(encerradoEm: Fechamento);
        await DefinirCpf(c, c.Carla, "33333333333");
        if (tipo is { } t)
        {
            var semanal = new DdsSemanal
            {
                ObraId = c.Obra.Id, Tipo = t, ResponsavelUsuarioId = c.Dds.ResponsavelUsuarioId,
                DataInicioSemana = Dia.AddDays(-2), DataFimSemana = Dia.AddDays(2),
            };
            c.Db.DdsSemanais.Add(semanal);
            c.Dds.DdsSemanalId = semanal.Id;
            await c.Db.SaveChangesAsync();
        }

        var d = (await Confrontar(c, DetalhePadrao(c), Ponto(Entrada("33333333333", H(6, 55)))))!;

        Assert.Equal(esperados, d.Confronto!.BateuPontoSemDds.Count);
    }

    [Fact]
    public async Task DesligadoOuDemitidoAntesDoDia_NaoEntraNoConfronto()
    {
        var c = await CriarAsync(encerradoEm: Fechamento);
        var desligado = await NovoTrabalhador(c, "Davi", "104", "44444444444");
        desligado.Situacao = SituacaoTrabalhador.Desligado;
        var demitido = await NovoTrabalhador(c, "Elisa", "105", "55555555555");
        demitido.DataDemissao = Dia.AddDays(-1);
        var demitidoNoDia = await NovoTrabalhador(c, "Fábio", "106", "66666666666");
        demitidoNoDia.DataDemissao = Dia; // ainda trabalhou no dia: entra
        await c.Db.SaveChangesAsync();
        var ponto = Ponto(Entrada("44444444444", H(6, 50)), Entrada("55555555555", H(6, 51)), Entrada("66666666666", H(6, 52)));

        var d = (await Confrontar(c, DetalhePadrao(c), ponto))!;

        Assert.Equal(new[] { "Fábio" }, d.Confronto!.BateuPontoSemDds.Select(l => l.Nome));
    }

    [Fact]
    public async Task DdsSemExpedienteNoMesmoDia_NaoContaComoPresencaNemComoTecnico()
    {
        var c = await CriarAsync(encerradoEm: Fechamento);
        await DefinirCpf(c, c.Carla, "33333333333");
        var outroTecnico = await NovoTrabalhador(c, "Gustavo", "901", "77777777777");
        var outroUsuario = new Usuario { Nome = "Outro", Email = "o@example.test", TrabalhadorId = outroTecnico.Id };
        c.Db.Usuarios.Add(outroUsuario);
        var semExpediente = new DdsEntidade
        {
            ObraId = c.Obra.Id, ResponsavelUsuarioId = outroUsuario.Id, Data = Dia, Status = StatusDds.Concluido, SemExpediente = true,
        };
        c.Db.Dds.Add(semExpediente);
        c.Db.DdsParticipantes.Add(new DdsParticipante { DdsId = semExpediente.Id, TrabalhadorId = c.Carla.Id });
        await c.Db.SaveChangesAsync();
        var ponto = Ponto(Entrada("33333333333", H(6, 55)), Entrada("77777777777", H(6, 40)));

        var d = (await Confrontar(c, DetalhePadrao(c), ponto))!;

        // Carla continua sem DDS; o responsável do registro "sem expediente" não é tratado como técnico do dia.
        Assert.Equal(new[] { "Carla", "Gustavo" }, d.Confronto!.BateuPontoSemDds.Select(l => l.Nome));
    }

    [Theory]
    [InlineData(StatusDocumentoAssinatura.Finalizado, 0)]
    [InlineData(StatusDocumentoAssinatura.Cancelado, 1)]
    public async Task AssinaturaEmOutroDdsDaObraNoDia_ContaComoPresenca_SalvoSeCancelada(StatusDocumentoAssinatura status, int semDds)
    {
        var c = await CriarAsync(encerradoEm: Fechamento);
        await DefinirCpf(c, c.Carla, "33333333333");
        var outro = new DdsEntidade { ObraId = c.Obra.Id, ResponsavelUsuarioId = c.Dds.ResponsavelUsuarioId, Data = Dia, Status = StatusDds.Concluido };
        var documento = new DocumentoAssinatura { EntidadeTipo = "Dds", EntidadeId = outro.Id, ObraId = c.Obra.Id, Status = status };
        c.Db.AddRange(outro, documento);
        c.Db.DocumentoSignatarios.Add(new DocumentoSignatario
        {
            DocumentoAssinaturaId = documento.Id, TrabalhadorId = c.Carla.Id, AssinadoEm = new DateTime(2026, 10, 7, 9, 50, 0, DateTimeKind.Utc),
        });
        await c.Db.SaveChangesAsync();

        var d = (await Confrontar(c, DetalhePadrao(c), Ponto(Entrada("33333333333", H(6, 55)))))!;

        Assert.Equal(semDds, d.Confronto!.BateuPontoSemDds.Count);
    }

    [Fact]
    public async Task DdsExcluidoNoMesmoDia_NaoContaComoPresenca()
    {
        var c = await CriarAsync(encerradoEm: Fechamento);
        await DefinirCpf(c, c.Carla, "33333333333");
        var excluido = new DdsEntidade
        {
            ObraId = c.Obra.Id, ResponsavelUsuarioId = c.Dds.ResponsavelUsuarioId, Data = Dia, Status = StatusDds.Concluido, Ativo = false,
        };
        c.Db.Dds.Add(excluido);
        c.Db.DdsParticipantes.Add(new DdsParticipante { DdsId = excluido.Id, TrabalhadorId = c.Carla.Id });
        await c.Db.SaveChangesAsync();

        var d = (await Confrontar(c, DetalhePadrao(c), Ponto(Entrada("33333333333", H(6, 55)))))!;

        Assert.Equal("Carla", Assert.Single(d.Confronto!.BateuPontoSemDds).Nome);
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public async Task DdsAntesDoPonto_SoComMostrarDdsAntesDoPontoLigado(bool mostrar, int esperados)
    {
        var c = await CriarAsync(encerradoEm: Fechamento);
        await DefinirCpf(c, c.Ana, "11111111111");
        // Ana assinou às 07:02 e só bateu a entrada às 07:05.
        var ponto = Ponto(Entrada("11111111111", H(7, 5)));

        var d = (await Confrontar(c, DetalhePadrao(c), ponto, new ConfrontoPontoOpcoes { Habilitado = true, MostrarDdsAntesDoPonto = mostrar }))!;

        Assert.Equal(esperados, d.Confronto!.DdsAntesDoPonto.Count);
        Assert.Empty(d.Confronto.BateuPontoSemDds);
    }

    [Fact]
    public async Task TrabalhadorSemCpfNoCadastro_NaoViraDdsSemPonto_SoContagem()
    {
        var c = await CriarAsync(encerradoEm: Fechamento);
        await DefinirCpf(c, c.Carla, "33333333333"); // Ana e Bruno (presentes) ficam sem CPF

        var d = (await Confrontar(c, DetalhePadrao(c), Ponto(Entrada("33333333333", H(6, 55)))))!;

        Assert.Empty(d.Confronto!.DdsSemPonto);
        Assert.Equal(2, d.Confronto.SemCpfNoCadastro);
    }

    [Fact]
    public async Task PontoDesatualizado_ConfrontoIndisponivel_SemAcusarDdsSemPonto()
    {
        var c = await CriarAsync(encerradoEm: Fechamento);
        await DefinirCpf(c, c.Ana, "11111111111");
        await DefinirCpf(c, c.Bruno, "22222222222");
        // Fim do DDS 07:41 + 245 min = 11:46; o ponto está na posição de 11:00.
        var ponto = new PontoGrhSimulado { Responder = _ => new PontoDiaGrhResultado(new[] { Entrada("11111111111", H(6, 58)) }, H(11, 0)) };

        var d = (await Confrontar(c, DetalhePadrao(c), ponto))!;

        Assert.True(d.Confronto!.Indisponivel);
        Assert.Equal(ConfrontoPontoDds.MotivoPontoDesatualizado, d.Confronto.MotivoIndisponivel);
        Assert.Empty(d.Confronto.DdsSemPonto);
        Assert.Null(d.NumerosConfronto);
    }

    [Fact]
    public async Task BatidasSemCadastro_SoNoLogComONumero_SemCpf()
    {
        var c = await CriarAsync(encerradoEm: Fechamento);
        var logger = new LoggerSimulado<ConstruirListaPresencaQueryHandler>();

        await Confrontar(c, DetalhePadrao(c), Ponto(Entrada("99999999999", H(7, 10)), Entrada("88888888888", H(7, 11))), logger: logger);

        var info = Assert.Single(logger.Registros, r => r.Nivel == Microsoft.Extensions.Logging.LogLevel.Information);
        Assert.Contains("2 batida(s) sem cadastro no SST", info.Mensagem);
        Assert.DoesNotContain("99999999999", info.Mensagem);
        Assert.DoesNotContain("88888888888", info.Mensagem);
    }

    // DDS que atravessa a meia-noite (UTC): Ana assinou 02:30Z de 08/10 = 23:30 de 07/10 em Brasília. O fim do DDS e a
    // chegada são comparados em Brasília, e o G-RH é lido na data do DDS (07/10), não na data UTC.
    [Fact]
    public async Task ViradaDaMeiaNoite_CalculaEmBrasilia_ELeOPontoNaDataDoDds()
    {
        var c = await CriarAsync(encerradoEm: new DateTime(2026, 10, 8, 3, 0, 0, DateTimeKind.Utc));
        await DefinirCpf(c, c.Ana, "11111111111");
        await DefinirCpf(c, c.Carla, "33333333333");
        var davi = await NovoTrabalhador(c, "Davi", "104", "44444444444");
        var ponto = new PontoGrhSimulado
        {
            Responder = _ => new PontoDiaGrhResultado(
                new[] { Entrada("11111111111", H(23, 20)), Entrada("33333333333", H(23, 45)), Entrada("44444444444", H(23, 35)) },
                new DateTime(2026, 10, 8, 4, 0, 0)), // 23:30 + 4h05 = 03:35 de 08/10
        };
        var detalhe = Detalhe(c, new[] { (c.Ana, (DateTime?)new DateTime(2026, 10, 8, 2, 30, 0, DateTimeKind.Utc)) }, new[] { c.Carla });

        var d = (await Confrontar(c, detalhe, ponto))!;

        Assert.Equal(new[] { new DateOnly(2026, 10, 7) }, ponto.Consultas);
        Assert.False(d.Confronto!.Indisponivel);
        Assert.Equal(new DateTime(2026, 10, 7, 23, 30, 0), d.UltimaAssinatura);
        Assert.Equal("Carla", Assert.Single(d.Confronto.ChegouAposDds).Nome);          // 23:45 > 23:30 + 10
        Assert.Equal(davi.Nome, Assert.Single(d.Confronto.BateuPontoSemDds).Nome);     // 23:35, dentro da tolerância
    }
}
