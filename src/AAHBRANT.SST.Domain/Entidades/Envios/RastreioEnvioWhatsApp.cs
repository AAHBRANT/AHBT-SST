using AAHBRANT.SST.Domain.Common;

namespace AAHBRANT.SST.Domain.Entidades;

// Trilha de assinatura (09/12/2026): um registro por aviso de "documento para assinar" enviado no WhatsApp.
// Guarda cada etapa que a Meta informa pelo webhook (entregue, lido, falhou) e o clique no botão do aviso
// (o link leva ?wa={Token}). O número completo não é guardado: só os 4 últimos dígitos (LGPD).
public class RastreioEnvioWhatsApp : AuditableEntity
{
    public string EntidadeTipo { get; set; } = string.Empty; // mesmo valor de DocumentoAssinatura.EntidadeTipo, ex.: "Inspecao"
    public Guid EntidadeId { get; set; }
    public Guid? ObraId { get; set; }
    public string Documento { get; set; } = string.Empty;
    public string CaminhoBotao { get; set; } = string.Empty; // sem o ?wa=, para o "Reenviar aviso"

    public Guid? ContatoObraId { get; set; }
    public Guid? UsuarioId { get; set; }
    public string DestinatarioNome { get; set; } = string.Empty;
    public string? DestinatarioPapel { get; set; }
    public string? DestinatarioEmail { get; set; }
    public string TelefoneFinal { get; set; } = string.Empty;

    public string? MensagemId { get; set; }
    public string Token { get; set; } = string.Empty;

    public DateTime EnviadoEm { get; set; }
    public DateTime? EntregueEm { get; set; }
    public DateTime? LidoEm { get; set; }
    public DateTime? FalhouEm { get; set; }
    public string? Erro { get; set; }
    public DateTime? AbriuLinkEm { get; set; }
}
