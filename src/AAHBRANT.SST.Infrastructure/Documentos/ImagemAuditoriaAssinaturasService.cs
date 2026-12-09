using System.Globalization;
using AAHBRANT.SST.Application.Relatorios.Auditoria;
using QuestPDF.Fluent;
using QuestPDF.Infrastructure;
using static AAHBRANT.SST.Infrastructure.Documentos.RelatorioImagemEstilo;

namespace AAHBRANT.SST.Infrastructure.Documentos;

// Imagem do Relatório de Auditoria: mesmo cabeçalho, cards, tabelas e rodapé da imagem do DDS.
// Cards (pendentes, obras, responsáveis, mais antiga) -> quem deve assinar -> resumo por obra -> por documento.
public class ImagemAuditoriaAssinaturasService : IImagemAuditoriaAssinaturasService
{
    private static readonly string[] Dias = { "domingo", "segunda", "terça", "quarta", "quinta", "sexta", "sábado" };
    private const string Zebra = "#faf8f5";

    public byte[] Gerar(AuditoriaAssinaturasDados d) => RenderizarPng(pagina =>
    {
        var contexto = string.Create(CultureInfo.InvariantCulture,
            $"Assinaturas pendentes  ·  {Dias[(int)d.DataReferencia.DayOfWeek]}, {d.DataReferencia:dd/MM/yyyy}");
        pagina.Header().Element(c => Cabecalho(c, "SST  ·  AUDITORIA", "Relatório de Auditoria", contexto));
        pagina.Content().Padding(24).Column(col =>
        {
            col.Spacing(16);
            col.Item().Element(c => Cards(c, d));
            col.Item().Element(c => Titulo(c, "QUEM PRECISA ASSINAR"));
            col.Item().Element(c => PorResponsavel(c, d));
            col.Item().Element(c => Titulo(c, "POR OBRA"));
            col.Item().Element(c => PorObra(c, d));
            col.Item().Element(c => Titulo(c, "POR DOCUMENTO"));
            col.Item().Element(c => PorDocumento(c, d));
            col.Item().Text("Desde = data do documento mais antigo ainda sem a assinatura. \"Não identificado\": o sistema não registrou quem deve assinar; a pendência fica com o técnico da obra.")
                .FontSize(9).FontColor(Cinza).LineHeight(1.3f);
        });
        pagina.Footer().Element(c => Rodape(c, d.GeradoEm));
    });

    private static void Titulo(IContainer c, string t) => c.PaddingBottom(-8).Text(t).FontSize(10).Bold().FontColor(Vinho).LetterSpacing(0.08f);

    private static void Cards(IContainer container, AuditoriaAssinaturasDados d)
    {
        var dias = d.MaisAntiga is { } m ? (int)(d.DataReferencia.Date - m.Date).TotalDays : 0;
        container.Row(l =>
        {
            l.Spacing(10);
            l.RelativeItem(1.3f).Background(Vinho).CornerRadius(8).Padding(14).Column(c =>
            {
                c.Item().Text($"{d.Total}").FontSize(34).Bold().FontColor("#ffffff");
                c.Item().Text("Assinaturas pendentes").FontSize(11).FontColor("#f1e4e4");
            });
            Card(l.RelativeItem(), $"{d.Obras}", "Obras");
            Card(l.RelativeItem(), $"{d.Responsaveis}", "Responsáveis");
            Card(l.RelativeItem(), $"{dias}", "Dias da mais antiga", dias > 15);
        });
    }

    private static void Card(IContainer c, string valor, string rotulo, bool alerta = false) =>
        c.Border(1).BorderColor(alerta ? AlertaBorda : Linha).Background(alerta ? AlertaFundo : "#ffffff").CornerRadius(8).Padding(14).Column(x =>
        {
            x.Item().Text(valor).FontSize(34).Bold().FontColor(alerta ? Vinho : Tinta);
            x.Item().Text(rotulo).FontSize(11).FontColor(Cinza);
        });

    private static void PorResponsavel(IContainer c, AuditoriaAssinaturasDados d)
    {
        var linhas = d.Pendencias
            .OrderBy(p => p.Responsavel is null).ThenByDescending(p => p.Quantidade).ThenBy(p => p.MaisAntiga)
            .Select(p => new[] { p.Responsavel ?? "Não identificado", p.Obra, p.Documento, p.FaltaDe, $"{p.Quantidade}", $"{p.MaisAntiga:dd/MM}" })
            .ToList();
        Tabela(c, new[] { ("RESPONSÁVEL", 0f), ("OBRA", 84f), ("DOCUMENTO", 104f), ("FALTA", 80f), ("QTD", 40f), ("DESDE", 50f) }, linhas, 4);
    }

    private static void PorObra(IContainer c, AuditoriaAssinaturasDados d)
    {
        string[] faltas = { "Técnico", "Instrutor", "Responsável", "Trabalhador" };
        var linhas = d.Pendencias.GroupBy(p => p.Obra).OrderByDescending(g => g.Sum(p => p.Quantidade))
            .Select(g => new[] { g.Key }.Concat(faltas.Select(f => { var n = g.Where(p => p.FaltaDe == f).Sum(p => p.Quantidade); return n == 0 ? "—" : $"{n}"; }))
                .Append($"{g.Sum(p => p.Quantidade)}").ToArray()).ToList();
        Tabela(c, new[] { ("OBRA", 0f), ("TÉCNICO", 62f), ("INSTRUTOR", 72f), ("RESPONS.", 66f), ("TRABALH.", 66f), ("TOTAL", 50f) }, linhas, 5);
    }

    private static void PorDocumento(IContainer c, AuditoriaAssinaturasDados d)
    {
        var linhas = d.Pendencias.GroupBy(p => (p.Documento, p.FaltaDe)).OrderByDescending(g => g.Sum(p => p.Quantidade))
            .Select(g => new[] { g.Key.Documento, $"falta {g.Key.FaltaDe.ToLowerInvariant()}", $"{g.Sum(p => p.Quantidade)}", $"{g.Min(p => p.MaisAntiga):dd/MM}" }).ToList();
        Tabela(c, new[] { ("DOCUMENTO", 0f), ("ASSINATURA", 110f), ("QTD", 40f), ("DESDE", 46f) }, linhas, 2);
    }

    // Tabela no estilo planilha do relatório do DDS: cabeçalho vinho, zebra, grade fina. Largura 0 = relativa.
    private static void Tabela(IContainer container, (string Titulo, float Largura)[] colunas, List<string[]> linhas, int colunaDestaque)
    {
        container.Border(1).BorderColor(Linha).Background("#ffffff").CornerRadius(6).Table(t =>
        {
            t.ColumnsDefinition(def => { foreach (var (_, w) in colunas) if (w > 0) def.ConstantColumn(w); else def.RelativeColumn(); });
            t.Header(h =>
            {
                for (var i = 0; i < colunas.Length; i++)
                    h.Cell().Background(Vinho).PaddingVertical(7).PaddingHorizontal(6)
                        .Element(x => i == 0 ? x : x.AlignCenter()).Text(colunas[i].Titulo).FontSize(9).Bold().FontColor("#ffffff");
            });
            for (var l = 0; l < linhas.Count; l++)
            {
                var fundo = l % 2 == 0 ? "#ffffff" : Zebra;
                for (var i = 0; i < colunas.Length; i++)
                {
                    var texto = linhas[l][i];
                    var cel = t.Cell().Background(fundo).BorderBottom(1).BorderColor(Linha).PaddingVertical(6).PaddingHorizontal(6);
                    if (i > 0) cel = cel.AlignCenter();
                    var span = cel.Text(texto).FontSize(10);
                    if (i == colunaDestaque) span.Bold().FontColor(Vinho);
                    if (texto == "Não identificado") span.Italic().FontColor(Cinza);
                }
            }
        });
    }
}
