using System.Text;
using System.Text.RegularExpressions;
using AAHBRANT.SST.Application.GeracaoPgr;
using AAHBRANT.SST.Application.LeituraIa;
using ClosedXML.Excel;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;

namespace AAHBRANT.SST.Infrastructure.GeracaoPgr;

// Texto da proposta, contrato ou memorial para a conferência de escopo (22/12/2026). Uma planilha de cotação passa fácil
// de 400 mil caracteres, quase tudo preço e quantidade: só as células com palavras interessam, sem linha repetida e sem
// aba oculta (preço e margem também não precisam sair do sistema).
public partial class ExtratorTextoEscopo : IExtratorTextoEscopo
{
    public const int MaxCaracteres = 240_000;
    private const int MaxCelula = 700;

    private readonly IExtratorTextoPdf _pdf;

    public ExtratorTextoEscopo(IExtratorTextoPdf pdf) => _pdf = pdf;

    public string Extrair(byte[] conteudo, string nomeArquivo)
    {
        string texto;
        try
        {
            texto = Path.GetExtension(nomeArquivo).ToLowerInvariant() switch
            {
                ".xlsx" or ".xlsm" => LerExcel(conteudo),
                ".docx" => LerWord(conteudo),
                ".pdf" => SemLinhasRepetidas(string.Join("\n", _pdf.ExtrairPaginas(conteudo)).Split('\n')),
                ".csv" or ".txt" => SemLinhasRepetidas(Encoding.UTF8.GetString(conteudo).Split('\n')),
                ".doc" or ".xls" => throw new InvalidOperationException("Formato antigo do Office. Salve como .docx ou .xlsx e envie de novo."),
                _ => throw new InvalidOperationException("Formato não suportado. Envie Excel (.xlsx), Word (.docx) ou PDF."),
            };
        }
        catch (Exception ex) when (ex is FileFormatException or InvalidDataException or OpenXmlPackageException)
        {
            throw new InvalidOperationException("O arquivo não pôde ser lido. Confira se ele abre normalmente e não tem senha.");
        }
        if (texto.Length > MaxCaracteres)
            throw new InvalidOperationException(
                $"O documento é grande demais para conferir inteiro ({texto.Length:N0} caracteres; o limite é {MaxCaracteres:N0}). " +
                "Divida o arquivo e envie uma parte por vez: as perguntas se somam.");
        return texto;
    }

    private static string LerExcel(byte[] conteudo)
    {
        using var stream = new MemoryStream(conteudo);
        using var livro = new XLWorkbook(stream);
        var linhas = new List<string>();
        foreach (var aba in livro.Worksheets.Where(a => a.Visibility == XLWorksheetVisibility.Visible))
        {
            linhas.Add($"# Aba: {aba.Name}");
            foreach (var linha in aba.RowsUsed())
            {
                // Valor já calculado pelo Excel: recalcular fórmula de planilha de preço é lento e pode falhar.
                var celulas = linha.CellsUsed()
                    .Select(c => c.CachedValue)
                    .Where(v => v.IsText)
                    .Select(v => Espacos().Replace(v.GetText(), " ").Trim())
                    .Where(Interessa)
                    .Select(v => v.Length > MaxCelula ? v[..MaxCelula] : v)
                    .Distinct()
                    .ToList();
                if (celulas.Count > 0) linhas.Add(string.Join(" | ", celulas));
            }
        }
        return SemLinhasRepetidas(linhas);
    }

    // Fora: unidade ("m³", "kg"), código sem palavra e nome de planilha ou desenho.
    private static bool Interessa(string v) =>
        v.Count(char.IsLetter) >= 4 && !NomeDeArquivo().IsMatch(v);

    private static string LerWord(byte[] conteudo)
    {
        using var stream = new MemoryStream(conteudo);
        using var doc = WordprocessingDocument.Open(stream, false);
        var paragrafos = doc.MainDocumentPart?.Document?.Body?.Descendants<Paragraph>().Select(p => p.InnerText) ?? Enumerable.Empty<string>();
        return SemLinhasRepetidas(paragrafos);
    }

    private static string SemLinhasRepetidas(IEnumerable<string> linhas)
    {
        var vistas = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var sb = new StringBuilder();
        foreach (var bruta in linhas)
        {
            var linha = bruta.Trim();
            if (linha.Length > 0 && vistas.Add(linha)) sb.Append(linha).Append('\n');
        }
        return sb.ToString();
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Espacos();

    [GeneratedRegex(@"^\S*\.(xlsx|xlsm|xls|dwg)(\s.*)?$", RegexOptions.IgnoreCase)]
    private static partial Regex NomeDeArquivo();
}
