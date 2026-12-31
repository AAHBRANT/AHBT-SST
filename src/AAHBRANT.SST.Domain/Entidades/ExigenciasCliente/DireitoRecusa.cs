using AAHBRANT.SST.Domain.Common;
using AAHBRANT.SST.Domain.Enums;

namespace AAHBRANT.SST.Domain.Entidades;

// Direito de Recusa (formulário InterCement BR-ST-RE-028 v.06, procedimento BR-ST-PR-029 v.2), 31/12/2026.
// Registro, avaliação da gestão, avaliação da Segurança do Trabalho e encerramento. Só na obra com ExigenciasInterCementDesde.
public class DireitoRecusa : AuditableEntity
{
    public Guid ObraId { get; set; }
    public Obra? Obra { get; set; }
    public string Numero { get; set; } = string.Empty;

    public DateTime Data { get; set; }
    public string Empresa { get; set; } = string.Empty;
    public string GestorImediato { get; set; } = string.Empty;
    public string NomeIdentificou { get; set; } = string.Empty;
    public int PessoasEnvolvidas { get; set; }
    public string Local { get; set; } = string.Empty;
    public OrigemDireitoRecusa OrigemAtividade { get; set; }
    public string Descricao { get; set; } = string.Empty;
    public RiscoDireitoRecusa Riscos { get; set; }
    public string? OutroRisco { get; set; }

    public bool? RiscoProcede { get; set; }
    public bool? PossivelControlar { get; set; }
    public string? RecomendacoesGestao { get; set; }
    public string? AvaliadorGestao { get; set; }
    public DateTime? DataAvaliacaoGestao { get; set; }

    public bool? AcaoAdequada { get; set; }
    public string? ComentariosSst { get; set; }
    public string? AvaliadorSst { get; set; }
    public DateTime? DataAvaliacaoSst { get; set; }

    public bool? RiscoEliminado { get; set; }
    public bool? AindaExisteRisco { get; set; }
    public string? ResponsavelEncerramento { get; set; }
    public DateTime? DataEncerramento { get; set; }

    // Divulgação em DDS ou comitê, sem identificar a pessoa (PR-029, item 4).
    public DateTime? DataDivulgacao { get; set; }
    public string? FormaDivulgacao { get; set; }

    public string? AssinadoNome { get; set; }
    public string? AssinadoContentType { get; set; }
    public byte[]? AssinadoConteudo { get; set; }
}
