using AAHBRANT.SST.Application.Obras.Paralisacao;
using AAHBRANT.SST.Domain.Enums;

namespace AAHBRANT.SST.Application.Obras;

public class ObraDto
{
    public Guid Id { get; set; }
    public string Codigo { get; set; } = string.Empty;
    public string Nome { get; set; } = string.Empty;
    public string? Cliente { get; set; }
    public StatusObra Status { get; set; }
    public DateTime? DataInicio { get; set; }
    public DateTime? DataPrevisaoTermino { get; set; }
    public DateTime? DataTerminoReal { get; set; }
    public string? Endereco { get; set; }
    public string? Cidade { get; set; }
    public string? Uf { get; set; }
    public string? Cep { get; set; }
    public string? Cnpj { get; set; }
    public string? Cnae { get; set; }
    public int? GrauRisco { get; set; }
    public string? Cno { get; set; }
    public bool TemLogo { get; set; }

    // Flags de MetodoAutenticacaoObra: quais métodos de assinatura eletrônica a obra aceita.
    public MetodoAutenticacaoObra MetodosAssinatura { get; set; }

    // Nulo = a obra não segue as exigências de SSMA da InterCement.
    public DateTime? ExigenciasInterCementDesde { get; set; }

    // Paralisação (20/12/2026): período aberto (em curso ou agendado) e todos os períodos ativos, para a UI
    // descontar os dias parados das médias.
    public ParalisacaoObraDto? ParalisacaoAtual { get; set; }
    public List<PeriodoParalisacaoDto> PeriodosParalisacao { get; set; } = new();
}
