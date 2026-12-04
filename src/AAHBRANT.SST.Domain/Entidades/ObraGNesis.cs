using AAHBRANT.SST.Domain.Common;

namespace AAHBRANT.SST.Domain.Entidades;

public enum DecisaoObraGNesis
{
    Pendente = 0,
    Ativada = 1,
    NaoEhObra = 2
}

// Centro de custo do G-NESIS visto pelo SST. Cada código aparece uma única vez e aguarda a decisão da administração:
// virar Obra do SST (já ligada por GsupriObra) ou ser marcado como "Não é obra". Nada é apagado.
// A decisão humana nunca é sobrescrita pela sincronização. Regras em docs/integracoes/g-supri.md.
public class ObraGNesis : AuditableEntity
{
    // Normalizado (trim + maiúsculas). Mesmo padrão de GsupriObra.CodigoExterno.
    public string CodigoExterno { get; set; } = "";
    public string Nome { get; set; } = "";
    public string? NomeCompleto { get; set; }
    public string StatusGNesis { get; set; } = "";
    public string? Cep { get; set; }
    public string? Endereco { get; set; }
    public string? Cidade { get; set; }
    public string? Uf { get; set; }

    public DecisaoObraGNesis Decisao { get; set; } = DecisaoObraGNesis.Pendente;
    // true quando a regra automática decidiu (arquivada, "teste" no nome ou código já vinculado ao SST).
    public bool DecisaoAutomatica { get; set; }
    public Guid? ObraId { get; set; }
    public DateTime? DecididaEmUtc { get; set; }
    public Guid? DecididaPor { get; set; }
}
