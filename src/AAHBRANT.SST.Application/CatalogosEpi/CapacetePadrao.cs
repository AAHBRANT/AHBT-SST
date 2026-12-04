using System.Globalization;
using System.Text;
using AAHBRANT.SST.Domain.Enums;

namespace AAHBRANT.SST.Application.CatalogosEpi;

// Foto padrão dos capacetes do catálogo de EPI (pedido do usuário, 03/12/2026): todo item cujo nome diz
// "capacete" + uma das 8 cores do padrão AAHBRANT recebe a foto oficial daquela cor (modelo com a logo), em
// todas as obras. A cor vem do NOME do item (por obra, por isso a regra olha o texto e não um campo novo).
public static class CapacetePadrao
{
    public const string ContentType = "image/png";

    private static readonly (string Palavra, CorCapacete Cor)[] Cores =
    {
        ("branco", CorCapacete.Branco), ("branca", CorCapacete.Branco),
        ("amarelo", CorCapacete.Amarelo), ("amarela", CorCapacete.Amarelo),
        ("azul", CorCapacete.Azul),
        ("marrom", CorCapacete.Marrom),
        ("verde", CorCapacete.Verde),
        ("vermelho", CorCapacete.Vermelho), ("vermelha", CorCapacete.Vermelho),
        ("laranja", CorCapacete.Laranja),
        ("cinza", CorCapacete.Cinza),
    };

    private static readonly Dictionary<CorCapacete, byte[]> Cache = new();

    // "Capacete Branco com jugular" → Branco. Sem a palavra "capacete" ou sem cor conhecida → null.
    public static CorCapacete? CorDoNome(string? nome)
    {
        var palavras = Normalizar(nome);
        if (!palavras.Contains("capacete")) return null;
        foreach (var (palavra, cor) in Cores)
            if (palavras.Contains(palavra)) return cor;
        return null;
    }

    public static string NomeDaCor(CorCapacete cor) => cor switch
    {
        CorCapacete.Branco => "branco",
        CorCapacete.Amarelo => "amarelo",
        CorCapacete.Azul => "azul",
        CorCapacete.Marrom => "marrom",
        CorCapacete.Verde => "verde",
        CorCapacete.Vermelho => "vermelho",
        CorCapacete.Laranja => "laranja",
        CorCapacete.Cinza => "cinza",
        _ => string.Empty,
    };

    public static byte[]? Imagem(CorCapacete cor)
    {
        var nome = NomeDaCor(cor);
        if (nome.Length == 0) return null;
        lock (Cache)
        {
            if (Cache.TryGetValue(cor, out var pronta)) return pronta;
            using var stream = typeof(CapacetePadrao).Assembly.GetManifestResourceStream($"capacete-{nome}.png");
            if (stream is null) return null;
            using var saida = new MemoryStream();
            stream.CopyTo(saida);
            return Cache[cor] = saida.ToArray();
        }
    }

    // Aplica a foto padrão no item quando o nome é de capacete com cor. Devolve true se algo mudou.
    public static bool AplicarFoto(Domain.Entidades.CatalogoEpi epi)
    {
        if (CorDoNome(epi.Nome) is not { } cor || Imagem(cor) is not { } foto) return false;
        if (epi.FotoContentType == ContentType && epi.FotoConteudo is { } atual && atual.AsSpan().SequenceEqual(foto)) return false;
        epi.FotoConteudo = foto;
        epi.FotoContentType = ContentType;
        return true;
    }

    private static HashSet<string> Normalizar(string? texto)
    {
        var sb = new StringBuilder();
        foreach (var c in (texto ?? string.Empty).Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            sb.Append(char.IsLetterOrDigit(c) ? char.ToLowerInvariant(c) : ' ');
        }
        return sb.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries).ToHashSet();
    }
}
