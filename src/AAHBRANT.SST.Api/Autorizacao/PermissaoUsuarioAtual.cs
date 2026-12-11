using System.Security.Claims;
using AAHBRANT.SST.Application.Common.Seguranca;

namespace AAHBRANT.SST.Api.Autorizacao;

// Permissão de campo dentro dos handlers (ver IPermissaoUsuarioAtual). Segue a mesma ordem de
// PermissaoAuthorizationHandler para códigos da matriz: Entra ID desligado libera tudo; App Role
// reconhecida vale como global; senão o escopo por obra do usuário humano logado.
public class PermissaoUsuarioAtual : IPermissaoUsuarioAtual
{
    private readonly IHttpContextAccessor _http;
    private readonly IConfiguration _configuracao;
    private readonly IAcessoPorObraService _acesso;

    public PermissaoUsuarioAtual(IHttpContextAccessor http, IConfiguration configuracao, IAcessoPorObraService acesso)
    {
        _http = http;
        _configuracao = configuracao;
        _acesso = acesso;
    }

    public async Task<EscopoPermissao> ObterEscopoAsync(string codigoPermissao, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(_configuracao["AzureAd:TenantId"]))
            return new EscopoPermissao(true, Array.Empty<Guid>());

        var usuario = _http.HttpContext?.User;
        if (usuario?.Identity?.IsAuthenticated != true) return PermissoesDadoSensivel.Nenhum;

        if (AppRolesReconhecidas.TemPermissao(usuario, codigoPermissao))
            return new EscopoPermissao(true, Array.Empty<Guid>());

        var oid = usuario.FindFirst("oid")?.Value ?? usuario.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        return await _acesso.ObterEscopoAsync(oid, codigoPermissao, ct);
    }
}
