using AAHBRANT.SST.Domain.Common;
using AAHBRANT.SST.Domain.Enums;

namespace AAHBRANT.SST.Domain.Entidades;

// Documento anexo da ocorrência (vistoria, ata, laudo, BO...). Antes da assinatura pode ser removido;
// depois, só se acrescenta (AposAssinatura = true, com motivo) e nada sai. HashSha256 prova a integridade.
public class AcidenteDocumento : AuditableEntity
{
    public Guid AcidenteId { get; set; }
    public Acidente? Acidente { get; set; }
    public TipoDocumentoOcorrencia Tipo { get; set; }
    public string NomeArquivo { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long Tamanho { get; set; }
    public byte[] Conteudo { get; set; } = Array.Empty<byte>();
    public string HashSha256 { get; set; } = string.Empty;
    public string? Descricao { get; set; }
    public Guid? AnexadoPorUsuarioId { get; set; }
    public bool AposAssinatura { get; set; }
    public string? MotivoAposAssinatura { get; set; }
}
