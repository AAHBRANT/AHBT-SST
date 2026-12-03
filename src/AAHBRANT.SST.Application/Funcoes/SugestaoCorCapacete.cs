using System.Globalization;
using System.Text;
using AAHBRANT.SST.Domain.Enums;

namespace AAHBRANT.SST.Application.Funcoes;

// Sugestão da cor do capacete pelo NOME da função, no padrão AAHBRANT (tabela de 8 cores definida pelo usuário em 03/12/2026).
// Só sugere: quem decide é o usuário, na conferência da tela de Funções. Nome que não se encaixa devolve SemPadrao.
// A comparação ignora acento, maiúsculas e pontuação, e vale pelo INÍCIO de cada palavra ("engenheir" pega
// engenheiro/engenheira). Vale a primeira regra que casar, nesta ordem (a ordem resolve os empates):
//   1. Vermelho forte (brigadista, bombeiro civil, enfermeiro, médico...) antes de tudo.
//   2. Cinza (visitante).
//   3. Laranja (sinaleiro e sinalização operacional).
//   4. Branco (gestão e liderança) antes do verde: "Engenheiro de Segurança do Trabalho" é branco.
//   5. Verde (SST, qualidade, meio ambiente e social) antes do vermelho fraco: "Técnico em Segurança e Saúde" é verde.
//   6. Vermelho fraco (saúde).
//   7. Amarelo de ajudante/servente antes de marrom/azul: "Ajudante de Eletricista" é execução, não eletricista.
//   8. Marrom (motoristas, operadores e manutenção) e Azul (instalações técnicas, eletricistas).
//   9. Amarelo (produção e execução: pedreiro, carpinteiro, armador, pintor e demais ofícios).
public static class SugestaoCorCapacete
{
    private static readonly (CorCapacete Cor, string[] Palavras)[] Regras =
    {
        (CorCapacete.Vermelho, new[] { "brigad", "bombeiro civil", "emergencia", "enfermeir", "enfermag", "medico", "socorrist" }),
        (CorCapacete.Cinza, new[] { "visitante" }),
        (CorCapacete.Laranja, new[] { "sinaleiro", "sinalizad", "sinalizac", "bandeirinha" }),
        (CorCapacete.Branco, new[] { "engenheir", "arquitet", "mestre", "encarregad", "gestor", "gerente", "coordenador", "supervisor" }),
        (CorCapacete.Verde, new[]
        {
            "tecnico de seguranca", "tecnico em seguranca", "tecnico seguranca", "tec de seguranca", "tec seguranca", "tst",
            "seguranca do trabalho", "meio ambiente", "ambiental", "qualidade", "social",
        }),
        (CorCapacete.Vermelho, new[] { "saude" }),
        (CorCapacete.Amarelo, new[] { "ajudante", "servente" }),
        (CorCapacete.Marrom, new[]
        {
            "motorista", "operador", "mecanic", "manutenc", "encanador", "bombeiro hidraulico", "lubrificad",
        }),
        (CorCapacete.Azul, new[] { "eletric" }),
        (CorCapacete.Amarelo, new[]
        {
            "operario", "pedreiro", "carpinteiro", "armador", "pintor", "gesseiro", "azulejista", "ladrilhista",
            "soldador", "serralheiro", "marceneiro", "montador", "impermeabilizador", "vidraceiro",
        }),
    };

    // Texto curto do grupo do padrão AAHBRANT de cada cor, para a conferência na tela.
    public static string? Grupo(CorCapacete cor) => cor switch
    {
        CorCapacete.Branco => "Gestão e liderança",
        CorCapacete.Amarelo => "Produção e execução",
        CorCapacete.Azul => "Instalações técnicas – eletricistas",
        CorCapacete.Marrom => "Motoristas, operadores e manutenção",
        CorCapacete.Verde => "SST, Qualidade, Meio Ambiente e Social",
        CorCapacete.Vermelho => "Saúde e emergência",
        CorCapacete.Laranja => "Sinaleiros e sinalização operacional",
        CorCapacete.Cinza => "Visitantes",
        _ => null,
    };

    public static CorCapacete Sugerir(string? nomeDaFuncao)
    {
        var nome = Normalizar(nomeDaFuncao);
        if (nome.Length == 0) return CorCapacete.SemPadrao;

        foreach (var (cor, palavras) in Regras)
            foreach (var palavra in palavras)
                if (nome.Contains(" " + palavra, StringComparison.Ordinal)) return cor;
        return CorCapacete.SemPadrao;
    }

    // Minúsculas, sem acento, só letras e dígitos separados por um espaço, com espaço antes e depois.
    private static string Normalizar(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto)) return string.Empty;
        var sb = new StringBuilder(" ");
        foreach (var c in texto.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            if (char.IsLetterOrDigit(c)) sb.Append(char.ToLowerInvariant(c));
            else if (sb[^1] != ' ') sb.Append(' ');
        }
        if (sb[^1] != ' ') sb.Append(' ');
        return sb.ToString();
    }
}
