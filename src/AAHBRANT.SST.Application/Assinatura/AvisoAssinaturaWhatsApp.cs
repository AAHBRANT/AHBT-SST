using AAHBRANT.SST.Application.Common;
using System.Security.Cryptography;
using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Application.Relatorios;
using AAHBRANT.SST.Domain.Entidades;
using Microsoft.Extensions.Logging;

namespace AAHBRANT.SST.Application.Assinatura;

// Aviso de documento para assinar no WhatsApp oficial (09/12/2026). Desde 10/12/2026 quem recebe, o liga/desliga de
// cada disparo e as pausas vêm de Administração › Envios automáticos › Documento para assinar; só sai para quem tem
// WhatsApp e autorização LGPD no próprio perfil de usuário. Cada envio vira um RastreioEnvioWhatsApp (trilha de assinatura) e o botão leva
// ?wa={token} para registrar o clique. Nunca derruba quem chamou: falha de envio só vira log.
public static class AvisoAssinaturaWhatsApp
{
    public const string Modelo = "documento_para_assinar";

    public static async Task<int> AvisarAsync(IAppDbContext db, IWhatsAppService? whatsapp, ILogger logger,
        Guid obraId, string entidadeTipo, Guid entidadeId, string documento, string caminhoBotao, CancellationToken ct,
        Guid? somenteUsuarioId = null, int modo = OpcoesDocumento.Inspecao, IAvisoFalhaEnvio? avisoFalha = null)
    {
        if (whatsapp is null || !whatsapp.Configurado) return 0;
        var enviados = 0;
        var falhas = new List<string>();
        try
        {
            if (await BloqueioAsync(db, obraId, modo, ct) is not null) return 0;
            // Quem recebe: Envios automáticos › Documento para assinar (pessoas da obra e de "Todas as obras").
            // No clique ou no lembrete vai só para a pessoa escolhida.
            var ids = somenteUsuarioId is { } so
                ? new List<Guid> { so }
                : await DestinatariosEnvio.DaObraAsync(db, TipoRelatorio.DocumentoParaAssinar, obraId, ct);
            var equipe = (await EquipeWhatsApp.UsuariosAsync(db, obraId, ids, ct))
                .Where(m => m.PodeReceber)
                .DistinctBy(m => m.WhatsApp)
                .ToList();

            foreach (var m in equipe)
            {
                var rastreio = new RastreioEnvioWhatsApp
                {
                    EntidadeTipo = entidadeTipo,
                    EntidadeId = entidadeId,
                    ObraId = obraId,
                    Documento = Cortar(documento, 200),
                    CaminhoBotao = Cortar(caminhoBotao, 200),
                    UsuarioId = m.UsuarioId,
                    DestinatarioNome = Cortar(m.Nome, 150),
                    DestinatarioPapel = m.Papel,
                    DestinatarioEmail = m.Email,
                    TelefoneFinal = m.TelefoneFinal,
                    Token = NovoToken(),
                    EnviadoEm = DateTime.UtcNow,
                };
                try
                {
                    var primeiroNome = m.Nome.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? m.Nome;
                    var botao = $"{caminhoBotao}{(caminhoBotao.Contains('?') ? '&' : '?')}wa={rastreio.Token}";
                    rastreio.MensagemId = await whatsapp.EnviarModeloAsync(new MensagemModeloWhatsApp(m.WhatsApp!, Modelo,
                        new[] { primeiroNome, documento }, TipoCabecalhoWhatsApp.Nenhum, null, null, botao), ct);
                    enviados++;
                }
                catch (Exception ex)
                {
                    rastreio.FalhouEm = DateTime.UtcNow;
                    rastreio.Erro = Cortar(ex.Message, 300);
                    falhas.Add($"{m.Nome} ({documento}): {ex.Message}");
                    logger.LogWarning(ex, "Falha ao avisar assinatura no WhatsApp ({Documento}).", documento);
                }
                db.RastreiosEnvioWhatsApp.Add(rastreio);
            }
            if (equipe.Count > 0) await db.SaveChangesAsync(ct);
            if (falhas.Count > 0 && avisoFalha is not null) await avisoFalha.AvisarAsync(TipoRelatorio.DocumentoParaAssinar, falhas, ct);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Falha ao avisar assinatura no WhatsApp ({Documento}).", documento);
        }
        return enviados;
    }

    // Envios automáticos › Documento para assinar: desligado, disparo desligado ou em pausa (geral ou da obra).
    // Devolve o motivo, ou null se pode sair.
    public static async Task<string?> BloqueioAsync(IAppDbContext db, Guid obraId, int modo, CancellationToken ct)
    {
        var regra = await EnviosAgendados.ObterRegraAsync(db, TipoRelatorio.DocumentoParaAssinar, ct);
        var hoje = FusoBrasilia.Agora().Date;
        if (!regra.Ligado) return "O aviso de documento para assinar está desligado em Administração › Envios automáticos.";
        if ((regra.Opcoes & modo) == 0) return "Este tipo de aviso está desligado em Administração › Envios automáticos.";
        if (EnviosAgendados.EmPausa(regra.Config, hoje)) return "O aviso de documento para assinar está em pausa em Administração › Envios automáticos.";
        if (await DestinatariosEnvio.ObraPausadaAsync(db, TipoRelatorio.DocumentoParaAssinar, obraId, hoje, ct))
            return "Os avisos desta obra estão em pausa em Administração › Envios automáticos.";
        return null;
    }

    private static string NovoToken() => Convert.ToHexString(RandomNumberGenerator.GetBytes(12)).ToLowerInvariant();

    private static string Cortar(string s, int max) => s.Length <= max ? s : s[..max];
}
