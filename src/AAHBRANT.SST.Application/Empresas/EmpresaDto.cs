namespace AAHBRANT.SST.Application.Empresas;

public record EmpresaDto(
    Guid Id,
    string RazaoSocial,
    string? NomeFantasia,
    string Cnpj,
    string? TipoServicoPrestado,
    string? ContatoNome,
    string? ContatoTelefone,
    string? ContatoEmail,
    string Status,
    string Tipo = "Empreiteira",
    string Parecer = "NaoAnalisada",
    string? ParecerResumo = null,
    DateTime? ParecerEm = null,
    bool LiberadaPorExcecao = false,
    DateOnly? LiberacaoExcecaoAte = null)
{
    // Não apta = empresa bloqueada (decisão de 17/12/2026), salvo liberação por exceção ainda vigente.
    public bool Bloqueada => Parecer == "NaoApta" && !(LiberadaPorExcecao
        && (LiberacaoExcecaoAte is null || LiberacaoExcecaoAte >= DateOnly.FromDateTime(DateTime.UtcNow)));
}
