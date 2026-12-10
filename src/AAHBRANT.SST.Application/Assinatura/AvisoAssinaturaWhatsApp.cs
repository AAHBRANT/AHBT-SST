using System.Security.Cryptography;
using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Domain.Entidades;
using Microsoft.Extensions.Logging;

namespace AAHBRANT.SST.Application.Assinatura;

// Aviso de documento para assinar no WhatsApp oficial (09/12/2026; destinatários pelo perfil do usuário desde
// 10/12/2026). Vai para o Técnico e o Engenheiro de segurança da obra que têm WhatsApp e autorização LGPD no
// próprio perfil de usuário. Cada envio vira um RastreioEnvioWhatsApp (trilha de assinatura) e o botão leva
// ?wa={token} para registrar o clique. Nunca derruba quem chamou: falha de envio só vira log.
public static class AvisoAssinaturaWhatsApp
{
    public const string Modelo = "documento_para_assinar";

    public static async Task<int> AvisarAsync(IAppDbContext db, IWhatsAppService? whatsapp, ILogger logger,
        Guid obraId, string entidadeTipo, Guid entidadeId, string documento, string caminhoBotao, CancellationToken ct,
        Guid? somenteUsuarioId = null)
    {
        if (whatsapp is null || !whatsapp.Configurado) return 0;
        var enviados = 0;
        try
        {
            var equipe = (await EquipeWhatsApp.SegurancaDaObraAsync(db, obraId, ct))
                .Where(m => m.PodeReceber && (somenteUsuarioId == null || m.UsuarioId == somenteUsuarioId))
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
                    logger.LogWarning(ex, "Falha ao avisar assinatura no WhatsApp ({Documento}).", documento);
                }
                db.RastreiosEnvioWhatsApp.Add(rastreio);
            }
            if (equipe.Count > 0) await db.SaveChangesAsync(ct);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Falha ao avisar assinatura no WhatsApp ({Documento}).", documento);
        }
        return enviados;
    }

    private static string NovoToken() => Convert.ToHexString(RandomNumberGenerator.GetBytes(12)).ToLowerInvariant();

    private static string Cortar(string s, int max) => s.Length <= max ? s : s[..max];
}
