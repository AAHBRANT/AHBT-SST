using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Application.Relatorios;
using AAHBRANT.SST.Domain.Enums;

namespace AAHBRANT.SST.Application.Tests.Relatorios;

// Todos os horários em Brasília. DDS de 07/10 terminou (última assinatura) às 07:30; tolerância padrão de 10 min,
// então quem bateu a entrada depois das 07:40 "chegou após o DDS". Latência padrão do ponto 245 min: o ponto só
// vale a partir da posição 11:35 (07:30 + 4h05); os testes usam a posição 12:00.
public class ConfrontoPontoDdsTests
{
    private static DateTime H(int hora, int minuto) => new(2026, 10, 7, hora, minuto, 0);

    private static readonly DdsConfrontoPonto DdsProprios = new(H(7, 30), TipoDdsSemanal.Proprios);
    private static readonly DateTime Posicao = H(12, 0);

    private static TrabalhadorConfrontoPonto Trab(
        string nome, string? matricula = null, TipoVinculo vinculo = TipoVinculo.Clt,
        bool selecionado = true, bool presente = false, DateTime? presenca = null, bool tecnico = false) =>
        new(Guid.NewGuid(), nome, matricula ?? nome.ToLowerInvariant(), Hash(nome), vinculo, selecionado, presente, presenca, tecnico);

    private static string Hash(string nome) => $"hash-{nome}";

    private static EntradaPontoConfronto Entrada(string nome, DateTime? hora, SituacaoDiaPonto situacao = SituacaoDiaPonto.Trabalhado, bool editada = false) =>
        new(Hash(nome), hora, editada, situacao);

    private static ConfrontoPontoResultado Calcular(
        IEnumerable<TrabalhadorConfrontoPonto> trabalhadores,
        IEnumerable<EntradaPontoConfronto> entradas,
        DdsConfrontoPonto? dds = null,
        OpcoesConfrontoPonto? opcoes = null,
        IEnumerable<string>? cadastrados = null,
        DateTime? posicao = null,
        bool semPosicao = false)
    {
        var lista = trabalhadores.ToList();
        var hashes = (cadastrados ?? Enumerable.Empty<string>())
            .Concat(lista.Where(t => t.CpfHash is not null).Select(t => t.CpfHash!)).ToHashSet();
        return ConfrontoPontoDds.Calcular(dds ?? DdsProprios, lista, entradas.ToList(), hashes, semPosicao ? null : posicao ?? Posicao, opcoes);
    }

    // Entrada de alguém de fora (outra obra), só para o dia não estar vazio.
    private static EntradaPontoConfronto OutraObra => new("hash-outra-obra", H(6, 50), false, SituacaoDiaPonto.Trabalhado);

    // ---- a. bateu ponto sem DDS ----

    [Fact]
    public void ProprioComEntradaSemPresenca_EntraEmBateuPontoSemDds()
    {
        var r = Calcular(new[] { Trab("Ana", presente: false) }, new[] { Entrada("Ana", H(6, 55)) });

        var linha = Assert.Single(r.BateuPontoSemDds);
        Assert.Equal(new LinhaPontoSemDds("Ana", "ana", ForaDaLista: false), linha);
        Assert.Empty(r.DdsSemPonto);
        Assert.Empty(r.ChegouAposDds);
        Assert.False(r.Indisponivel);
        Assert.Equal(Posicao, r.PosicaoEmBrasilia);
    }

    [Fact]
    public void ProprioQueNaoFoiSelecionadoEmNenhumDds_MarcaForaDaLista()
    {
        var r = Calcular(new[] { Trab("Bruno", selecionado: false) }, new[] { Entrada("Bruno", H(7, 0)) });

        Assert.True(Assert.Single(r.BateuPontoSemDds).ForaDaLista);
    }

    [Fact]
    public void DdsSoDeTerceirizados_NaoGeraBateuPontoSemDdsNemChegouApos()
    {
        var dds = new DdsConfrontoPonto(H(7, 30), TipoDdsSemanal.Terceirizados);

        var r = Calcular(
            new[] { Trab("Ana"), Trab("Bruno") },
            new[] { Entrada("Ana", H(6, 55)), Entrada("Bruno", H(8, 0)) },
            dds);

        Assert.Empty(r.BateuPontoSemDds);
        Assert.Empty(r.ChegouAposDds);
    }

    [Fact]
    public void DdsProprioseTerceirizados_AvaliaOsProprios()
    {
        var dds = new DdsConfrontoPonto(H(7, 30), TipoDdsSemanal.ProprioseTerceirizados);

        var r = Calcular(new[] { Trab("Ana") }, new[] { Entrada("Ana", H(6, 55)) }, dds);

        Assert.Single(r.BateuPontoSemDds);
    }

    // ---- b. chegou após o DDS ----

    [Fact]
    public void EntradaDepoisDoFimDoDdsMaisTolerancia_VaiParaChegouAposDds()
    {
        var r = Calcular(new[] { Trab("Carla") }, new[] { Entrada("Carla", H(7, 41)) });

        Assert.Equal(new LinhaConfrontoPonto("Carla", "carla"), Assert.Single(r.ChegouAposDds));
        Assert.Empty(r.BateuPontoSemDds);
    }

    [Fact]
    public void EntradaExatamenteNoLimiteDaTolerancia_AindaEBateuPontoSemDds()
    {
        var r = Calcular(new[] { Trab("Carla") }, new[] { Entrada("Carla", H(7, 40)) });

        Assert.Single(r.BateuPontoSemDds);
        Assert.Empty(r.ChegouAposDds);
    }

    [Fact]
    public void ToleranciaConfiguravel_MudaOLimite()
    {
        var r = Calcular(new[] { Trab("Carla") }, new[] { Entrada("Carla", H(7, 36)) }, opcoes: new OpcoesConfrontoPonto(ToleranciaMinutos: 5));

        Assert.Single(r.ChegouAposDds);
    }

    [Fact]
    public void DdsSemNenhumaAssinatura_NaoHaFimParaComparar_FicaEmBateuPontoSemDds()
    {
        var r = Calcular(new[] { Trab("Carla") }, new[] { Entrada("Carla", H(9, 0)) }, new DdsConfrontoPonto(null, TipoDdsSemanal.Proprios));

        Assert.Single(r.BateuPontoSemDds);
        Assert.Empty(r.ChegouAposDds);
    }

    // ---- c. DDS sem ponto ----

    [Theory]
    [InlineData(SituacaoDiaPonto.Trabalhado)]
    [InlineData(SituacaoDiaPonto.Desconhecida)]
    public void PresenteNoDdsSemEntrada_EmDiaDeTrabalho_EntraEmDdsSemPonto(SituacaoDiaPonto situacao)
    {
        var r = Calcular(
            new[] { Trab("Davi", presente: true, presenca: H(7, 10)) },
            new[] { Entrada("Davi", null, situacao), OutraObra });

        Assert.Equal(new LinhaConfrontoPonto("Davi", "davi"), Assert.Single(r.DdsSemPonto));
    }

    [Fact]
    public void PresenteNoDdsSemNenhumRegistroNoPonto_EntraEmDdsSemPonto()
    {
        var r = Calcular(new[] { Trab("Davi", presente: true, presenca: H(7, 10)) }, new[] { OutraObra });

        Assert.Single(r.DdsSemPonto);
    }

    [Theory]
    [InlineData(SituacaoDiaPonto.Folga)]
    [InlineData(SituacaoDiaPonto.Feriado)]
    [InlineData(SituacaoDiaPonto.Ferias)]
    [InlineData(SituacaoDiaPonto.Afastado)]
    [InlineData(SituacaoDiaPonto.AusenciaJustificada)]
    [InlineData(SituacaoDiaPonto.Falta)]
    public void PresenteNoDdsSemEntrada_EmDiaSemObrigacao_NaoEntraEmNenhumaLista(SituacaoDiaPonto situacao)
    {
        var r = Calcular(
            new[] { Trab("Davi", presente: true, presenca: H(7, 10)) },
            new[] { Entrada("Davi", null, situacao), OutraObra });

        Assert.Empty(r.DdsSemPonto);
        Assert.Empty(r.BateuPontoSemDds);
        Assert.Empty(r.ChegouAposDds);
        Assert.Empty(r.DdsAntesDoPonto);
    }

    [Fact]
    public void AusenteNoDdsESemEntrada_NaoEntraEmNenhumaLista()
    {
        var r = Calcular(new[] { Trab("Davi", presente: false) }, new[] { OutraObra });

        Assert.Empty(r.DdsSemPonto);
        Assert.Empty(r.BateuPontoSemDds);
    }

    // ---- d. DDS antes do ponto (flag) ----

    [Fact]
    public void PresencaAntesDaEntrada_ComFlagLigada_EntraEmDdsAntesDoPonto()
    {
        var r = Calcular(
            new[] { Trab("Eva", presente: true, presenca: H(7, 0)) },
            new[] { Entrada("Eva", H(7, 5)) },
            opcoes: new OpcoesConfrontoPonto(CalcularDdsAntesDoPonto: true));

        Assert.Equal(new LinhaConfrontoPonto("Eva", "eva"), Assert.Single(r.DdsAntesDoPonto));
        Assert.Empty(r.BateuPontoSemDds);
    }

    [Fact]
    public void PresencaAntesDaEntrada_ComFlagDesligada_ListaFicaVazia()
    {
        var r = Calcular(new[] { Trab("Eva", presente: true, presenca: H(7, 0)) }, new[] { Entrada("Eva", H(7, 5)) });

        Assert.Empty(r.DdsAntesDoPonto);
        Assert.False(OpcoesConfrontoPonto.Padrao.CalcularDdsAntesDoPonto);
        Assert.Equal(10, OpcoesConfrontoPonto.Padrao.ToleranciaMinutos);
    }

    [Fact]
    public void PresencaDepoisOuNoMesmoHorarioDaEntrada_NaoEntraEmDdsAntesDoPonto()
    {
        var r = Calcular(
            new[] { Trab("Eva", presente: true, presenca: H(7, 5)), Trab("Fábio", presente: true, presenca: H(7, 20)) },
            new[] { Entrada("Eva", H(7, 5)), Entrada("Fábio", H(6, 50)) },
            opcoes: new OpcoesConfrontoPonto(CalcularDdsAntesDoPonto: true));

        Assert.Empty(r.DdsAntesDoPonto);
    }

    // ---- e. terceiros ----

    [Theory]
    [InlineData(TipoVinculo.Terceirizado)]
    [InlineData(TipoVinculo.PrestadorServico)]
    public void TerceirizadoOuPrestador_NuncaEntraNasListas_SoEContado(TipoVinculo vinculo)
    {
        var r = Calcular(
            new[]
            {
                Trab("Gil", vinculo: vinculo, selecionado: false),
                Trab("Hugo", vinculo: vinculo, presente: true, presenca: H(7, 0)),
                Trab("Iris", vinculo: vinculo),
            },
            new[] { Entrada("Gil", H(6, 50)), Entrada("Iris", H(8, 0)) },
            opcoes: new OpcoesConfrontoPonto(CalcularDdsAntesDoPonto: true));

        Assert.Empty(r.BateuPontoSemDds);
        Assert.Empty(r.DdsSemPonto);
        Assert.Empty(r.ChegouAposDds);
        Assert.Empty(r.DdsAntesDoPonto);
        Assert.Equal(3, r.TerceirosSemConfronto);
        Assert.Equal(0, r.PontosSemCadastro);
    }

    [Theory]
    [InlineData(TipoVinculo.Clt)]
    [InlineData(TipoVinculo.Estagiario)]
    public void VinculosProprios_SaoConfrontados(TipoVinculo vinculo)
    {
        Assert.True(ConfrontoPontoDds.EhProprio(vinculo));
        var r = Calcular(new[] { Trab("Ana", vinculo: vinculo) }, new[] { Entrada("Ana", H(6, 55)) });
        Assert.Single(r.BateuPontoSemDds);
        Assert.Equal(0, r.TerceirosSemConfronto);
    }

    [Fact]
    public void Autonomo_FicaForaDoConfronto_EContaComoSemConfronto()
    {
        Assert.False(ConfrontoPontoDds.EhProprio(TipoVinculo.Autonomo));
        var r = Calcular(
            new[] { Trab("Beto", vinculo: TipoVinculo.Autonomo, presente: true, presenca: H(7, 0)) },
            new[] { Entrada("Outro", H(6, 55)) });
        Assert.Empty(r.BateuPontoSemDds);
        Assert.Empty(r.DdsSemPonto);
        Assert.Equal(1, r.TerceirosSemConfronto);
    }

    // ---- f. técnico responsável ----

    [Fact]
    public void TecnicoResponsavel_FicaForaDeTodoOConfronto()
    {
        var r = Calcular(
            new[]
            {
                Trab("Técnico", tecnico: true),
                Trab("Técnica Terceira", vinculo: TipoVinculo.Terceirizado, tecnico: true),
                Trab("Técnico Presente", presente: true, presenca: H(7, 0), tecnico: true),
            },
            new[] { Entrada("Técnico", H(8, 30), editada: true) },
            opcoes: new OpcoesConfrontoPonto(CalcularDdsAntesDoPonto: true));

        Assert.Empty(r.BateuPontoSemDds);
        Assert.Empty(r.ChegouAposDds);
        Assert.Empty(r.DdsSemPonto);
        Assert.Empty(r.DdsAntesDoPonto);
        Assert.Equal(0, r.TerceirosSemConfronto);
        Assert.Equal(0, r.EntradasEditadas);
        Assert.Equal(0, r.PontosSemCadastro);
    }

    // ---- g. ponto sem cadastro ----

    [Fact]
    public void EntradaDeCpfSemTrabalhador_ContaEmPontosSemCadastro()
    {
        var r = Calcular(
            new[] { Trab("Ana", presente: true, presenca: H(7, 0)) },
            new[]
            {
                Entrada("Ana", H(6, 55)),
                new EntradaPontoConfronto("hash-desconhecido-1", H(6, 40), false, SituacaoDiaPonto.Trabalhado),
                new EntradaPontoConfronto("hash-desconhecido-2", H(7, 50), true, SituacaoDiaPonto.Trabalhado),
                new EntradaPontoConfronto("hash-desconhecido-3", null, false, SituacaoDiaPonto.Folga), // sem batida
                OutraObra, // cadastrado em outra obra: ignorado
            },
            cadastrados: new[] { OutraObra.CpfHash });

        Assert.Equal(2, r.PontosSemCadastro);
        Assert.Empty(r.BateuPontoSemDds);
        Assert.Empty(r.ChegouAposDds);
        Assert.Equal(0, r.EntradasEditadas); // a editada é de quem não tem cadastro
    }

    // ---- h. entrada editada ----

    [Fact]
    public void EntradaEditada_EContadaEAPessoaContinuaClassificada()
    {
        var r = Calcular(
            new[] { Trab("Ana"), Trab("Bruno"), Trab("Carla", presente: true, presenca: H(7, 0)) },
            new[] { Entrada("Ana", H(6, 55), editada: true), Entrada("Bruno", H(8, 0), editada: true), Entrada("Carla", H(6, 50), editada: true) });

        Assert.Equal(3, r.EntradasEditadas);
        Assert.Equal("Ana", Assert.Single(r.BateuPontoSemDds).Nome);
        Assert.Equal("Bruno", Assert.Single(r.ChegouAposDds).Nome);
    }

    // ---- i. ordenação ----

    [Fact]
    public void Listas_SaoOrdenadasPorNome()
    {
        var r = Calcular(
            new[] { Trab("Zeca"), Trab("álvaro"), Trab("Bruno"), Trab("Ângela") },
            new[] { Entrada("Zeca", H(6, 50)), Entrada("álvaro", H(6, 51)), Entrada("Bruno", H(6, 52)), Entrada("Ângela", H(6, 53)) });

        Assert.Equal(new[] { "álvaro", "Ângela", "Bruno", "Zeca" }, r.BateuPontoSemDds.Select(l => l.Nome));
    }

    [Fact]
    public void NomesIguais_DesempatamPelaMatricula()
    {
        var r = Calcular(
            new[] { Trab("Ana", matricula: "300", presente: true, presenca: H(7, 0)), Trab("Ana", matricula: "100", presente: true, presenca: H(7, 1)) },
            new[] { OutraObra });

        // Os dois têm o mesmo hash de teste, mas nenhum tem entrada: ambos são DDS sem ponto.
        Assert.Equal(new[] { "100", "300" }, r.DdsSemPonto.Select(l => l.Matricula));
    }

    // ---- bordas ----

    [Fact]
    public void SemNenhumPontoNoDia_ConfrontoSaiIndisponivel()
    {
        var r = Calcular(new[] { Trab("Davi", presente: true, presenca: H(7, 10)) }, Array.Empty<EntradaPontoConfronto>());

        Assert.True(r.Indisponivel);
        Assert.Equal(ConfrontoPontoDds.MotivoSemBatidas, r.MotivoIndisponivel);
        Assert.Empty(r.DdsSemPonto);
        Assert.Equal(Posicao, r.PosicaoEmBrasilia);
    }

    [Fact]
    public void SemTrabalhadores_ResultadoVazioDisponivel()
    {
        var r = Calcular(Array.Empty<TrabalhadorConfrontoPonto>(), new[] { OutraObra }, cadastrados: new[] { OutraObra.CpfHash });

        Assert.False(r.Indisponivel);
        Assert.Empty(r.BateuPontoSemDds);
        Assert.Empty(r.DdsSemPonto);
        Assert.Empty(r.ChegouAposDds);
        Assert.Empty(r.DdsAntesDoPonto);
        Assert.Equal((0, 0, 0), (r.TerceirosSemConfronto, r.PontosSemCadastro, r.EntradasEditadas));
    }

    [Fact]
    public void TrabalhadorSemCpf_NaoCruzaComOPonto_ESoEContado()
    {
        var semCpf = Trab("Ana", presente: true, presenca: H(7, 0)) with { CpfHash = null };
        var semCpfAusente = Trab("Bia", presente: false) with { CpfHash = null };
        var terceiroSemCpf = Trab("Caio", vinculo: TipoVinculo.Terceirizado, presente: true) with { CpfHash = null };

        var r = Calcular(new[] { semCpf, semCpfAusente, terceiroSemCpf }, new[] { OutraObra });

        // Sem CPF no cadastro não vira "DDS sem ponto" (seria uma acusação falsa): só a contagem.
        Assert.Empty(r.DdsSemPonto);
        Assert.Empty(r.BateuPontoSemDds);
        Assert.Equal(2, r.SemCpfNoCadastro);
        Assert.Equal(1, r.TerceirosSemConfronto); // terceiro continua contado como terceiro
    }

    // ---- ponto desatualizado (latência do G-RH) ----

    [Fact]
    public void PosicaoAntesDoFimDoDdsMaisALatencia_Indisponivel_NaoAcusaDdsSemPonto()
    {
        var r = Calcular(
            new[] { Trab("Davi", presente: true, presenca: H(7, 10)) }, new[] { OutraObra }, posicao: H(11, 34));

        Assert.True(r.Indisponivel);
        Assert.Equal("Ponto ainda não sincronizado até o fim do DDS.", r.MotivoIndisponivel);
        Assert.Equal(ConfrontoPontoDds.MotivoPontoDesatualizado, r.MotivoIndisponivel);
        Assert.Empty(r.DdsSemPonto);
        Assert.Equal(H(11, 34), r.PosicaoEmBrasilia);
    }

    [Fact]
    public void PosicaoExatamenteNoLimite_ConfrontoDisponivel()
    {
        var r = Calcular(
            new[] { Trab("Davi", presente: true, presenca: H(7, 10)) }, new[] { OutraObra }, posicao: H(11, 35));

        Assert.False(r.Indisponivel);
        Assert.Single(r.DdsSemPonto);
    }

    [Fact]
    public void SemPosicaoDoPonto_Indisponivel()
    {
        var r = Calcular(new[] { Trab("Ana") }, new[] { Entrada("Ana", H(6, 55)) }, semPosicao: true);

        Assert.True(r.Indisponivel);
        Assert.Equal(ConfrontoPontoDds.MotivoPontoDesatualizado, r.MotivoIndisponivel);
    }

    [Fact]
    public void SemAssinatura_AReferenciaEOFechamentoDoDds()
    {
        var dds = new DdsConfrontoPonto(null, TipoDdsSemanal.Proprios, EncerradoEmBrasilia: H(8, 0)); // 08:00 + 4h05 = 12:05

        var antes = Calcular(new[] { Trab("Ana") }, new[] { Entrada("Ana", H(6, 55)) }, dds, posicao: H(12, 4));
        var depois = Calcular(new[] { Trab("Ana") }, new[] { Entrada("Ana", H(6, 55)) }, dds, posicao: H(12, 5));

        Assert.True(antes.Indisponivel);
        Assert.False(depois.Indisponivel);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-30)] // negativa vale como 0
    public void LatenciaZeroOuNegativa_SoExigeQueAPosicaoPasseDoFim(int latencia)
    {
        var opcoes = new OpcoesConfrontoPonto(LatenciaPontoMinutos: latencia);

        var r = Calcular(new[] { Trab("Ana") }, new[] { Entrada("Ana", H(6, 55)) }, opcoes: opcoes, posicao: H(7, 30));

        Assert.False(r.Indisponivel);
        Assert.Equal(245, OpcoesConfrontoPonto.Padrao.LatenciaPontoMinutos);
    }

    [Fact]
    public void ToleranciaZero_QualquerMinutoDepoisDoFimEChegouApos()
    {
        var opcoes = new OpcoesConfrontoPonto(ToleranciaMinutos: 0);

        var r = Calcular(
            new[] { Trab("Ana"), Trab("Bia") },
            new[] { Entrada("Ana", H(7, 30)), Entrada("Bia", H(7, 31)) },
            opcoes: opcoes);

        Assert.Equal("Ana", Assert.Single(r.BateuPontoSemDds).Nome);
        Assert.Equal("Bia", Assert.Single(r.ChegouAposDds).Nome);
    }

    [Fact]
    public void ChaveDeOrdenacao_TiraAcentoSemDependerDeCultura()
    {
        Assert.Equal("Angela Conceicao", ConfrontoPontoDds.ChaveDeOrdenacao("Ângela Conceição"));
        Assert.Equal("Joao", ConfrontoPontoDds.ChaveDeOrdenacao("João"));
    }

    [Fact]
    public void EntradaRepetidaParaOMesmoCpf_ValeABatidaMaisCedo()
    {
        var r = Calcular(new[] { Trab("Ana") }, new[] { Entrada("Ana", H(8, 0)), Entrada("Ana", H(6, 55), editada: true) });

        Assert.Single(r.BateuPontoSemDds);
        Assert.Empty(r.ChegouAposDds);
        Assert.Equal(1, r.EntradasEditadas);
    }

    [Fact]
    public void TrabalhadorRepetidoEmDoisDdsDaObra_ApareceUmaVezSo()
    {
        var ana = Trab("Ana");

        var r = Calcular(new[] { ana, ana }, new[] { Entrada("Ana", H(6, 55)) });

        Assert.Single(r.BateuPontoSemDds);
    }

    [Fact]
    public void FabricaIndisponivel_TrazMotivoGenericoEListasVazias()
    {
        var r = ConfrontoPontoDds.Indisponivel(ConfrontoPontoDds.MotivoPontoForaDoAr);

        Assert.True(r.Indisponivel);
        Assert.Equal("Ponto indisponível no momento.", r.MotivoIndisponivel);
        Assert.Empty(r.BateuPontoSemDds);
        Assert.Null(r.PosicaoEmBrasilia);
    }

    [Fact]
    public void TiposDeSaidaDasListas_NaoTemHorarioNemMotivo()
    {
        foreach (var tipo in new[] { typeof(LinhaConfrontoPonto), typeof(LinhaPontoSemDds) })
        {
            var nomes = tipo.GetProperties().Select(p => p.Name).ToList();
            Assert.DoesNotContain(tipo.GetProperties(), p => p.PropertyType == typeof(DateTime) || p.PropertyType == typeof(DateTime?));
            Assert.DoesNotContain(nomes, n => n.Contains("Motivo") || n.Contains("Situacao") || n.Contains("Cpf"));
        }
    }
}
