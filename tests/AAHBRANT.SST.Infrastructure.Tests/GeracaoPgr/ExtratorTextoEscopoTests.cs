using AAHBRANT.SST.Application.LeituraIa;
using AAHBRANT.SST.Infrastructure.GeracaoPgr;
using ClosedXML.Excel;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;

namespace AAHBRANT.SST.Infrastructure.Tests.GeracaoPgr;

public class ExtratorTextoEscopoTests
{
    private sealed class Pdf : IExtratorTextoPdf { public IReadOnlyList<string> ExtrairPaginas(byte[] pdf) => new[] { "Cabeçalho\nTalude", "Cabeçalho\nAcesso" }; }
    private readonly ExtratorTextoEscopo _extrator = new(new Pdf());

    [Fact]
    public void Excel_TiraPrecoAbaOcultaERepeticao()
    {
        using var livro = new XLWorkbook();
        var a = livro.AddWorksheet("QQP");
        for (var i = 1; i <= 3; i++) { a.Cell(i, 1).Value = "Talude Platô 18"; a.Cell(i, 2).Value = "m³"; a.Cell(i, 3).Value = 1234.5 * i; a.Cell(i, 4).Value = "A8-PCT02.xlsx"; }
        a.Cell(4, 1).Value = "Rolo compactador";
        var o = livro.AddWorksheet("Margem");
        o.Cell(1, 1).Value = "Lucro previsto";
        o.Hide();
        using var ms = new MemoryStream();
        livro.SaveAs(ms);

        Assert.Equal("# Aba: QQP\nTalude Platô 18\nRolo compactador\n", _extrator.Extrair(ms.ToArray(), "p.XLSX"));
    }

    [Fact]
    public void Pdf_E_Word()
    {
        Assert.Equal("Cabeçalho\nTalude\nAcesso\n", _extrator.Extrair(new byte[] { 1 }, "p.pdf"));
        using var ms = new MemoryStream();
        using (var d = WordprocessingDocument.Create(ms, WordprocessingDocumentType.Document))
            d.AddMainDocumentPart().Document = new Document(new Body(new Paragraph(new Run(new Text("Memorial da obra")))));
        Assert.Equal("Memorial da obra\n", _extrator.Extrair(ms.ToArray(), "m.docx"));
    }

    [Theory]
    [InlineData("x.xlsx")]
    [InlineData("x.docx")]
    [InlineData("x.doc")]
    [InlineData("x.exe")]
    public void ArquivoRuimOuNaoSuportado_MensagemClara(string nome) =>
        Assert.Throws<InvalidOperationException>(() => _extrator.Extrair(new byte[] { 1, 2, 3 }, nome));

    [Fact]
    public void GrandeDemais_Recusa() => Assert.Contains("grande demais", Assert.Throws<InvalidOperationException>(() =>
        _extrator.Extrair(System.Text.Encoding.UTF8.GetBytes(string.Join("\n", Enumerable.Range(0, 20_000).Select(i => $"linha de escopo {i}"))), "a.txt")).Message);

    // Só roda quando ESCOPO_ARQUIVO aponta para um documento real; grava o texto ao lado para conferência.
    [Fact]
    public void DocumentoReal()
    {
        if (Environment.GetEnvironmentVariable("ESCOPO_ARQUIVO") is not { Length: > 0 } caminho) return;
        File.WriteAllText(Environment.GetEnvironmentVariable("ESCOPO_SAIDA")!, _extrator.Extrair(File.ReadAllBytes(caminho), caminho));
    }
}
