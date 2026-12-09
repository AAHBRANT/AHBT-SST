using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Domain.Entidades;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AAHBRANT.SST.Application.Assinatura;

// Aviso de documento para assinar no WhatsApp oficial (09/12/2026): vai para o Gestor e o Engenheiro
// cadastrados em "Contatos da obra", com WhatsApp, consentimento LGPD registrado e canal WhatsApp ou Ambos.
// Nunca derruba quem chamou: falha de envio só vira log.
public static class AvisoAssinaturaWhatsApp
{
    public const string Modelo = "documento_para_assinar";

    public static async Task<int> AvisarAsync(IAppDbContext db, IWhatsAppService? whatsapp, ILogger logger,
        Guid obraId, string documento, string caminhoBotao, CancellationToken ct)
    {
        if (whatsapp is null || !whatsapp.Configurado) return 0;
        var enviados = 0;
        try
        {
            var contatos = await db.ContatosObra.IgnoreQueryFilters()
                .Where(c => c.Ativo && c.ObraId == obraId && c.WhatsApp != null && c.ConsentimentoWhatsAppEm != null
                    && (c.Papel == PapelContatoObra.Gestor || c.Papel == PapelContatoObra.Engenheiro)
                    && (c.CanalPreferido == CanalPreferidoContato.WhatsApp || c.CanalPreferido == CanalPreferidoContato.Ambos))
                .Select(c => new { c.Nome, c.WhatsApp })
                .ToListAsync(ct);

            foreach (var c in contatos.DistinctBy(c => c.WhatsApp))
            {
                try
                {
                    var primeiroNome = c.Nome.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? c.Nome;
                    await whatsapp.EnviarModeloAsync(new MensagemModeloWhatsApp(c.WhatsApp!, Modelo,
                        new[] { primeiroNome, documento }, TipoCabecalhoWhatsApp.Nenhum, null, null, caminhoBotao), ct);
                    enviados++;
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "Falha ao avisar assinatura no WhatsApp ({Documento}).", documento);
                }
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Falha ao listar contatos para o aviso de assinatura ({Documento}).", documento);
        }
        return enviados;
    }
}
