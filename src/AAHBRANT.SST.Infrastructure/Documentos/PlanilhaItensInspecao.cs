using System.Globalization;
using AAHBRANT.SST.Application.Common;
using AAHBRANT.SST.Application.Inspecoes.Temas;
using ClosedXML.Excel;

namespace AAHBRANT.SST.Infrastructure.Documentos;

// Planilha de cadastro em lote dos itens de um tema. As colunas são achadas pelo título, em qualquer ordem.
public class PlanilhaItensInspecao : IPlanilhaItensInspecao
{
    private static readonly string[] Comuns = { "Identificação", "Setor", "Sala ou local", "Descrição" };
    private static readonly string[] DoExtintor = { "Número do cilindro", "Tipo", "Capacidade", "Validade da carga", "Validade do teste hidrostático" };
    private static readonly string[] FormatosData = { "d/M/yyyy", "d/M/yy", "yyyy-MM-dd" };

    public byte[] Modelo(string tema, bool extintor)
    {
        using var livro = new XLWorkbook();
        var aba = livro.AddWorksheet("Itens");
        var colunas = extintor ? Comuns.Concat(DoExtintor).ToArray() : Comuns;
        for (var c = 0; c < colunas.Length; c++)
        {
            var celula = aba.Cell(1, c + 1);
            celula.Value = colunas[c];
            celula.Style.Font.Bold = true;
            celula.Style.Font.FontColor = XLColor.White;
            celula.Style.Fill.BackgroundColor = XLColor.FromHtml("#670000");
            aba.Column(c + 1).Width = Math.Max(20, colunas[c].Length + 3);
            if (colunas[c].StartsWith("Validade", StringComparison.Ordinal)) aba.Column(c + 1).Style.DateFormat.Format = "dd/mm/yyyy";
            else aba.Column(c + 1).Style.NumberFormat.Format = "@";
        }
        aba.SheetView.FreezeRows(1);

        // O exemplo fica em outra aba: na primeira, viraria um item de verdade se alguém esquecesse de apagar.
        var ajuda = livro.AddWorksheet("Como preencher");
        var linhas = new List<string>
        {
            $"Cadastro em lote: {tema}", "Preencha a aba Itens, uma linha por item. Só a Identificação é obrigatória.",
            extintor ? "Identificação: o TAG ou número do extintor. Exemplo: EXT-014" : "Identificação: como o item é reconhecido em campo. Exemplo: A-03",
            "Setor: área da obra. Exemplo: Almoxarifado", "Sala ou local: ponto exato. Exemplo: Sala 2, ao lado da porta",
            "Item já cadastrado na obra é pulado, não é alterado.",
        };
        if (extintor) linhas.AddRange(new[] { "Tipo: Água, Espuma, Pó químico ABC, Pó químico BC ou CO₂", "Capacidade: exemplo 6 kg ou 10 L", "Validades: data completa, no formato dia/mês/ano" });
        for (var l = 0; l < linhas.Count; l++) ajuda.Cell(l + 1, 1).Value = linhas[l];
        ajuda.Cell(1, 1).Style.Font.Bold = true;
        ajuda.Column(1).Width = 90;

        using var ms = new MemoryStream();
        livro.SaveAs(ms);
        return ms.ToArray();
    }

    public List<LinhaItemPlanilha> Ler(byte[] conteudo)
    {
        XLWorkbook livro;
        try { livro = new XLWorkbook(new MemoryStream(conteudo)); }
        catch (Exception) { throw new InvalidOperationException("Não foi possível abrir o arquivo. Envie a planilha em Excel (.xlsx)."); }
        using (livro)
        {
            var aba = livro.Worksheets.FirstOrDefault(w => w.Name == "Itens") ?? livro.Worksheets.First();
            var ultimaLinha = aba.LastRowUsed()?.RowNumber() ?? 0;
            var colunas = new Dictionary<string, int>();
            foreach (var c in aba.Row(1).CellsUsed()) colunas.TryAdd(Chave(c.GetString()), c.Address.ColumnNumber);
            if (!colunas.ContainsKey(Chave("Identificação")))
                throw new InvalidOperationException("Não achei a coluna \"Identificação\" na primeira linha. Baixe o modelo da planilha e preencha nele.");

            var resultado = new List<LinhaItemPlanilha>();
            for (var n = 2; n <= ultimaLinha; n++)
            {
                var erros = new List<string>();
                string? Texto(string coluna) => colunas.TryGetValue(Chave(coluna), out var c) && aba.Cell(n, c).GetFormattedString().Trim() is { Length: > 0 } t ? t : null;
                DateTime? Data(string coluna)
                {
                    if (!colunas.TryGetValue(Chave(coluna), out var c)) return null;
                    var celula = aba.Cell(n, c);
                    if (celula.DataType == XLDataType.DateTime) return celula.GetDateTime().Date;
                    if (Texto(coluna) is not { } t) return null;
                    if (DateTime.TryParseExact(t, FormatosData, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)) return d;
                    erros.Add($"\"{t}\" não é uma data em {coluna}");
                    return null;
                }

                var identificacao = Texto("Identificação") ?? string.Empty;
                var descricao = Texto("Descrição");
                var dados = new DadosItemInspecionavel(Texto("Setor"), Texto("Sala ou local"), Texto("Número do cilindro"), Texto("Tipo"),
                    Texto("Capacidade"), Data("Validade da carga"), Data("Validade do teste hidrostático"));
                if (identificacao.Length == 0 && descricao is null && erros.Count == 0 && dados == new DadosItemInspecionavel()) continue;
                resultado.Add(new LinhaItemPlanilha(n, identificacao, descricao, dados, erros));
            }
            return resultado;
        }
    }

    private static string Chave(string titulo) => FuncaoSstClassifier.Normalizar(titulo).Trim().TrimEnd('*').Trim();
}
