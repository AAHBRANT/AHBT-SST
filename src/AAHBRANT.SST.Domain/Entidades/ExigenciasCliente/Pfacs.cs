using AAHBRANT.SST.Domain.Common;
using AAHBRANT.SST.Domain.Enums;

namespace AAHBRANT.SST.Domain.Entidades;

// PFACS — Planejamento Formal de Atividade Crítica Significativa (formulário InterCement BR-ST-RE-058 V.8),
// 30/12/2026. Fase 1: elaborar, anexar e emitir o PDF para assinar à mão. Aprovação no sistema, ciência da
// InterCement, termo da equipe e travas da PT são das próximas fases. Só na obra com ExigenciasInterCementDesde.
public class Pfacs : AuditableEntity
{
    public Guid ObraId { get; set; }
    public Obra? Obra { get; set; }
    public string Numero { get; set; } = string.Empty;
    public int Revisao { get; set; }

    // Atividade do PGR que serviu de base; nula quando a atividade foi digitada.
    public Guid? AtividadeId { get; set; }
    public Atividade? Atividade { get; set; }
    public string AtividadeNome { get; set; } = string.Empty;
    public string? Area { get; set; }
    public string? Equipamento { get; set; }
    public bool Rotineira { get; set; }
    public DateTime DataElaboracao { get; set; }
    public DateTime? DataVencimento { get; set; }

    // Itens 1 a 14 do formulário (ConteudoPfacs), como em GeracaoPgrEap.EstruturaJson.
    public string ConteudoJson { get; set; } = "{}";

    public ICollection<PfacsAnexo> Anexos { get; set; } = new List<PfacsAnexo>();
}

public class PfacsAnexo : AuditableEntity
{
    public Guid PfacsId { get; set; }
    public Pfacs? Pfacs { get; set; }
    public TipoAnexoPfacs Tipo { get; set; }
    public string ArquivoNome { get; set; } = string.Empty;
    public string ArquivoContentType { get; set; } = string.Empty;
    public byte[] ArquivoConteudo { get; set; } = Array.Empty<byte>();
}
