using System.Text.RegularExpressions;
using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Infrastructure.Integracao.Grh;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using static AAHBRANT.SST.Infrastructure.Integracao.Grh.PontoGrhDbClient;

namespace AAHBRANT.SST.Infrastructure.Tests.Integracao.Grh;

// Leitura do ponto no G-RH para o confronto com o DDS. O acesso ao banco não é testado aqui; a lógica de
// mapeamento (linhas cruas -> DTO) é pura e é testada direto.
public class PontoGrhDbClientTests
{
    private static readonly DateOnly Dia = new(2026, 12, 1);
    private const string Cpf = "12345678901";
    private const string CpfFormatado = "123.456.789-01";

    private static Montagem MontarSo(
        IEnumerable<BatidaBruta>? batidas = null,
        IEnumerable<FeriasBruta>? ferias = null,
        IEnumerable<AfastamentoBruto>? afastamentos = null,
        IEnumerable<ResumoBruto>? resumos = null) =>
        Montar(Dia, batidas ?? [], ferias ?? [], afastamentos ?? [], resumos ?? []);

    // ---------- Data ISO UTC -> Brasília ----------

    [Fact]
    public void Entrada_IsoUtc_ConverteParaBrasilia()
    {
        var r = MontarSo(batidas: [new BatidaBruta(Cpf, Cpf, "2026-12-01T11:00:00.000Z", false)]);

        var e = Assert.Single(r.Entradas);
        Assert.Equal(new DateTime(2026, 12, 1, 8, 0, 0), e.PrimeiraEntradaBrasilia);
        Assert.Equal(SituacaoDiaPonto.Trabalhado, e.Situacao);
        Assert.Equal(Dia, e.Data);
    }

    [Fact]
    public void Entrada_ViradaDeDia_0200ZViraVespera2300EmBrasilia()
    {
        var r = MontarSo(batidas: [new BatidaBruta(Cpf, null, "2026-12-01T02:00:00.000Z", false)]);

        Assert.Equal(new DateTime(2026, 11, 30, 23, 0, 0), Assert.Single(r.Entradas).PrimeiraEntradaBrasilia);
    }

    [Theory]
    [InlineData("2026-12-01T11:00:00.000Z", 11)]
    [InlineData("2026-12-01T11:00:00Z", 11)]
    [InlineData("2026-12-01T11:00:00", 11)]          // sem fuso: G-RH grava UTC
    [InlineData("2026-12-01T08:00:00-03:00", 11)]    // com offset explícito
    public void AnalisarInstanteUtc_FormatosIso_RetornaUtc(string valor, int horaUtc)
    {
        var utc = AnalisarInstanteUtc(valor);

        Assert.NotNull(utc);
        Assert.Equal(DateTimeKind.Utc, utc!.Value.Kind);
        Assert.Equal(new DateTime(2026, 12, 1, horaUtc, 0, 0), utc.Value);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("não é data")]
    [InlineData("2026-13-45T99:00:00Z")]
    public void AnalisarInstanteUtc_Invalido_RetornaNuloSemLancar(string? valor) =>
        Assert.Null(AnalisarInstanteUtc(valor));

    [Fact]
    public void Entrada_PegaAMenorDoDia_E_EditadaSoSeAEntradaForEditada()
    {
        var r = MontarSo(batidas:
        [
            new BatidaBruta(Cpf, Cpf, "2026-12-01T16:00:00.000Z", true),   // retorno do almoço, editada
            new BatidaBruta(Cpf, Cpf, "2026-12-01T10:45:00.000Z", false),  // 07:45 em Brasília
        ]);

        var e = Assert.Single(r.Entradas);
        Assert.Equal(new DateTime(2026, 12, 1, 7, 45, 0), e.PrimeiraEntradaBrasilia);
        Assert.False(e.EntradaEditada);
    }

    [Fact]
    public void Entrada_EmpateNoHorario_EditadaSeAlgumaForEditada()
    {
        var r = MontarSo(batidas:
        [
            new BatidaBruta(Cpf, Cpf, "2026-12-01T11:00:00.000Z", false),
            new BatidaBruta(Cpf, Cpf, "2026-12-01T11:00:00.000Z", true),
        ]);

        Assert.True(Assert.Single(r.Entradas).EntradaEditada);
    }

    // ---------- CPF ----------

    [Theory]
    [InlineData("123.456.789-01", "12345678901")]
    [InlineData(" 12345678901 ", "12345678901")]
    [InlineData("123456789-01", "12345678901")]
    public void NormalizarCpf_RemovePontuacao(string bruto, string esperado) =>
        Assert.Equal(esperado, NormalizarCpf(bruto));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("123.456.789")]
    [InlineData("123456789012")]
    public void NormalizarCpf_Invalido_RetornaNulo(string? bruto) => Assert.Null(NormalizarCpf(bruto));

    [Fact]
    public void Batidas_CpfFormatadoESoDigitos_AgrupamNoMesmoColaborador()
    {
        var r = MontarSo(batidas:
        [
            new BatidaBruta(CpfFormatado, Cpf, "2026-12-01T11:00:00.000Z", false),
            new BatidaBruta(null, Cpf, "2026-12-01T10:30:00.000Z", false), // sem colaborador: cai no cpf_solides
        ]);

        var e = Assert.Single(r.Entradas);
        Assert.Equal(Cpf, e.Cpf);
        Assert.Equal(new DateTime(2026, 12, 1, 7, 30, 0), e.PrimeiraEntradaBrasilia);
    }

    // ---------- Situação do dia ----------

    [Fact]
    public void Precedencia_FeriasVenceAfastamentoResumoEEntrada()
    {
        var r = MontarSo(
            batidas: [new BatidaBruta(Cpf, Cpf, "2026-12-01T11:00:00.000Z", false)],
            ferias: [new FeriasBruta(Cpf, "2026-11-20", "2026-12-10", "APROVADA")],
            afastamentos: [new AfastamentoBruto(Cpf, "2026-12-01", "2026-12-01")],
            resumos: [new ResumoBruto(Cpf, 0, true, true)]);

        var e = Assert.Single(r.Entradas);
        Assert.Equal(SituacaoDiaPonto.Ferias, e.Situacao);
        Assert.NotNull(e.PrimeiraEntradaBrasilia); // a entrada continua informada
    }

    [Fact]
    public void Precedencia_AfastamentoVenceResumo()
    {
        var r = MontarSo(
            afastamentos: [new AfastamentoBruto(Cpf, "2026-12-01", "2026-12-01")],
            resumos: [new ResumoBruto(Cpf, 480, true, false)]);

        Assert.Equal(SituacaoDiaPonto.Afastado, Assert.Single(r.Entradas).Situacao);
    }

    [Theory]
    [InlineData(480, false, true, SituacaoDiaPonto.Feriado)]
    [InlineData(480, true, false, SituacaoDiaPonto.Falta)]
    [InlineData(0, false, false, SituacaoDiaPonto.Folga)]
    [InlineData(0, true, true, SituacaoDiaPonto.Feriado)]
    public void Resumo_DefineSituacao_EVenceEntrada(int previstos, bool falta, bool feriado, SituacaoDiaPonto esperado)
    {
        var r = MontarSo(
            batidas: [new BatidaBruta(Cpf, Cpf, "2026-12-01T11:00:00.000Z", false)],
            resumos: [new ResumoBruto(Cpf, previstos, falta, feriado)]);

        Assert.Equal(esperado, Assert.Single(r.Entradas).Situacao);
    }

    [Fact]
    public void SemResumoDoDia_ComEntrada_Trabalhado()
    {
        var r = MontarSo(batidas: [new BatidaBruta(Cpf, Cpf, "2026-12-01T11:00:00.000Z", false)]);

        Assert.Equal(SituacaoDiaPonto.Trabalhado, Assert.Single(r.Entradas).Situacao);
    }

    [Fact]
    public void ResumoDiaNormal_SemEntrada_NaoGeraLinha()
    {
        var r = MontarSo(resumos: [new ResumoBruto(Cpf, 480, false, false)]);

        Assert.Empty(r.Entradas);
    }

    [Theory]
    [InlineData("APROVADA", true)]
    [InlineData("AVISADA", true)]
    [InlineData("CONCLUIDA", true)]
    [InlineData("aprovada ", true)]
    [InlineData("PENDENTE", false)]
    [InlineData("CANCELADA", false)]
    [InlineData(null, false)]
    public void Ferias_SoContaComStatusValido(string? status, bool conta)
    {
        var r = MontarSo(ferias: [new FeriasBruta(Cpf, "2026-11-20", "2026-12-10", status)]);

        if (conta)
        {
            var e = Assert.Single(r.Entradas);
            Assert.Equal(SituacaoDiaPonto.Ferias, e.Situacao);
            Assert.Null(e.PrimeiraEntradaBrasilia);
            Assert.False(e.EntradaEditada);
        }
        else
        {
            Assert.Empty(r.Entradas);
        }
    }

    [Theory]
    [InlineData("2026-12-01", "2026-12-01", true)]
    [InlineData("2026-11-01", "2026-11-30", false)]
    [InlineData("2026-12-02", "2026-12-20", false)]
    public void Ferias_SoQuandoODiaEstaNoGozo(string inicio, string fim, bool conta)
    {
        var r = MontarSo(ferias: [new FeriasBruta(Cpf, inicio, fim, "APROVADA")]);

        Assert.Equal(conta, r.Entradas.Count == 1);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void Afastamento_FimEmAberto_CobreODia(string? fim)
    {
        var r = MontarSo(afastamentos: [new AfastamentoBruto(CpfFormatado, "2026-10-01", fim)]);

        var e = Assert.Single(r.Entradas);
        Assert.Equal(Cpf, e.Cpf);
        Assert.Equal(SituacaoDiaPonto.Afastado, e.Situacao);
        Assert.Null(e.PrimeiraEntradaBrasilia);
    }

    [Fact]
    public void Afastamento_EncerradoAntesDoDia_NaoConta()
    {
        var r = MontarSo(afastamentos: [new AfastamentoBruto(Cpf, "2026-11-20", "2026-11-30")]);

        Assert.Empty(r.Entradas);
    }

    // O tipo do afastamento não é lido (minimização): qualquer afastamento que cubra o dia é só "Afastado", e a
    // categoria AusenciaJustificada não é mais produzida.
    [Fact]
    public void Afastamento_QualquerUmCobrindoODia_ViraAfastado()
    {
        var r = MontarSo(afastamentos:
        [
            new AfastamentoBruto(Cpf, "2026-12-01", "2026-12-01"),
            new AfastamentoBruto(Cpf, "2026-11-01", null),
        ]);

        Assert.Equal(SituacaoDiaPonto.Afastado, Assert.Single(r.Entradas).Situacao);
    }

    // ---------- Tolerância a linha malformada ----------

    [Fact]
    public void LinhasMalformadas_SaoIgnoradasSemDerrubarOLote()
    {
        const string outroCpf = "98765432100";
        var r = MontarSo(
            batidas:
            [
                new BatidaBruta(Cpf, Cpf, "lixo", false),                          // entrada ilegível
                new BatidaBruta(null, null, "2026-12-01T11:00:00.000Z", false),    // sem CPF
                new BatidaBruta("123", "456", "2026-12-01T11:00:00.000Z", false),  // CPF inválido
                new BatidaBruta(null, null, null, null),
                new BatidaBruta(outroCpf, outroCpf, "2026-12-01T11:05:00.000Z", false),
            ],
            ferias: [new FeriasBruta(Cpf, "31/31/2026", "2026-12-10", "APROVADA")],
            afastamentos: [new AfastamentoBruto(Cpf, "2026-12-01", "xx")],
            resumos: [new ResumoBruto(null, 0, false, false)]);

        var e = Assert.Single(r.Entradas);
        Assert.Equal(outroCpf, e.Cpf);
        Assert.Equal(new LinhasIgnoradas(4, 1, 1, 1), r.Ignoradas);
    }

    [Theory]
    [InlineData("2026-12-01", 2026, 12, 1)]
    [InlineData("2026-12-01T00:00:00.000Z", 2026, 12, 1)]
    [InlineData("01/12/2026", 2026, 12, 1)]
    public void AnalisarDia_FormatosConhecidos(string valor, int ano, int mes, int dia) =>
        Assert.Equal(new DateOnly(ano, mes, dia), GrhSqlDateParser.AnalisarDia(valor));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("2026-13-01")]
    [InlineData("ontem")]
    public void AnalisarDia_Invalido_RetornaNulo(string? valor) => Assert.Null(GrhSqlDateParser.AnalisarDia(valor));

    // ---------- Segurança e configuração ----------

    [Theory]
    [InlineData("cid")]
    [InlineData("medico")]
    [InlineData("arquivo")]
    [InlineData("observacao")]
    [InlineData("data_saida")]
    [InlineData("foto")]
    [InlineData("lat")]
    [InlineData("lng")]
    [InlineData("facial")]
    [InlineData("nsr")]
    [InlineData("nome")]
    [InlineData("tipo")]
    [InlineData("motivo")]
    [InlineData("descricao")]
    public void Sql_NaoLeColunaDeSaudeFotoOuGeolocalizacao(string proibida)
    {
        Assert.DoesNotMatch(new Regex($@"\b\w*{proibida}\w*\b", RegexOptions.IgnoreCase), Sql);
        Assert.DoesNotContain("*", Sql); // nada de SELECT *
    }

    [Fact]
    public void Sql_SoLeitura_ECadaConsultaPorColaboradorFiltradaPeloDia()
    {
        Assert.DoesNotMatch(new Regex(@"\b(INSERT|UPDATE|DELETE|MERGE|EXEC|DROP|ALTER|TRUNCATE)\b", RegexOptions.IgnoreCase), Sql);

        var consultas = Sql.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        Assert.Equal(5, consultas.Length);
        Assert.All(consultas.Take(4), c => Assert.Contains("@dia", c));
        Assert.Contains("MAX(sincronizado_em)", consultas[4]);
    }

    [Fact]
    public async Task SemConnectionString_LancaExcecaoClara()
    {
        var cliente = new PontoGrhDbClient(Options.Create(new GrhDbOptions()), NullLogger<PontoGrhDbClient>.Instance);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => cliente.ListarEntradasDoDiaAsync(Dia));
        Assert.Contains("GrhDb:ConnectionString", ex.Message);
        Assert.Contains("GrhDb:PontoConnectionString", ex.Message);
    }

    // O usuário dedicado do ponto (GrhDb:PontoConnectionString) só tem GRANT SELECT nestas colunas (ONBOARDING).
    // Se a consulta passar a ler outra coluna, o GRANT e o ONBOARDING precisam mudar junto.
    [Fact]
    public void Sql_SoUsaAsColunasDoGrantDoUsuarioDoPonto()
    {
        var permitidas = new Dictionary<string, string[]>
        {
            ["b"] = ["colaborador_id", "cpf_solides", "data", "data_entrada", "editada", "sincronizado_em"],
            ["c"] = ["id", "cpf"],
            ["r"] = ["colaborador_id", "data", "minutos_previstos", "falta", "feriado"],
            ["f"] = ["colaborador_id", "gozo_inicio", "gozo_fim", "status"],
            ["a"] = ["colaborador_id", "inicio", "fim"],
        };

        var usadas = Regex.Matches(Sql, @"\b([bcrfa])\.([a-z_]+)").Select(m => (Alias: m.Groups[1].Value, Coluna: m.Groups[2].Value)).Distinct().ToList();

        Assert.NotEmpty(usadas);
        Assert.All(usadas, u => Assert.Contains(u.Coluna, permitidas[u.Alias]));
        Assert.DoesNotContain("cid", Sql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("*", Sql);
    }

    // ---------- Escolha da conexão (privilégio mínimo), sem abrir banco ----------

    [Fact]
    public void Conexao_ComPontoConnectionString_UsaAConexaoDedicada()
    {
        var opcoes = new GrhDbOptions { ConnectionString = "Server=compartilhado;", PontoConnectionString = "Server=ponto;" };

        Assert.Equal("Server=ponto;", EscolherConnectionString(opcoes));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Conexao_SemPontoConnectionString_CaiNaCompartilhada(string? ponto)
    {
        var opcoes = new GrhDbOptions { ConnectionString = "Server=compartilhado;", PontoConnectionString = ponto! };

        Assert.Equal("Server=compartilhado;", EscolherConnectionString(opcoes));
    }

    [Fact]
    public void Conexao_SoPontoConnectionString_Basta()
    {
        Assert.Equal("Server=ponto;", EscolherConnectionString(new GrhDbOptions { PontoConnectionString = "Server=ponto;" }));
    }

    [Fact]
    public void Conexao_NenhumaConfigurada_MensagemCitaAsChavesSemValor()
    {
        var ex = Assert.Throws<InvalidOperationException>(() =>
            EscolherConnectionString(new GrhDbOptions { ConnectionString = " ", PontoConnectionString = "" }));

        Assert.Contains("GrhDb:PontoConnectionString", ex.Message);
        Assert.Contains("GrhDb:ConnectionString", ex.Message);
        Assert.DoesNotContain("Server=", ex.Message);
    }

    [Fact]
    public void Opcoes_PontoConnectionStringVemDaSecaoGrhDb()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["GrhDb:PontoConnectionString"] = "Server=ponto;" })
            .Build();

        var opcoes = ConfigurationBinder.Get<GrhDbOptions>(config.GetSection("GrhDb"))!;

        Assert.Equal("Server=ponto;", opcoes.PontoConnectionString);
        Assert.Equal(string.Empty, opcoes.ConnectionString);
    }
}
