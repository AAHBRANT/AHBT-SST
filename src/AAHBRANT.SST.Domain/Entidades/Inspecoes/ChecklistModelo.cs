using AAHBRANT.SST.Domain.Common;
using AAHBRANT.SST.Domain.Enums;

namespace AAHBRANT.SST.Domain.Entidades;

// Checklist parametrizável (§24): "diferentes versões do checklist" é requisito literal —
// nova versão gera uma nova linha (ChecklistModeloAnteriorId aponta para a versão anterior),
// nunca sobrescreve a versão existente. Somente uma versão por família fica com Ativo=true.
public class ChecklistModelo : AuditableEntity
{
    public string Nome { get; set; } = string.Empty;
    public TipoInspecao TipoInspecao { get; set; }

    // Só preenchido quando TipoInspecao = Veiculo: cada tipo de veículo tem o seu checklist.
    public TipoVeiculo? TipoVeiculo { get; set; }

    // Só preenchido quando TipoInspecao = Tema: cada tema criado pelo usuário tem o seu checklist.
    public Guid? TemaInspecaoId { get; set; }
    public TemaInspecao? TemaInspecao { get; set; }
    public int Versao { get; set; } = 1;

    // Modelo adaptado do formulário da InterCement (23/12/2026): vale no lugar do geral só nas obras que seguem
    // as exigências dela. O geral continua existindo para as demais.
    public bool InterCement { get; set; }

    // Formulário que a InterCement cita e não enviou (23/12/2026): o tema existe, mas o checklist é montado e aprovado
    // pela equipe no sistema. Enquanto aguarda, nenhuma inspeção usa este modelo.
    public bool AguardandoAprovacao { get; set; }
    public Guid? AprovadoPorUsuarioId { get; set; }
    public DateTime? AprovadoEm { get; set; }

    public Guid? ChecklistModeloAnteriorId { get; set; }
    public ChecklistModelo? ChecklistModeloAnterior { get; set; }

    public ICollection<ChecklistModeloItem> Itens { get; set; } = new List<ChecklistModeloItem>();
}

// Item do template (§24): conjunto possível de campos por item é conforme/não conforme/não
// aplicável/observação/fotografia/responsável/prazo/evidência — as 3 flags abaixo controlam
// quais desses campos este item específico exige ao ser respondido (nem todo item exige todos).
public class ChecklistModeloItem : AuditableEntity
{
    public Guid ChecklistModeloId { get; set; }
    public ChecklistModelo? ChecklistModelo { get; set; }

    public int Ordem { get; set; }
    public string Descricao { get; set; } = string.Empty;

    // Agrupamento visual opcional (ex.: "Dormitórios", "Instalações sanitárias" no checklist de
    // Alojamento) — texto livre para não travar checklists futuros a um vocabulário fechado.
    // Null preserva o comportamento anterior: lista plana sem seções.
    public string? Secao { get; set; }

    public bool ExigeFotografia { get; set; }
    public bool ExigeResponsavel { get; set; }
    public bool ExigePrazo { get; set; }
}
