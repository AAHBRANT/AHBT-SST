using AAHBRANT.SST.Application.Common;
using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.Assinatura;

// Quem recebe pelo WhatsApp (10/12/2026): só USUÁRIOS do sistema (administrativo, técnico, engenheiro), com o
// WhatsApp no próprio perfil. Funcionário de campo não recebe nada. Não existe mais "contato da obra".
public record MembroEquipeWhatsApp(Guid UsuarioId, string Nome, string Email, string? WhatsApp, DateTime? AutorizadoEm,
    string Papel, bool EhSeguranca, bool EhEngenheiro, bool PerfilNestaObra)
{
    public bool Autorizado => AutorizadoEm is not null;

    public bool PodeReceber => WhatsApp is not null && Autorizado;

    public string? MotivoNaoRecebe => WhatsApp is null ? "sem WhatsApp no perfil"
        : !Autorizado ? "sem autorização LGPD no perfil"
        : null;

    public string TelefoneFinal => WhatsApp is null ? "" : WhatsApp.Length >= 4 ? WhatsApp[^4..] : WhatsApp;
}

public static class EquipeWhatsApp
{
    // Usuários ativos com acesso à obra (perfil nesta obra ou global). Roda também no Worker: ignora o filtro de
    // escopo e reaplica o Ativo.
    public static Task<List<MembroEquipeWhatsApp>> DaObraAsync(IAppDbContext db, Guid obraId, CancellationToken ct) =>
        MontarAsync(db, obraId, u => u.PerfisPorObra.Any(p => p.Ativo && (p.ObraId == null || p.ObraId == obraId)), ct);

    // Pessoas escolhidas em Envios automáticos (10/12/2026), com o papel de cada uma.
    public static Task<List<MembroEquipeWhatsApp>> UsuariosAsync(IAppDbContext db, Guid obraId, IReadOnlyCollection<Guid> ids, CancellationToken ct) =>
        MontarAsync(db, obraId, u => ids.Contains(u.Id), ct);

    private static async Task<List<MembroEquipeWhatsApp>> MontarAsync(IAppDbContext db, Guid obraId,
        System.Linq.Expressions.Expression<Func<Domain.Entidades.Usuario, bool>> filtro, CancellationToken ct)
    {
        var usuarios = await db.Usuarios.IgnoreQueryFilters().AsNoTracking()
            .Where(u => u.Ativo && u.Status == StatusUsuario.Ativo)
            .Where(filtro)
            .Select(u => new
            {
                u.Id, u.Nome, u.Email, u.WhatsApp, u.ConsentimentoWhatsAppEm,
                NestaObra = u.PerfisPorObra.Any(p => p.Ativo && p.ObraId == obraId),
                Funcao = u.Trabalhador != null && u.Trabalhador.Funcao != null ? u.Trabalhador.Funcao.Nome : null,
            })
            .ToListAsync(ct);
        return usuarios.Select(u =>
        {
            var tecnico = FuncaoSstClassifier.EhTecnicoSeguranca(u.Funcao);
            var engenheiro = FuncaoSstClassifier.EhEngenheiroSeguranca(u.Funcao);
            var papel = engenheiro ? "Engenheiro de segurança" : tecnico ? "Técnico de segurança" : (u.Funcao ?? "Administrativo");
            return new MembroEquipeWhatsApp(u.Id, u.Nome.Trim(), u.Email, u.WhatsApp, u.ConsentimentoWhatsAppEm,
                papel, tecnico || engenheiro, engenheiro, u.NestaObra);
        })
        .OrderByDescending(m => m.EhSeguranca).ThenBy(m => m.Nome)
        .ToList();
    }

    // Quem assina documento de SST: técnico e engenheiro de segurança da obra.
    public static async Task<List<MembroEquipeWhatsApp>> SegurancaDaObraAsync(IAppDbContext db, Guid obraId, CancellationToken ct) =>
        (await DaObraAsync(db, obraId, ct)).Where(m => m.EhSeguranca).ToList();
}
