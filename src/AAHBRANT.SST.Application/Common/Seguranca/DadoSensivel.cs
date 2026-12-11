namespace AAHBRANT.SST.Application.Common.Seguranca;

// Permissão de campo (LGPD, dado de saúde — 10/12/2026). O [Authorize] do controller decide se a pessoa
// abre o endpoint; esta interface decide, dentro do handler, se um CAMPO sensível vem preenchido. Mesmas
// regras de PermissaoAuthorizationHandler: Entra ID desligado = tudo liberado (ambiente local), App Role
// reconhecida = global, senão a matriz Perfil x Permissão por obra (IAcessoPorObraService).
// A implementação mora na Api (depende de HttpContext). Fora de requisição HTTP (Worker, jobs) não há
// implementação registrada: os handlers recebem null e tratam como SEM permissão (falha fechada).
public interface IPermissaoUsuarioAtual
{
    Task<EscopoPermissao> ObterEscopoAsync(string codigoPermissao, CancellationToken ct);
}

public static class PermissoesDadoSensivel
{
    // Conteúdo clínico do ASO (observações clínicas, arquivo do exame) e, por não existir permissão
    // própria de dado pessoal de trabalhador no catálogo, também CPF/RG completos no perfil do trabalhador.
    public const string AsoVerClinico = "aso:ver_clinico";

    public static readonly EscopoPermissao Nenhum = new(false, Array.Empty<Guid>());

    public static async Task<EscopoPermissao> EscopoAsync(this IPermissaoUsuarioAtual? permissoes, string codigo, CancellationToken ct)
        => permissoes is null ? Nenhum : await permissoes.ObterEscopoAsync(codigo, ct);
}

// Máscaras de documento para quem não tem permissão de dado pessoal: mostra só o miolo do CPF
// (***.456.789-**) e só os 2 últimos caracteres do RG, mantendo a pontuação.
public static class MascaraDocumento
{
    public static string Cpf(string? cpf)
    {
        var digitos = new string((cpf ?? string.Empty).Where(char.IsDigit).ToArray());
        return digitos.Length == 11
            ? $"***.{digitos.Substring(3, 3)}.{digitos.Substring(6, 3)}-**"
            : string.IsNullOrEmpty(cpf) ? string.Empty : "***.***.***-**";
    }

    public static string? Rg(string? rg)
    {
        if (string.IsNullOrWhiteSpace(rg)) return rg;
        var alfanumericos = rg.Count(char.IsLetterOrDigit);
        var visiveis = alfanumericos > 4 ? 2 : 0;
        var vistos = 0;
        return new string(rg.Select(c =>
        {
            if (!char.IsLetterOrDigit(c)) return c;
            vistos++;
            return vistos > alfanumericos - visiveis ? c : '*';
        }).ToArray());
    }
}
