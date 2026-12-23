using AAHBRANT.SST.Domain.Enums;

namespace AAHBRANT.SST.Application.ChecklistModelos;

public class ChecklistModeloDto
{
    public Guid Id { get; set; }
    public string Nome { get; set; } = string.Empty;
    public TipoInspecao TipoInspecao { get; set; }
    public TipoVeiculo? TipoVeiculo { get; set; }
    // Só nos checklists de temas criados pelo usuário (TipoInspecao = Tema).
    public Guid? TemaInspecaoId { get; set; }
    public int Versao { get; set; }
    public Guid? ChecklistModeloAnteriorId { get; set; }
    public int QuantidadeItens { get; set; }
    public bool InterCement { get; set; }
    public bool AguardandoAprovacao { get; set; }
    public DateTime? AprovadoEm { get; set; }
    public string? AprovadoPorNome { get; set; }
}

public class ChecklistModeloItemDto
{
    public Guid Id { get; set; }
    public Guid ChecklistModeloId { get; set; }
    public int Ordem { get; set; }
    public string Descricao { get; set; } = string.Empty;
    public string? Secao { get; set; }
    public bool ExigeFotografia { get; set; }
    public bool ExigeResponsavel { get; set; }
    public bool ExigePrazo { get; set; }
}

// Composição por query, não por tabela nova — mesmo princípio já usado em PermissaoTrabalhoDetalheDto.
public class ChecklistModeloDetalheDto
{
    public ChecklistModeloDto ChecklistModelo { get; set; } = null!;
    public List<ChecklistModeloItemDto> Itens { get; set; } = new();
}
