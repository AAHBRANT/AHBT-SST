using AAHBRANT.SST.Domain.Common;
using AAHBRANT.SST.Domain.Enums;

namespace AAHBRANT.SST.Domain.Entidades;

// Período em que a obra ficou (ou vai ficar) paralisada (20/12/2026). Guarda o histórico: as médias de
// um mês descontam só os dias parados, mesmo depois da retomada.
// Dia D parado se DataInicio <= D && (DataRetorno == null || D < DataRetorno). DataRetorno é exclusivo
// (primeiro dia trabalhado de novo); null = período ainda aberto.
public class ParalisacaoObra : AuditableEntity
{
    public Guid ObraId { get; set; }

    public DateTime DataInicio { get; set; }
    // Exclusivo, como DataRetorno. Só uma previsão; com RetomarAutomaticamente o Worker retoma nesse dia.
    public DateTime? DataRetornoPrevista { get; set; }
    public bool RetomarAutomaticamente { get; set; }
    public DateTime? DataRetorno { get; set; }

    public MotivoParalisacaoObra Motivo { get; set; }
    public string? Observacao { get; set; }

    // Status a que a obra volta ao retomar.
    public StatusObra StatusAnterior { get; set; } = StatusObra.EmAndamento;

    public string? RegistradaPorNome { get; set; }
    public string? RetomadaPorNome { get; set; }
    public DateTime? RetomadaEmUtc { get; set; }
    public bool RetomadaAutomaticamente { get; set; }

    public bool ContemDia(DateTime dia) =>
        DataInicio.Date <= dia.Date && (DataRetorno == null || dia.Date < DataRetorno.Value.Date);
}
