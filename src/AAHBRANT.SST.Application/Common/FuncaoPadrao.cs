namespace AAHBRANT.SST.Application.Common;

// Nomes padrão de função em todas as obras (decisão do usuário, 08/12/2026). Variações que aparecem nos PGRs
// viram a função padrão; o tipo real fica na descrição do GHE e o CBO de cada pessoa vem do G-RH.
public static class FuncaoPadrao
{
    private static readonly Dictionary<string, string> Variacoes = new()
    {
        ["greidista / nivelador"] = "Greidista",
        ["greidista/nivelador"] = "Greidista",
        ["auxiliar administrativo"] = "Auxiliar Administrativo de Obras",
        ["montador e desmontador de andaimes"] = "Montador De Andaimes",
    };

    // Devolve o nome padrão, ou o próprio nome quando não é uma variação conhecida.
    public static string Nome(string nome)
    {
        var chave = FuncaoSstClassifier.Normalizar(nome);
        if (chave == "motorista" || chave.StartsWith("motorista ")) return "Motorista";
        // "Op. De Maquina Nivel 3" → "Operador De Maquina Nivel 3" (CBO 7151-25, decidido em 08/12/2026).
        foreach (var abrev in new[] { "op. de maquina ", "op de maquina " })
            if (chave.StartsWith(abrev)) return "Operador De Maquina " + System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(chave[abrev.Length..]);
        return Variacoes.TryGetValue(chave, out var padrao) ? padrao : nome.Trim();
    }

    public static bool EhVariacao(string nome) => !string.Equals(Nome(nome), nome.Trim(), StringComparison.Ordinal);
}
