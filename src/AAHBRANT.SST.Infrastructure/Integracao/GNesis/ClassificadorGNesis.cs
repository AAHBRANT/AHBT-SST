using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace AAHBRANT.SST.Infrastructure.Integracao.GNesis;

// Funções puras para descobrir, pela descrição do item, o que parece EPI, EPC ou uniforme.
// A descoberta só decide se o item aparece para vínculo: nada entra no estoque sem vínculo de produto feito pela administração.
public static class ClassificadorGNesis
{
    // Minúsculas, sem acento e com espaços colapsados. "Calça  Jeans" e "calca jeans" ficam iguais.
    public static string Normalizar(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto)) return "";
        var sb = new StringBuilder();
        var ultimoEspaco = false;
        foreach (var c in texto.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            var minuscula = char.ToLowerInvariant(c);
            if (char.IsWhiteSpace(minuscula)) { if (!ultimoEspaco && sb.Length > 0) sb.Append(' '); ultimoEspaco = true; continue; }
            sb.Append(minuscula); ultimoEspaco = false;
        }
        return sb.ToString().TrimEnd();
    }

    // Palavra inteira, aceitando plural simples ("luva" casa "luvas", mas "calca" não casa "calcada",
    // e "bota" não casa "robota"). Isso evita trazer material de obra que só se parece com EPI.
    public static bool ContemPalavra(string texto, string palavra)
    {
        if (palavra.Length == 0) return false;
        for (var i = texto.IndexOf(palavra, StringComparison.Ordinal); i >= 0; i = texto.IndexOf(palavra, i + 1, StringComparison.Ordinal))
        {
            if (i > 0 && char.IsLetterOrDigit(texto[i - 1])) continue;
            var fim = i + palavra.Length;
            var resto = texto.AsSpan(fim);
            var apos = resto.StartsWith("es", StringComparison.Ordinal) ? 2 : resto.StartsWith("s", StringComparison.Ordinal) ? 1 : 0;
            if (fim + apos >= texto.Length || !char.IsLetterOrDigit(texto[fim + apos])) return true;
        }
        return false;
    }

    // Exclusões (peças de obra com nome parecido, como "luva de PVC" e "bota-fora") têm prioridade.
    public static bool Relevante(string? descricao, IEnumerable<string> palavras, IEnumerable<string>? excluidas = null)
    {
        var texto = Normalizar(descricao);
        if (texto.Length == 0) return false;
        if (excluidas != null && excluidas.Select(Normalizar).Any(e => e.Length > 0 && texto.Contains(e, StringComparison.Ordinal))) return false;
        return palavras.Select(Normalizar).Any(p => ContemPalavra(texto, p));
    }

    // Item sem insumo_id no G-NESIS: a mesma descrição gera sempre o mesmo código, para que o vínculo feito uma vez valha para as próximas compras.
    public static string CodigoSemInsumo(string descricao)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(Normalizar(descricao)));
        return "SEMCOD:" + Convert.ToHexString(hash, 0, 6);
    }

    private static readonly (string Categoria, string[] Palavras)[] PalavrasPorCategoria =
    [
        // A ordem importa: uniforme e EPC vêm antes porque "camisa de segurança" e "cone" são mais específicos.
        ("UNIFORME", ["uniforme", "camisa", "camiseta", "calca", "jaleco", "bermuda"]),
        ("EPC", ["extintor", "cone", "fita zebrada", "guarda-corpo", "guarda corpo", "linha de vida", "placa de sinalizacao", "rede de protecao"]),
        ("EPI", ["capacete", "luva", "botina", "bota", "oculos", "protetor", "colete", "cinto de seguranca", "mascara", "respirador",
            "avental", "perneira", "mangote", "abafador", "talabarte", "trava-quedas", "trava quedas"]),
    ];

    // Sugestão de destino pela descrição. É só ajuda de preenchimento: quem confirma é o técnico.
    public static (string Categoria, string Palavra)? SugerirCategoria(string? descricao)
    {
        var texto = Normalizar(descricao);
        if (texto.Length == 0) return null;
        foreach (var (categoria, palavras) in PalavrasPorCategoria)
            foreach (var palavra in palavras)
                if (ContemPalavra(texto, palavra)) return (categoria, palavra);
        return null;
    }
}
