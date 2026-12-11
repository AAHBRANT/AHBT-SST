using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.Common.Seguranca;

// Quem está pedindo (oid do token) é Administrador? Usado pelas regras anti-escalada de
// privilégio de AtribuirPerfilObra e DefinirPermissoesPerfil: só usuário ativo, com vínculo
// ativo a um perfil ativo do tipo Administrador (em qualquer escopo).
public static class SolicitanteEhAdministrador
{
    public static async Task<bool> VerificarAsync(IAppDbContext db, string? azureAdObjectId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(azureAdObjectId)) return false;

        return await db.Usuarios
            .Where(u => u.AzureAdObjectId == azureAdObjectId && u.Status == StatusUsuario.Ativo)
            .SelectMany(u => u.PerfisPorObra)
            .AnyAsync(v => v.Ativo && v.PerfilAcesso != null && v.PerfilAcesso.Ativo
                && v.PerfilAcesso.Tipo == TipoPerfilAcesso.Administrador, ct);
    }
}
