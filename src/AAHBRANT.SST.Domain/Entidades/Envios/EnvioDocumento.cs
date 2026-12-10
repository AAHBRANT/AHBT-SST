using AAHBRANT.SST.Domain.Common;

namespace AAHBRANT.SST.Domain.Entidades;

// Histórico de envios de documentos aos contatos da obra (09/12/2026): uma linha por destinatário e
// canal. Também é o registro (LGPD) de quem recebeu o documento fora da empresa.
public enum TipoDocumentoEnvio
{
    Ocorrencia = 1,
    Relatorio = 2,
    Dds = 3,
    Inspecao = 4
}

public enum CanalEnvio
{
    Email = 1,
    WhatsApp = 2
}

public enum StatusEnvioDocumento
{
    Pendente = 1,
    Enviado = 2,
    Falhou = 3,
    // Canal ainda não disponível (WhatsApp enquanto a API não é contratada).
    Indisponivel = 4
}

public class EnvioDocumento : AuditableEntity
{
    public TipoDocumentoEnvio TipoDocumento { get; set; }
    public Guid DocumentoId { get; set; }

    public Guid ObraId { get; set; }
    public Obra? Obra { get; set; }

    public Guid? ContatoObraId { get; set; }
    public ContatoObra? ContatoObra { get; set; }
    public Guid? UsuarioDestinoId { get; set; }
    public PapelContatoObra? Papel { get; set; }
    public string DestinatarioNome { get; set; } = string.Empty;
    // E-mail ou telefone E.164, conforme o canal.
    public string Destino { get; set; } = string.Empty;

    public CanalEnvio Canal { get; set; }
    public StatusEnvioDocumento Status { get; set; } = StatusEnvioDocumento.Pendente;
    public string? Erro { get; set; }

    public Guid? EnviadoPorUsuarioId { get; set; }
    public string EnviadoPorNome { get; set; } = string.Empty;
    public DateTime EnviadoEmUtc { get; set; }
}
