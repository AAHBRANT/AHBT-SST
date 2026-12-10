using System.Security.Cryptography;
using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Domain.Entidades;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AAHBRANT.SST.Application.Assinatura;

// Aviso de documento para assinar no WhatsApp oficial (09/12/2026). Vai para quem assina: Técnico e Engenheiro
// de segurança cadastrados em "Contatos da obra", com WhatsApp, consentimento LGPD registrado e canal WhatsApp
// ou Ambos. Cada envio vira um RastreioEnvioWhatsApp (trilha de assinatura) e o botão leva ?wa={token} para
// registrar o clique. Nunca derruba quem chamou: falha de envio só vira log (e fica na trilha como "falhou").
public static class AvisoAssinaturaWhatsApp
{
    public const string Modelo = "documento_para_assinar";

    public static readonly PapelContatoObra[] PapeisQueAssinam =
        { PapelContatoObra.TecnicoSeguranca, PapelContatoObra.EngenheiroSeguranca };

    public static async Task<int> AvisarAsync(IAppDbContext db, IWhatsAppService? whatsapp, ILogger logger,
        Guid obraId, string entidadeTipo, Guid entidadeId, string documento, string caminhoBotao, CancellationToken ct,
        Guid? somenteContatoId = null)
    {
        if (whatsapp is null || !whatsapp.Configurado) return 0;
        var enviados = 0;
        try
        {
            var contatos = await db.ContatosObra.IgnoreQueryFilters()
                .Where(c => c.Ativo && c.ObraId == obraId && c.WhatsApp != null && c.ConsentimentoWhatsAppEm != null
                    && PapeisQueAssinam.Contains(c.Papel)
                    && (somenteContatoId == null || c.Id == somenteContatoId)
                    && (c.CanalPreferido == CanalPreferidoContato.WhatsApp || c.CanalPreferido == CanalPreferidoContato.Ambos))
                .Select(c => new { c.Id, c.Nome, c.WhatsApp, c.Email, c.Papel })
                .ToListAsync(ct);

            foreach (var c in contatos.DistinctBy(c => c.WhatsApp))
            {
                var rastreio = new RastreioEnvioWhatsApp
                {
                    EntidadeTipo = entidadeTipo,
                    EntidadeId = entidadeId,
                    ObraId = obraId,
                    Documento = Cortar(documento, 200),
                    CaminhoBotao = Cortar(caminhoBotao, 200),
                    ContatoObraId = c.Id,
                    DestinatarioNome = Cortar(c.Nome, 150),
                    DestinatarioPapel = NomePapel(c.Papel),
                    DestinatarioEmail = c.Email,
                    TelefoneFinal = c.WhatsApp!.Length >= 4 ? c.WhatsApp[^4..] : c.WhatsApp,
                    Token = NovoToken(),
                    EnviadoEm = DateTime.UtcNow,
                };
                try
                {
                    var primeiroNome = c.Nome.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? c.Nome;
                    var botao = $"{caminhoBotao}{(caminhoBotao.Contains('?') ? '&' : '?')}wa={rastreio.Token}";
                    rastreio.MensagemId = await whatsapp.EnviarModeloAsync(new MensagemModeloWhatsApp(c.WhatsApp!, Modelo,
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
            if (contatos.Count > 0) await db.SaveChangesAsync(ct);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Falha ao avisar assinatura no WhatsApp ({Documento}).", documento);
        }
        return enviados;
    }

    public static string NomePapel(PapelContatoObra papel) => papel switch
    {
        PapelContatoObra.Gestor => "Gestor da obra",
        PapelContatoObra.Engenheiro => "Engenheiro de produção",
        PapelContatoObra.EngenheiroSeguranca => "Engenheiro de segurança",
        PapelContatoObra.TecnicoSeguranca => "Técnico de segurança",
        PapelContatoObra.Encarregado => "Encarregado",
        PapelContatoObra.ClienteFiscal => "Cliente / Fiscal",
        _ => "Contato",
    };

    private static string NovoToken() => Convert.ToHexString(RandomNumberGenerator.GetBytes(12)).ToLowerInvariant();

    private static string Cortar(string s, int max) => s.Length <= max ? s : s[..max];
}
