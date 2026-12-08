using AAHBRANT.SST.Domain.Enums;

namespace AAHBRANT.SST.Application.Trabalhadores;

public class TrabalhadorDto
{
    public Guid Id { get; set; }
    public Guid ObraId { get; set; }
    public Guid? SetorId { get; set; }
    public Guid? EquipeId { get; set; }
    public Guid FuncaoId { get; set; }
    public string Nome { get; set; } = string.Empty;
    public string? Matricula { get; set; }
    public string Cpf { get; set; } = string.Empty;
    public TipoVinculo Vinculo { get; set; }
    public DateTime DataAdmissao { get; set; }
    public DateTime? DataDemissao { get; set; }
    public string? Turno { get; set; }
    // CBO do colaborador vindo do G-RH (08/12/2026); vazio = usar o da função.
    public string? CboCodigo { get; set; }
    public bool TemFoto { get; set; }
    public bool TemBiometria { get; set; }
}
