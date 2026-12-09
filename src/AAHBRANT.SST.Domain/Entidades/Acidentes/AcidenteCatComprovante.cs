using AAHBRANT.SST.Domain.Common;

namespace AAHBRANT.SST.Domain.Entidades;

// Comprovante (PDF) da CAT emitida no site do INSS. Um ativo por ocorrência; o anterior é desativado ao trocar.
public class AcidenteCatComprovante : AuditableEntity
{
    public Guid AcidenteId { get; set; }
    public Acidente? Acidente { get; set; }
    public byte[] Conteudo { get; set; } = Array.Empty<byte>();
    public string ContentType { get; set; } = string.Empty;
    public string NomeArquivo { get; set; } = string.Empty;
}
