using AAHBRANT.SST.Application.EntregasEpi;
using AAHBRANT.SST.Application.Trabalhadores.Queries;
using AAHBRANT.SST.Domain.Enums;
using AAHBRANT.SST.Infrastructure.Trabalhadores;

namespace AAHBRANT.SST.Infrastructure.Tests.Documentos;

// Página de resumo do Relatório de Fiscalização (cards + gráficos do perfil). Os números seguem as
// regras de PerfilGeralTab.tsx — se mudarem lá, mudam aqui.
public class RelatorioFiscalizacaoResumoTests
{
    static RelatorioFiscalizacaoResumoTests()
    {
        QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;
    }

    private static readonly DateTime Hoje = new(2026, 10, 6);

    [Fact]
    public void ContarStatusEpis_SeparaEmDiaVencendoEVencido()
    {
        var perfil = CriarPerfil(episAtivos: new[]
        {
            Epi(validade: null),                  // sem validade: em dia
            Epi(validade: Hoje.AddDays(31)),      // em dia
            Epi(validade: Hoje.AddDays(30)),      // limite: ainda vencendo
            Epi(validade: Hoje),                  // vence hoje: vencendo
            Epi(validade: Hoje.AddDays(-1)),      // vencido
        });

        var (emDia, vencendo, vencido) = ResumoGraficosFiscalizacao.ContarStatusEpis(perfil, Hoje);

        Assert.Equal(2, emDia);
        Assert.Equal(2, vencendo);
        Assert.Equal(1, vencido);
    }

    [Fact]
    public void GerarSvgRosca_FatiaUnica_DesenhaCirculoCompleto_ESemFatiaZeradaNoCaminho()
    {
        var svg = ResumoGraficosFiscalizacao.GerarSvgRosca(new[]
        {
            new ResumoGraficosFiscalizacao.FatiaRosca("Em dia", 4, "#2e7d4f"),
            new ResumoGraficosFiscalizacao.FatiaRosca("Vencido", 0, "#b3261e"),
        });

        Assert.DoesNotContain("<path", svg);
        Assert.Contains("#2e7d4f", svg);
        Assert.DoesNotContain("#b3261e", svg);
    }

    [Fact]
    public void GerarSvgRosca_DuasFatias_UsaUmArcoPorFatia()
    {
        var svg = ResumoGraficosFiscalizacao.GerarSvgRosca(new[]
        {
            new ResumoGraficosFiscalizacao.FatiaRosca("Participou", 18, "#2e7d4f"),
            new ResumoGraficosFiscalizacao.FatiaRosca("Não participou", 2, "#b3261e"),
        });

        Assert.Equal(2, svg.Split("<path").Length - 1);
    }

    [Fact]
    public void Gerar_PerfilCompleto_ProduzPdf()
    {
        var perfil = CriarPerfil(
            episAtivos: new[] { Epi(Hoje.AddDays(90)), Epi(Hoje.AddDays(10)), Epi(Hoje.AddDays(-5)) },
            assiduidade: new AssiduidadeDdsDto(20, 18),
            motivos: new List<MotivoTrocaEpiDto> { new(MotivoEntregaEpi.Dano, 2), new(MotivoEntregaEpi.Extravio, 1) },
            frequencia: new List<FrequenciaTrocaEpiDto>
            {
                new(Guid.NewGuid(), "Luva de vaqueta", 3), new(Guid.NewGuid(), "Capacete classe B", 2), new(Guid.NewGuid(), "Óculos de proteção", 1),
            });

        var pdf = new RelatorioFiscalizacaoPdfService().Gerar(perfil);

        Assert.True(pdf.Length > 1000);
        Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(pdf, 0, 4));

        // Permite conferir o visual: ARQUIVO_PDF_RELATORIO=<caminho> dotnet test --filter ...
        var destino = Environment.GetEnvironmentVariable("ARQUIVO_PDF_RELATORIO");
        if (!string.IsNullOrWhiteSpace(destino)) File.WriteAllBytes(destino, pdf);
    }

    [Fact]
    public void Gerar_SemNenhumDado_ProduzPdfComAvisosEmVezDeGraficos()
    {
        var pdf = new RelatorioFiscalizacaoPdfService().Gerar(CriarPerfil());

        Assert.True(pdf.Length > 1000);
        var destino = Environment.GetEnvironmentVariable("ARQUIVO_PDF_RELATORIO_VAZIO");
        if (!string.IsNullOrWhiteSpace(destino)) File.WriteAllBytes(destino, pdf);
    }

    // Grade de identificação do relatório (mesma da Ficha de EPI), com foto de cadastro à direita.
    private static byte[] FotoDeTeste()
    {
        using var img = new SixLabors.ImageSharp.Image<SixLabors.ImageSharp.PixelFormats.Rgba32>(200, 260);
        for (var y = 0; y < 260; y++)
            for (var x = 0; x < 200; x++)
            {
                var dx = (x - 100) / 62.0; var dy = (y - 110) / 78.0;
                img[x, y] = dx * dx + dy * dy < 1
                    ? new SixLabors.ImageSharp.PixelFormats.Rgba32(201, 155, 122)
                    : (y > 215 ? new SixLabors.ImageSharp.PixelFormats.Rgba32(74, 106, 134) : new SixLabors.ImageSharp.PixelFormats.Rgba32(122, 106, 90));
            }
        using var ms = new MemoryStream();
        img.Save(ms, new SixLabors.ImageSharp.Formats.Jpeg.JpegEncoder());
        return ms.ToArray();
    }

    [Fact]
    public void Gerar_ComIdentificacaoEFoto_ProduzPdfComGrade()
    {
        var perfil = CriarPerfil(episAtivos: new[] { Epi(Hoje.AddDays(90)) }, assiduidade: new AssiduidadeDdsDto(20, 18));
        var identificacao = new AAHBRANT.SST.Application.Trabalhadores.IdentificacaoRelatorioFiscalizacao(
            FotoDeTeste(), "CONSORCIO PONTE RIO CUIA", "57.622.394/0001-37");

        var pdf = new RelatorioFiscalizacaoPdfService().Gerar(perfil, identificacao);

        Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(pdf, 0, 4));
        var destino = Environment.GetEnvironmentVariable("ARQUIVO_PDF_RELATORIO_IDENT");
        if (!string.IsNullOrWhiteSpace(destino)) File.WriteAllBytes(destino, pdf);
    }

    [Fact]
    public void Gerar_SemFotoNemDadosDaObra_UsaAvisosEmVezDeQuebrar()
    {
        var pdf = new RelatorioFiscalizacaoPdfService().Gerar(CriarPerfil(), identificacao: null);

        Assert.True(pdf.Length > 1000);
    }

    [Fact]
    public void Gerar_FotoCorrompida_NaoDerrubaORelatorio()
    {
        var identificacao = new AAHBRANT.SST.Application.Trabalhadores.IdentificacaoRelatorioFiscalizacao(
            new byte[] { 1, 2, 3, 4 }, null, null);

        var pdf = new RelatorioFiscalizacaoPdfService().Gerar(CriarPerfil(), identificacao);

        Assert.True(pdf.Length > 1000);
    }

    [Fact]
    public void LinhaOcorrencia_Testemunha_MostraRotuloSemGravidadeNemAfastamento()
    {
        var data = new DateTime(2026, 10, 5);
        var testemunha = new OcorrenciaDto(Guid.NewGuid(), TipoOcorrencia.Acidente, data, "Bloco A", "d",
            GravidadeAcidente.ComAfastamento, true, 12, StatusAcidente.Concluido, PapelEnvolvido.Testemunha);
        var envolvido = testemunha with { Papel = PapelEnvolvido.Envolvido };

        var linhaTestemunha = RelatorioFiscalizacaoPdfService.LinhaOcorrencia(testemunha);
        var linhaEnvolvido = RelatorioFiscalizacaoPdfService.LinhaOcorrencia(envolvido);

        Assert.Contains("Testemunha", linhaTestemunha);
        Assert.DoesNotContain("gravidade", linhaTestemunha);
        Assert.DoesNotContain("afastamento", linhaTestemunha);
        Assert.Contains("gravidade ComAfastamento", linhaEnvolvido);
        Assert.Contains("12 dia(s) de afastamento", linhaEnvolvido);
    }

    [Fact]
    public void Gerar_ComOcorrenciaDeTestemunha_GeraPdf()
    {
        var perfil = CriarPerfil() with
        {
            Ocorrencias = new List<OcorrenciaDto>
            {
                new(Guid.NewGuid(), TipoOcorrencia.Acidente, new DateTime(2026, 10, 5), "Bloco A", "d",
                    GravidadeAcidente.ComAfastamento, true, 12, StatusAcidente.Concluido, PapelEnvolvido.Testemunha),
            },
        };

        var pdf = new RelatorioFiscalizacaoPdfService().Gerar(perfil, identificacao: null);

        Assert.True(pdf.Length > 1000);
    }

    [Fact]
    public void Gerar_ComAssinaturaComFoto_AplicaMarcaConfidencialNasDuasFotos()
    {
        var sigId = Guid.NewGuid();
        var foto = FotoDeTeste();
        var perfil = CriarPerfil() with
        {
            Assinaturas = new List<AssinaturaPerfilDto>
            {
                new(sigId, Guid.NewGuid(), "EntregaEpi", Guid.NewGuid(), MetodoAutenticacaoAssinatura.ReconhecimentoFacial,
                    new DateTime(2026, 11, 5, 14, 30, 0, DateTimeKind.Utc), "10.0.0.1", true, true, "ABC123HASH", foto, "image/jpeg"),
            },
        };
        var identificacao = new AAHBRANT.SST.Application.Trabalhadores.IdentificacaoRelatorioFiscalizacao(
            foto, "CONSORCIO PONTE RIO CUIA", "57.622.394/0001-37",
            new Dictionary<Guid, byte[]> { [sigId] = foto });

        var pdf = new RelatorioFiscalizacaoPdfService().Gerar(perfil, identificacao);

        using var doc = UglyToad.PdfPig.PdfDocument.Open(pdf);
        var texto = string.Join("\n", doc.GetPages().Select(p => p.Text));
        // Faixa de sigilo + 2 fotos (cadastrada e assinatura), cada uma com sombra + frente de "CONFIDENCIAL".
        var ocorrencias = texto.Split("CONFIDENCIAL").Length - 1;
        Assert.True(ocorrencias >= 3, $"Esperado 'CONFIDENCIAL' na faixa e sobre as fotos; encontrado {ocorrencias} vez(es).");
        Assert.Contains("Entrega de EPI", texto);
        Assert.Contains("Reconhecimento facial", texto);
        Assert.DoesNotContain("EntregaEpi", texto);
        Assert.DoesNotContain("ReconhecimentoFacial", texto);
        Assert.Contains("AAHBRANT ENGENHARIA E CONSTRUÇÕES", texto); // rodapé institucional SGI
    }

    [Fact]
    public void EstamparConfidencial_FotoValida_DevolveJpegComMarca()
    {
        var foto = FotoDeTeste();
        var estampada = AAHBRANT.SST.Infrastructure.Documentos.CertificadoAssinaturasPdf.EstamparConfidencial(
            foto, new DateTime(2026, 11, 5, 14, 30, 0, DateTimeKind.Utc), retrato34: true);

        Assert.NotNull(estampada);
        Assert.True(estampada.Length > 500);
        // Cabeçalho JPEG (FF D8)
        Assert.Equal(0xFF, estampada[0]);
        Assert.Equal(0xD8, estampada[1]);
    }

    private static EntregaEpiDto Epi(DateTime? validade) => new(
        Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Hoje.AddDays(-60), null, validade, 1, null, null, null, null, null, null, null);

    private static PerfilCompletoTrabalhadorDto CriarPerfil(
        IEnumerable<EntregaEpiDto>? episAtivos = null,
        AssiduidadeDdsDto? assiduidade = null,
        List<MotivoTrocaEpiDto>? motivos = null,
        List<FrequenciaTrocaEpiDto>? frequencia = null) => new(
        Guid.NewGuid(), "Alan Franklin dos Santos", "30", "000.000.000-00", null,
        Guid.NewGuid(), "CONSORCIO PONTE RIO CUIA", Guid.NewGuid(), "Ajudante Geral",
        TipoVinculo.Clt, new DateTime(2026, 7, 1), false, false, null, "APTO",
        new List<AAHBRANT.SST.Application.Asos.AsoDto>(), (episAtivos ?? Array.Empty<EntregaEpiDto>()).ToList(), frequencia ?? new List<FrequenciaTrocaEpiDto>(),
        new List<AAHBRANT.SST.Application.Treinamentos.TreinamentoDto>(),
        assiduidade ?? new AssiduidadeDdsDto(0, 0),
        new List<RiscoExpostoDto>(), new List<OcorrenciaDto>(), new List<AssinaturaPerfilDto>(),
        (motivos ?? new List<MotivoTrocaEpiDto>()).Sum(m => m.Quantidade), motivos ?? new List<MotivoTrocaEpiDto>(),
        null, null, null, null);
}
