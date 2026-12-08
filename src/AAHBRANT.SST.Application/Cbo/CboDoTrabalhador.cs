namespace AAHBRANT.SST.Application.Cbo;

// CBO que vale para um colaborador (08/12/2026): o do próprio colaborador (vindo do G-RH) e, quando vazio, o da
// função. A função é o nome padrão do PGR; o tipo real (ex.: motorista de munck x de caminhão) está no CBO da pessoa.
public static class CboDoTrabalhador
{
    // Guarda no mesmo formato da função ("7825-10"); valor sem 6 dígitos vira nulo.
    public static string? Normalizar(string? valor) => CodigoCbo.Normalizar(valor) is { } c ? CodigoCbo.Formatar(c) : null;

    public static string? Resolver(string? cboTrabalhador, string? cboFuncao)
        => !string.IsNullOrWhiteSpace(cboTrabalhador) ? cboTrabalhador : string.IsNullOrWhiteSpace(cboFuncao) ? null : cboFuncao;
}
