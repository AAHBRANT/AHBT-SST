using AAHBRANT.SST.Application.Relatorios;
using AAHBRANT.SST.Application.Tests.TestSupport;
using AAHBRANT.SST.Infrastructure.Documentos;
using SixLabors.ImageSharp;

namespace AAHBRANT.SST.Application.Tests.Relatorios;

public class ImagemListaPresencaServiceTests
{
    static ImagemListaPresencaServiceTests() => QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;

    private static readonly DateTime T0 = new(2026, 10, 7, 7, 2, 0);

    private static ListaPresencaDados Dados(int presentes = 20, int ausentes = 2, int? duracao = 39, DateTime? fechadoEm = null, string? tema = "Trabalho em altura") => new(
        Guid.NewGuid(), "Obra de Teste", new DateTime(2026, 10, 7), tema, new DateTime(2026, 10, 8, 8, 0, 0), presentes + ausentes,
        Enumerable.Range(0, presentes).Select(i => new PresencaLinha($"Funcionário {i} da Silva Santos Oliveira", $"{100 + i}", T0.AddMinutes(i))).ToList(),
        Enumerable.Range(0, ausentes).Select(i => new AusenteLinha($"Ausente {i}", $"{900 + i}", i + 1)).ToList(),
        presentes > 0 ? T0 : null, duracao is null ? null : T0.AddMinutes(duracao.Value), duracao, fechadoEm, fechadoEm is null ? null : 68);

    private static (int Largura, int Altura) Gerar(ListaPresencaDados d)
    {
        var png = new ImagemListaPresencaService().Gerar(d);
        Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, png.Take(4).ToArray());
        var info = Image.Identify(png);
        return (info.Width, info.Height);
    }

    [Fact]
    public void GeraPngDe1080DeLargura()
    {
        var (largura, altura) = Gerar(Dados(fechadoEm: new DateTime(2026, 10, 7, 8, 10, 0)));

        Assert.Equal(1080, largura);
        Assert.InRange(altura, 1000, 2400);
    }

    [Fact]
    public void ComMuitaGente_MostraSoOsPrimeirosEContinuaEmUmaImagemSo()
    {
        var poucos = Gerar(Dados(presentes: 16, ausentes: 12));
        var muitos = Gerar(Dados(presentes: 200, ausentes: 150));

        // 200 presentes e 150 ausentes: a imagem corta em 16 e 12 ("e mais N no PDF"), então só cresce a linha mesclada
        // do "e mais" em cada tabela (cerca de 47 px cada).
        Assert.InRange(muitos.Altura - poucos.Altura, 0, 120);
    }

    // Nomes longos quebram linha dentro da célula (nunca cortam): a linha da tabela cresce.
    [Fact]
    public void NomeMuitoLongo_QuebraLinhaNaTabela_SemCortar()
    {
        var longo = string.Join(" ", Enumerable.Repeat("Albuquerque Cavalcanti", 8));
        var baseCurta = Dados(presentes: 1, ausentes: 1) with
        {
            Presentes = new[] { new PresencaLinha("Ana Lima", "1", T0) },
            Ausentes = new[] { new AusenteLinha("Rui Dias", "2", 1) },
        };

        var curto = Gerar(baseCurta);
        var ausenteLongo = Gerar(baseCurta with { Ausentes = new[] { new AusenteLinha(longo, "2", 1) } });
        var presenteLongo = Gerar(baseCurta with { Presentes = new[] { new PresencaLinha(longo, "1", T0) } });

        Assert.True(ausenteLongo.Altura > curto.Altura + 20, $"ausente longo {ausenteLongo.Altura} x curto {curto.Altura}");
        Assert.True(presenteLongo.Altura > curto.Altura + 20, $"presente longo {presenteLongo.Altura} x curto {curto.Altura}");
    }

    [Fact]
    public void Presentes_DuasMetadesSoComNomesCurtos()
    {
        Assert.True(ImagemListaPresencaService.PresentesEmDuasMetades(new[] { "Joana Prado", "Otávio Brandão" }));
        Assert.True(ImagemListaPresencaService.PresentesEmDuasMetades(Array.Empty<string>()));
        Assert.False(ImagemListaPresencaService.PresentesEmDuasMetades(new[] { "Joana Prado", "Júlia Fonseca de Albuquerque" }));
    }

    // Nomes longos: uma tabela só (cada linha é uma pessoa), então 16 presentes ocupam o dobro de linhas de 8;
    // nomes curtos: duas metades, 16 presentes ocupam só 8 linhas.
    [Fact]
    public void Presentes_LayoutConformeOTamanhoDosNomes()
    {
        static ListaPresencaDados Com(int n, string sufixo) => Dados(presentes: n, ausentes: 0) with
        {
            Presentes = Enumerable.Range(0, n).Select(i => new PresencaLinha($"Ana {i}{sufixo}", $"{i}", T0)).ToList(),
        };

        var curtos = Gerar(Com(16, "")).Altura - Gerar(Com(8, "")).Altura;
        var longos = Gerar(Com(16, " de Albuquerque Cavalcanti")).Altura - Gerar(Com(8, " de Albuquerque Cavalcanti")).Altura;

        Assert.True(longos > curtos + 120, $"longos +{longos} x curtos +{curtos}");
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 0)]
    [InlineData(0, 3)]
    public void CasosVazios_NaoQuebram(int presentes, int ausentes)
    {
        var (largura, _) = Gerar(Dados(presentes, ausentes, duracao: null));

        Assert.Equal(1080, largura);
    }

    [Fact]
    public void SemTemaESemFechamento_Gera()
    {
        var (largura, _) = Gerar(Dados(tema: null, fechadoEm: null));

        Assert.Equal(1080, largura);
    }

    // ---- confronto com o ponto (nomes fictícios) ----

    private static readonly string[] Nomes =
    {
        "Joana Prado", "Caio Ventura", "Lívia Montes", "Otávio Brandão", "Rita Salgueiro", "Tomás Aguiar",
        "Vera Lacerda", "Hugo Peixoto", "Nina Carvalhal", "Paulo Serrano", "Irene Bastos", "Lauro Medeiros",
    };

    private static ConfrontoPontoResultado Confronto(int porLista = 3, string? sufixoDoNome = null, bool antesDoPonto = false) => new()
    {
        BateuPontoSemDds = Enumerable.Range(0, porLista)
            .Select(i => new LinhaPontoSemDds($"{Nomes[i % Nomes.Length]}{sufixoDoNome}", $"{500 + i}", ForaDaLista: i % 2 == 1)).ToList(),
        ChegouAposDds = Enumerable.Range(0, Math.Max(1, porLista / 2))
            .Select(i => new LinhaConfrontoPonto($"{Nomes[(i + 4) % Nomes.Length]}{sufixoDoNome}", $"{600 + i}")).ToList(),
        DdsSemPonto = Enumerable.Range(0, Math.Max(1, porLista / 3))
            .Select(i => new LinhaConfrontoPonto($"{Nomes[(i + 8) % Nomes.Length]}{sufixoDoNome}", $"{700 + i}")).ToList(),
        DdsAntesDoPonto = antesDoPonto ? new[] { new LinhaConfrontoPonto("Irene Bastos", "720") } : Array.Empty<LinhaConfrontoPonto>(),
        TerceirosSemConfronto = 4,
        PontosSemCadastro = 2,
        SemCpfNoCadastro = 3,
        EntradasEditadas = 1,
        PosicaoEmBrasilia = new DateTime(2026, 10, 7, 12, 15, 0),
    };

    private static ListaPresencaDados ComConfronto(ConfrontoPontoResultado c, int presentes = 18, int ausentes = 4) =>
        Dados(presentes, ausentes, fechadoEm: new DateTime(2026, 10, 7, 8, 10, 0)) with
        {
            Confronto = c,
            NumerosConfronto = c.Indisponivel ? null : new NumerosConfrontoPonto(presentes + 3, Math.Min(2, ausentes), Math.Min(1, ausentes)),
        };

    // Flag desligada = Confronto nulo nos dados. Mesmo com números do ponto presentes por engano, a imagem tem de sair
    // idêntica (byte a byte) à de um dado montado como antes, sem nenhum campo do confronto; e o painel do ponto,
    // quando existe, muda a altura (prova de que a comparação enxergaria o vazamento).
    [Fact]
    public void SemConfronto_ImagemIgualAAntes()
    {
        var servico = new ImagemListaPresencaService();
        var comoAntes = Dados(18, 4, fechadoEm: new DateTime(2026, 10, 7, 8, 10, 0));
        var referencia = servico.Gerar(comoAntes);
        var referenciaDeNovo = servico.Gerar(comoAntes);
        var semFlag = servico.Gerar(comoAntes with { Confronto = null, NumerosConfronto = new NumerosConfrontoPonto(21, 2, 1) });
        var comPainel = servico.Gerar(ComConfronto(Confronto()));

        Assert.Equal(referencia, referenciaDeNovo); // geração determinística: a comparação abaixo é válida
        Assert.Equal(referencia, semFlag);
        var (r, s, c) = (Image.Identify(referencia), Image.Identify(semFlag), Image.Identify(comPainel));
        Assert.Equal((r.Width, r.Height), (s.Width, s.Height));
        Assert.NotEqual(r.Height, c.Height);
    }

    [Fact]
    public void ComConfronto_GeraPngValido_MaisAlto_ComPainelESecoes()
    {
        var sem = Gerar(Dados(18, 4, fechadoEm: new DateTime(2026, 10, 7, 8, 10, 0)));
        var com = Gerar(ComConfronto(Confronto()));

        Assert.Equal(1080, com.Largura);
        // Painel (rosquinha + barras) e três listas: a página cresce, sem cortar.
        Assert.True(com.Altura > sem.Altura + 400, $"com {com.Altura} x sem {sem.Altura}");
    }

    [Fact]
    public void ComConfrontoIndisponivel_SoARosquinhaEOAviso()
    {
        var sem = Gerar(Dados(18, 4, fechadoEm: new DateTime(2026, 10, 7, 8, 10, 0)));
        var indisponivel = Gerar(ComConfronto(ConfrontoPontoDds.Indisponivel(ConfrontoPontoDds.MotivoPontoForaDoAr)));
        var completo = Gerar(ComConfronto(Confronto()));

        Assert.InRange(indisponivel.Altura, sem.Altura + 100, completo.Altura - 300);
    }

    [Fact]
    public void ListasGrandes_MostramOsPrimeirosEMaisN()
    {
        var poucos = Gerar(ComConfronto(Confronto(porLista: 24)));
        var muitos = Gerar(ComConfronto(Confronto(porLista: 300)));

        // Cada lista mostra no máximo 8 nomes e "e mais N": 300 por lista só acrescenta as linhas do "e mais".
        Assert.InRange(muitos.Altura - poucos.Altura, 0, 120);
    }

    [Fact]
    public void NomesLongos_EDdsAntesDoPonto_NaoQuebram()
    {
        var (largura, altura) = Gerar(ComConfronto(
            Confronto(sufixoDoNome: " de Albuquerque Cavalcanti Figueiredo Nascimento Vasconcelos Junior", antesDoPonto: true), presentes: 0, ausentes: 0));

        Assert.Equal(1080, largura);
        Assert.True(altura > 1000);
    }

    [Fact]
    public void NotaDoPonto_TemPosicaoEContagensDaObra_SemBatidasSemCadastroNemHorarioDeBatida()
    {
        var nota = ImagemListaPresencaService.TextoDaNotaDoPonto(Confronto());

        Assert.Equal("Ponto do G-RH na posição de 12:15  ·  4 terceiros/autônomos sem confronto  ·  3 sem CPF no cadastro do SST  ·  " +
            "1 entrada editada manualmente", nota);
        // Batidas sem cadastro no SST são da empresa toda: não aparecem na imagem de uma obra.
        Assert.DoesNotContain("sem cadastro", nota);
        Assert.Null(ImagemListaPresencaService.TextoDaNotaDoPonto(ConfrontoPontoDds.Indisponivel("x")));
    }

    [Fact]
    public void NotaDoPonto_SoBatidasSemCadastro_NaoGeraNota()
    {
        var c = new ConfrontoPontoResultado { PontosSemCadastro = 7 };

        Assert.Null(ImagemListaPresencaService.TextoDaNotaDoPonto(c));
    }

    [Fact]
    public void NotaDoPonto_EmCulturaInvariante()
    {
        using var _ = new CulturaHostil(); // separador de hora "."

        Assert.StartsWith("Ponto do G-RH na posição de 12:15", ImagemListaPresencaService.TextoDaNotaDoPonto(Confronto()));
    }

    // Verificação visual: grava os PNGs de exemplo só quando SST_EXEMPLO_IMAGEM_DIR aponta para uma pasta; sem a
    // variável o teste sai como IGNORADO (não como aprovado vazio). Ex.:
    // SST_EXEMPLO_IMAGEM_DIR=C:\temp dotnet test --filter "FullyQualifiedName~ExemploVisual"
    [FactComPastaDeExemplo]
    public void ExemploVisual_GravaPngsQuandoPedido()
    {
        var pasta = Environment.GetEnvironmentVariable(FactComPastaDeExemploAttribute.Variavel)!;
        Directory.CreateDirectory(pasta);

        var exemplo = new ListaPresencaDados(
            Guid.NewGuid(), "Obra Residencial Jardim das Acácias", new DateTime(2026, 10, 7), "Trabalho em altura",
            new DateTime(2026, 10, 7, 12, 20, 0), 22,
            Nomes.Take(12).Concat(new[] { "Sofia Rangel", "Bruno Teles", "Clara Duarte", "Diego Fontes", "Elisa Moura", "Fábio Neves" })
                .Select((n, i) => new PresencaLinha(n, $"{100 + i}", T0.AddMinutes(i * 2))).ToList(),
            new[] { new AusenteLinha("Gustavo Lemos", "201", 1), new AusenteLinha("Helena Prates", "202", 3),
                new AusenteLinha("Igor Sampaio", "203", 1), new AusenteLinha("Júlia Fonseca de Albuquerque Cavalcanti", "204", 2) },
            T0, T0.AddMinutes(36), 36, new DateTime(2026, 10, 7, 8, 10, 0), 68,
            new ConfrontoPontoResultado
            {
                BateuPontoSemDds = new[]
                {
                    new LinhaPontoSemDds("Gustavo Lemos", "201", false), new LinhaPontoSemDds("Helena Prates", "202", false),
                    new LinhaPontoSemDds("Marcos Tavares", "305", true),
                },
                ChegouAposDds = new[] { new LinhaConfrontoPonto("Igor Sampaio", "203") },
                DdsSemPonto = new[] { new LinhaConfrontoPonto("Caio Ventura", "101") },
                TerceirosSemConfronto = 5, PontosSemCadastro = 1, SemCpfNoCadastro = 1, EntradasEditadas = 2,
                PosicaoEmBrasilia = new DateTime(2026, 10, 7, 12, 15, 0),
            },
            new NumerosConfrontoPonto(21, 2, 1));

        File.WriteAllBytes(Path.Combine(pasta, "lista-presenca-confronto-exemplo.png"), new ImagemListaPresencaService().Gerar(exemplo));
        File.WriteAllBytes(Path.Combine(pasta, "lista-presenca-confronto-exemplo-indisponivel.png"), new ImagemListaPresencaService().Gerar(
            exemplo with { Confronto = ConfrontoPontoDds.Indisponivel(ConfrontoPontoDds.MotivoPontoForaDoAr), NumerosConfronto = null }));

        // Lista grande: 30 presentes e 12 ausentes com nomes longos, confronto com listas acima do limite.
        string Longo(int i) => $"{Nomes[i % Nomes.Length]} de Albuquerque{(i % 3 == 0 ? " Cavalcanti Figueiredo Vasconcelos" : "")}";
        var grande = exemplo with
        {
            Total = 42,
            Presentes = Enumerable.Range(0, 30).Select(i => new PresencaLinha(Longo(i), $"{1000 + i}", T0.AddMinutes(i))).ToList(),
            Ausentes = Enumerable.Range(0, 12).Select(i => new AusenteLinha(Longo(i + 5), i == 4 ? null : $"{2000 + i}", i % 4 + 1)).ToList(),
            Confronto = new ConfrontoPontoResultado
            {
                BateuPontoSemDds = Enumerable.Range(0, 11).Select(i => new LinhaPontoSemDds(Longo(i + 5), $"{2000 + i}", i % 4 == 3)).ToList(),
                ChegouAposDds = Enumerable.Range(0, 2).Select(i => new LinhaConfrontoPonto(Longo(i + 1), $"{2100 + i}")).ToList(),
                DdsSemPonto = new[] { new LinhaConfrontoPonto(Longo(3), "1003") },
                DdsAntesDoPonto = new[] { new LinhaConfrontoPonto(Longo(6), "1006") },
                TerceirosSemConfronto = 5, PontosSemCadastro = 1, SemCpfNoCadastro = 1, EntradasEditadas = 2,
                PosicaoEmBrasilia = new DateTime(2026, 10, 7, 12, 15, 0),
            },
            NumerosConfronto = new NumerosConfrontoPonto(36, 9, 2),
        };
        File.WriteAllBytes(Path.Combine(pasta, "lista-presenca-confronto-exemplo-grande.png"), new ImagemListaPresencaService().Gerar(grande));
    }
}

// [Fact] que só roda com SST_EXEMPLO_IMAGEM_DIR definida; sem ela, o xUnit marca o teste como ignorado.
public sealed class FactComPastaDeExemploAttribute : FactAttribute
{
    public const string Variavel = "SST_EXEMPLO_IMAGEM_DIR";

    public FactComPastaDeExemploAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(Variavel)))
            Skip = $"Defina {Variavel} com uma pasta para gravar os PNGs de exemplo.";
    }
}
