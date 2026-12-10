using AAHBRANT.SST.Domain.Common;

namespace AAHBRANT.SST.Domain.Entidades;

// Contatos fixos da obra que recebem documentos (09/12/2026): quatro papéis, no máximo um contato
// ativo por papel em cada obra (índice único filtrado). O envio é sempre manual — o técnico/engenheiro
// confere a prévia e clica em enviar; nada sai sozinho.
public enum PapelContatoObra
{
    Gestor = 1,
    Engenheiro = 2,
    Encarregado = 3,
    ClienteFiscal = 4,
    // 09/12/2026: separados do "Engenheiro" (que passa a ser o de produção) para diferenciar.
    EngenheiroSeguranca = 5,
    TecnicoSeguranca = 6
}

public enum CanalPreferidoContato
{
    WhatsApp = 1,
    Email = 2,
    Ambos = 3
}

public class ContatoObra : AuditableEntity
{
    public Guid ObraId { get; set; }
    public Obra? Obra { get; set; }

    public PapelContatoObra Papel { get; set; }
    public string Nome { get; set; } = string.Empty;
    public string? Cargo { get; set; }

    // Sempre gravado em E.164 (+55DDNNNNNNNNN) — ver TelefoneWhatsApp.Normalizar.
    public string? WhatsApp { get; set; }
    public string? Email { get; set; }

    public bool RecebeOcorrencias { get; set; } = true;
    public bool RecebeRelatorios { get; set; } = true;
    public bool RecebeDds { get; set; }
    public bool RecebeInspecoes { get; set; }

    public CanalPreferidoContato CanalPreferido { get; set; } = CanalPreferidoContato.Email;

    public string? SubstitutoNome { get; set; }
    public string? SubstitutoWhatsApp { get; set; }
    public string? SubstitutoEmail { get; set; }

    // LGPD: WhatsApp só é usado com consentimento registrado (quando e por quem).
    public DateTime? ConsentimentoWhatsAppEm { get; set; }
    public string? ConsentimentoWhatsAppRegistradoPor { get; set; }
}
