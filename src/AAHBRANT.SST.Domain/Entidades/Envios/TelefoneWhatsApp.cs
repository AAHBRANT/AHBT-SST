namespace AAHBRANT.SST.Domain.Entidades;

// Validação/normalização de WhatsApp brasileiro em E.164 (+55 + DDD + número). Aceita o que o
// usuário digita com ou sem máscara/+55; devolve null quando o número não é válido.
public static class TelefoneWhatsApp
{
    private static readonly HashSet<int> DddsValidos = new()
    {
        11, 12, 13, 14, 15, 16, 17, 18, 19, 21, 22, 24, 27, 28, 31, 32, 33, 34, 35, 37, 38,
        41, 42, 43, 44, 45, 46, 47, 48, 49, 51, 53, 54, 55, 61, 62, 63, 64, 65, 66, 67, 68, 69,
        71, 73, 74, 75, 77, 79, 81, 82, 83, 84, 85, 86, 87, 88, 89,
        91, 92, 93, 94, 95, 96, 97, 98, 99
    };

    public static string? Normalizar(string? entrada)
    {
        if (string.IsNullOrWhiteSpace(entrada)) return null;
        var texto = entrada.Trim();
        if (texto.Any(c => char.IsLetter(c))) return null;
        var digitos = new string(texto.Where(char.IsDigit).ToArray());

        // Com código do país: 55 + 10/11 dígitos.
        if ((digitos.Length == 12 || digitos.Length == 13) && digitos.StartsWith("55"))
            digitos = digitos[2..];
        else if (texto.StartsWith('+'))
            return null; // outro país
        if (digitos.StartsWith('0')) digitos = digitos.TrimStart('0'); // 0XX de operadora/discagem

        if (digitos.Length != 10 && digitos.Length != 11) return null;
        var ddd = int.Parse(digitos[..2]);
        if (!DddsValidos.Contains(ddd)) return null;
        var numero = digitos[2..];
        // Celular: 9 dígitos começando com 9. Fixo (WhatsApp Business): 8 dígitos começando com 2-5.
        var valido = numero.Length == 9 ? numero[0] == '9' : numero[0] is >= '2' and <= '5';
        return valido ? $"+55{digitos}" : null;
    }

    public static bool EhValido(string? entrada) => Normalizar(entrada) is not null;
}
