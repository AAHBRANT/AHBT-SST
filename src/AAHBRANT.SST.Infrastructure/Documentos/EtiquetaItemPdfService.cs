using AAHBRANT.SST.Application.Inspecoes.Temas;
using AAHBRANT.SST.Infrastructure.Assinatura;
using Microsoft.Extensions.Options;
using QRCoder;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace AAHBRANT.SST.Infrastructure.Documentos;

// Etiquetas dos itens de inspeção: 2 por linha, 6 linhas por folha A4, com borda para recorte. O QR leva a /#/item/{id},
// que exige login; a etiqueta não mostra nada que não esteja à vista no local.
public class EtiquetaItemPdfService : IEtiquetaItemPdfService
{
    private const string Marsala = "#670000";
    private readonly AssinaturaOptions _options;

    public EtiquetaItemPdfService(IOptions<AssinaturaOptions> options) => _options = options.Value;

    public string MontarUrl(Guid itemId) => $"{_options.UrlBaseValidacaoPublica.TrimEnd('/')}/#/item/{itemId}";

    public byte[] Gerar(IReadOnlyList<EtiquetaItem> etiquetas) => Document.Create(doc => doc.Page(page =>
    {
        page.Size(PageSizes.A4);
        page.Margin(10, Unit.Millimetre);
        page.DefaultTextStyle(t => t.FontSize(9));
        page.Content().Table(tabela =>
        {
            tabela.ColumnsDefinition(c => { c.RelativeColumn(); c.RelativeColumn(); });
            foreach (var e in etiquetas)
                tabela.Cell().ShowEntire().Padding(2, Unit.Millimetre).Height(41, Unit.Millimetre).Border(0.75f).BorderColor(Marsala)
                    .Padding(2.5f, Unit.Millimetre).Row(linha =>
                    {
                        linha.ConstantItem(34, Unit.Millimetre).AlignMiddle().Image(Qr(MontarUrl(e.ItemId))).FitArea();
                        linha.RelativeItem().PaddingLeft(3, Unit.Millimetre).AlignMiddle().Column(col =>
                        {
                            col.Item().Text(e.Tema.ToUpperInvariant()).FontSize(7).Bold().FontColor(Marsala).ClampLines(1);
                            col.Item().Text(e.Identificacao).FontSize(13).Bold().ClampLines(2);
                            if (!string.IsNullOrWhiteSpace(e.Setor)) col.Item().PaddingTop(2).Text(e.Setor).SemiBold().ClampLines(1);
                            if (!string.IsNullOrWhiteSpace(e.Local)) col.Item().Text(e.Local).ClampLines(1);
                            if (!string.IsNullOrWhiteSpace(e.Complemento)) col.Item().Text(e.Complemento).FontSize(8).ClampLines(1);
                            col.Item().PaddingTop(2).Text(e.Obra).FontSize(7).FontColor(Colors.Grey.Darken1).ClampLines(1);
                        });
                    });
        });
    })).GeneratePdf();

    private static byte[] Qr(string url)
    {
        using var gerador = new QRCodeGenerator();
        using var dados = gerador.CreateQrCode(url, QRCodeGenerator.ECCLevel.M);
        using var png = new PngByteQRCode(dados);
        return png.GetGraphic(10);
    }
}
