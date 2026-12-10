using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Domain.Enums;

namespace AAHBRANT.SST.Application.Tests.TestSupport;

// Usuários do sistema com WhatsApp no perfil (10/12/2026): quem recebe avisos, relatórios e pedidos de assinatura.
public static class EquipeDeTeste
{
    public const string FuncaoTecnico = "Técnico de Segurança do Trabalho";
    public const string FuncaoEngenheiro = "Engenheiro de Segurança do Trabalho";

    // obraId nulo = perfil global. funcao nula = sem funcionário vinculado (administrativo).
    public static Usuario Usuario(IAppDbContext db, Guid? obraId, string nome, string? funcao = null,
        string? whatsApp = null, bool autorizado = true, string? email = null)
    {
        var perfil = new PerfilAcesso { Nome = $"Perfil {Guid.NewGuid():N}" };
        db.PerfisAcesso.Add(perfil);
        var usuario = new Usuario
        {
            Nome = nome,
            Email = email ?? $"{Guid.NewGuid():N}@aahbrant.com",
            Status = StatusUsuario.Ativo,
            WhatsApp = whatsApp,
            ConsentimentoWhatsAppEm = whatsApp is not null && autorizado ? DateTime.UtcNow : null,
        };
        if (funcao is not null)
        {
            var f = new Funcao { Nome = funcao };
            db.Funcoes.Add(f);
            var t = new Trabalhador { Nome = nome, ObraId = obraId ?? Guid.NewGuid(), FuncaoId = f.Id, Funcao = f, Cpf = "52998224725" };
            db.Trabalhadores.Add(t);
            usuario.TrabalhadorId = t.Id;
            usuario.Trabalhador = t;
        }
        db.Usuarios.Add(usuario);
        db.UsuariosPerfilObra.Add(new UsuarioPerfilObra { UsuarioId = usuario.Id, PerfilAcessoId = perfil.Id, ObraId = obraId });
        return usuario;
    }
}
