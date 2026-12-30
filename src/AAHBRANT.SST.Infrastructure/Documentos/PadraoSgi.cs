using QuestPDF.Drawing;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace AAHBRANT.SST.Infrastructure.Documentos;

// Padrão documental do SGI (Manual de Padronização Documental AAHBRANT, publicado no G-POLI) aplicado
// aos PDFs do G-SST: A4 retrato, margens de 2,5 cm (cabeçalho e rodapé a 1,25 cm), Montserrat,
// cabeçalho institucional em tabela de 4 linhas, rodapé "Propriedade da AAHBRANT...", Controle de
// Revisões como primeiro elemento, títulos em marsala (até 4 níveis), tabelas numeradas com "Fonte:"
// e figuras numeradas com legenda.
//
// Fonte: o Manual pede Arial 9 pt no cabeçalho/rodapé, mas Arial não pode ser embutida (licença) e o
// contêiner Linux não a tem — usamos a Montserrat (fonte principal do próprio Manual) em tudo, embutida
// no assembly (SIL OFL 1.1, Assets/Fontes/OFL.txt), as mesmas faces já usadas pelo G-QUALI.
internal static class PadraoSgi
{
    public const string Fonte = "Montserrat";
    public const string Marsala = "#670000";
    public const string Champagne = "#EBE9AD";
    public const string CinzaLinha = "#D9D9D9";
    public const string AzulInstitucional = "#1F4E79"; // provisório: o Manual não traz o código da cor

    private static readonly Lazy<bool> FontesRegistradas = new(() =>
    {
        foreach (var arquivo in new[] { "montserrat-400.ttf", "montserrat-600.ttf", "montserrat-700.ttf" })
        {
            using var recurso = typeof(PadraoSgi).Assembly.GetManifestResourceStream(
                $"AAHBRANT.SST.Infrastructure.Documentos.Assets.Fontes.{arquivo}")
                ?? throw new InvalidOperationException($"Fonte embutida não encontrada: {arquivo}.");
            FontManager.RegisterFont(recurso);
        }
        return true;
    });

    internal static readonly Lazy<byte[]?> LogoAahbrant = new(() =>
    {
        using var stream = typeof(PadraoSgi).Assembly.GetManifestResourceStream(
            "AAHBRANT.SST.Infrastructure.Documentos.Assets.logo-aahbrant.png");
        if (stream is null) return null;
        using var memoria = new MemoryStream();
        stream.CopyTo(memoria);
        return memoria.ToArray();
    });

    public record Identificacao(
        string Titulo,
        string? Subtitulo,
        string Codigo,
        DateTime Data,
        string Unidade,
        string AreaResponsavel,
        string Revisao);

    // Página padrão para os demais documentos: fonte registrada, A4 e margens SGI. Documentos em
    // paisagem (APR, DDS Semanal, Cronograma, Certificado) mantêm a orientação e margens menores até o
    // SGI decidir a exceção — a tabela larga deles não cabe em retrato com 2,5 cm.
    public static void Pagina(PageDescriptor pagina, bool paisagem = false)
    {
        _ = FontesRegistradas.Value;
        if (paisagem)
        {
            pagina.Size(PageSizes.A4.Landscape());
            pagina.MarginHorizontal(1.5f, Unit.Centimetre);
            pagina.MarginVertical(1f, Unit.Centimetre);
        }
        else
        {
            pagina.Size(PageSizes.A4);
            pagina.MarginHorizontal(2.5f, Unit.Centimetre);
            pagina.MarginVertical(1.25f, Unit.Centimetre);
        }
    }

    public static void ConfigurarPagina(PageDescriptor pagina)
    {
        _ = FontesRegistradas.Value;
        pagina.Size(PageSizes.A4);
        pagina.MarginHorizontal(2.5f, Unit.Centimetre);
        pagina.MarginVertical(1.25f, Unit.Centimetre);
        pagina.DefaultTextStyle(t => t.FontFamily(Fonte).FontSize(10).LineHeight(1.5f).FontColor(Colors.Black));
    }

    // Cabeçalho institucional: Logo e Título mesclados nas linhas 1–3; Código, Data e Página em pares
    // rótulo/valor; Unidade, Área Responsável e Revisão na 4ª linha. 9 pt, preto, só bordas horizontais.
    public static void Cabecalho(IContainer container, Identificacao id, IReadOnlyList<string>? linhasExtras = null, float espacoAbaixoCm = 1.25f)
    {
        container.PaddingBottom(espacoAbaixoCm, Unit.Centimetre).DefaultTextStyle(t => t.FontSize(9).LineHeight(1.2f)).Table(tabela =>
        {
            tabela.ColumnsDefinition(c =>
            {
                c.ConstantColumn(160);
                c.RelativeColumn();
                c.ConstantColumn(48);
                c.ConstantColumn(120);
            });

            static IContainer Celula(IContainer c) =>
                c.BorderTop(0.75f).BorderBottom(0.75f).BorderColor(Colors.Black).PaddingVertical(3).PaddingHorizontal(4).AlignMiddle();

            // A logo (proporção ~4,6:1) ocupa a largura toda da coluna e fica centralizada na altura das 3 linhas.
            tabela.Cell().RowSpan(3).BorderTop(0.75f).BorderBottom(0.75f).BorderColor(Colors.Black).PaddingVertical(2).PaddingHorizontal(2).AlignMiddle().Element(c =>
            {
                if (LogoAahbrant.Value is { } logo) c.Image(logo).FitWidth();
            });
            tabela.Cell().RowSpan(3).Element(Celula).AlignCenter().Column(col =>
            {
                col.Item().AlignCenter().Text(id.Titulo.ToUpperInvariant()).Bold().FontSize(10);
                if (!string.IsNullOrWhiteSpace(id.Subtitulo))
                    col.Item().AlignCenter().Text(id.Subtitulo);
            });

            tabela.Cell().Element(Celula).Text("Código").Bold();
            tabela.Cell().Element(Celula).Text(id.Codigo);
            tabela.Cell().Element(Celula).Text("Data").Bold();
            tabela.Cell().Element(Celula).Text(id.Data.ToString("dd/MM/yyyy"));
            tabela.Cell().Element(Celula).Text("Página").Bold();
            tabela.Cell().Element(Celula).Text(t =>
            {
                t.Span("Página ");
                t.CurrentPageNumber();
                t.Span(" de ");
                t.TotalPages();
            });

            tabela.Cell().ColumnSpan(4).Element(Celula).Text(t =>
            {
                t.Span("Unidade: ").Bold();
                t.Span(id.Unidade);
                t.Span("   |   Área Responsável: ").Bold();
                t.Span(id.AreaResponsavel);
                t.Span("   |   Revisão: ").Bold();
                t.Span(id.Revisao);
            });

            // Metadados próprios do documento (ex.: APR: nº, local, referência) numa 5ª linha.
            if (linhasExtras is { Count: > 0 })
                tabela.Cell().ColumnSpan(4).Element(Celula).Text(string.Join("   |   ", linhasExtras));
        });
    }

    // Rodapé institucional (3 linhas, 9 pt negrito, centralizado). Abaixo, em corpo menor, a validação
    // pública/assinatura digital que todo documento do G-SST já carregava (protocolo, chave, QR).
    // Rodapé institucional do SGI sem a linha de validação (documentos sem rastreabilidade digital).
    public static void RodapeInstitucional(ColumnDescriptor coluna) =>
        coluna.Item().AlignCenter().DefaultTextStyle(t => t.FontSize(9).Bold().LineHeight(1.2f)).Column(c =>
        {
            c.Item().AlignCenter().Text("Propriedade da");
            c.Item().AlignCenter().Text("AAHBRANT ENGENHARIA E CONSTRUÇÕES");
            c.Item().AlignCenter().Text("uso exclusivamente interno");
        });

    // Cópia aberta por QR Code sem login: não leva "uso exclusivamente interno" nem o link de validação.
    public static void RodapeConsultaPublica(ColumnDescriptor coluna) =>
        coluna.Item().PaddingTop(3).BorderTop(0.5f).BorderColor(CinzaLinha).PaddingTop(2).DefaultTextStyle(t => t.FontSize(8).LineHeight(1.2f)).Column(c =>
        {
            c.Item().AlignCenter().Text("AAHBRANT ENGENHARIA E CONSTRUÇÕES").Bold();
            c.Item().AlignCenter().Text($"Versão para consulta pública, sem assinaturas. Emitida em {HorarioBrasilia.Agora:dd/MM/yyyy HH:mm}.");
        });

    public static void Rodape(ColumnDescriptor coluna, string conteudoHash, string urlValidacaoPublica, byte[] qrCodePng, bool temAssinatura)
    {
        RodapeInstitucional(coluna);

        var chaveCurta = conteudoHash.Length >= 8 ? $"{conteudoHash[..4]}-{conteudoHash[4..8]}".ToUpperInvariant() : conteudoHash;
        coluna.Item().PaddingTop(3).BorderTop(0.5f).BorderColor(CinzaLinha).PaddingTop(2).Row(linha =>
        {
            linha.RelativeItem().AlignMiddle().DefaultTextStyle(t => t.FontSize(6.5f).LineHeight(1.2f).FontColor(Colors.Grey.Darken2)).Column(c =>
            {
                if (temAssinatura)
                    c.Item().AlignCenter().Text("Documento assinado digitalmente conforme MP nº 2.200-2/2001 e Lei nº 14.063/2020.");
                c.Item().AlignCenter().Text($"Validável em {urlValidacaoPublica} — chave {chaveCurta} | Emitido em {HorarioBrasilia.Agora:dd/MM/yyyy HH:mm}");
            });
            linha.ConstantItem(34).Image(qrCodePng).FitArea();
        });
    }

    public static void Capitulo(ColumnDescriptor coluna, string texto) =>
        coluna.Item().PaddingTop(6).Text(texto.ToUpperInvariant()).FontSize(12).Bold().FontColor(Marsala);

    public static void Subcapitulo(ColumnDescriptor coluna, string texto) =>
        coluna.Item().Text(texto).FontSize(11).Bold().FontColor(Marsala);

    public static void Paragrafo(ColumnDescriptor coluna, string texto) =>
        coluna.Item().Text(texto).Justify().ParagraphFirstLineIndentation(1.25f, Unit.Centimetre);

    // Tabela SGI: título numerado acima, cabeçalho marsala em negrito, conteúdo centralizado, só linhas
    // horizontais cinza, "Fonte:" abaixo.
    public static void Tabela(ColumnDescriptor coluna, int numero, string titulo, string[] colunas, float[] larguras,
        IEnumerable<string[]> linhas, string fonte = "Elaboração própria.", Func<int, string, string?>? corTexto = null)
    {
        coluna.Item().Column(bloco =>
        {
            bloco.Item().EnsureSpace(80).Text($"Tabela {numero} – {titulo}").Bold();
            bloco.Item().DefaultTextStyle(t => t.LineHeight(1.2f)).Table(tabela =>
            {
                tabela.ColumnsDefinition(c => { foreach (var l in larguras) c.RelativeColumn(l); });
                tabela.Header(h =>
                {
                    foreach (var nome in colunas)
                        h.Cell().Background(Marsala).Padding(4).AlignCenter().AlignMiddle().Text(nome).Bold().FontColor(Colors.White);
                });
                foreach (var linha in linhas)
                {
                    for (var i = 0; i < linha.Length; i++)
                    {
                        var texto = tabela.Cell().BorderBottom(0.5f).BorderColor(CinzaLinha).Padding(4).AlignCenter().AlignMiddle().Text(linha[i]);
                        if (corTexto?.Invoke(i, linha[i]) is { } cor) texto.Bold().FontColor(cor);
                    }
                }
            });
            bloco.Item().Text($"Fonte: {fonte}").FontSize(9);
        });
    }

    public static void ControleRevisoes(ColumnDescriptor coluna, string revisao, DateTime data, string descricao, string responsavel) =>
        Tabela(coluna, 1, "Controle de Revisões", new[] { "Revisão", "Data", "Descrição da Alteração", "Responsável" },
            new[] { 1f, 1.3f, 3.5f, 2.2f }, new[] { new[] { revisao, data.ToString("dd/MM/yyyy"), descricao, responsavel } });

    public enum TipoAviso { Importante, Atencao, Observacao, Recomendacao }

    public static void Aviso(ColumnDescriptor coluna, TipoAviso tipo, string texto)
    {
        var (rotulo, borda, fundo) = tipo switch
        {
            TipoAviso.Importante => ("Importante:", Marsala, "#F6E6E6"),
            TipoAviso.Atencao => ("Atenção:", "#C47F00", "#FFF3D6"),
            TipoAviso.Observacao => ("Observação:", AzulInstitucional, "#E6EEF6"),
            _ => ("Recomendação:", "#7A7A3A", Champagne),
        };
        coluna.Item().BorderLeft(3).BorderColor(borda).Background(fundo).PaddingVertical(4).PaddingHorizontal(8).Text(t =>
        {
            t.Span(rotulo + " ").Bold();
            t.Span(texto);
        });
    }
}
