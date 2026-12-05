namespace AAHBRANT.SST.Application.IntegracaoGsupri;

// Obras (centros de custo) do G-NESIS aguardando decisão da administração. Decisao: Pendente | Ativada | NaoEhObra.
public record ObraGNesisDto(Guid Id, string Codigo, string Nome, string? NomeCompleto, string StatusGNesis,
    string? Local, string Decisao, bool DecisaoAutomatica, Guid? ObraId, string? ObraCodigo,
    DateTime? DecididaEmUtc, bool PareceAdministrativa, bool ArquivadaNoGNesis);

public interface IObrasGNesisService
{
    Task<IReadOnlyList<ObraGNesisDto>> ListarAsync(string? decisao, CancellationToken ct);
    Task<ObraGNesisDto> AtivarAsync(Guid id, CancellationToken ct);
    Task<ObraGNesisDto> MarcarNaoEhObraAsync(Guid id, CancellationToken ct);
    Task<ObraGNesisDto> DesfazerAsync(Guid id, CancellationToken ct);
}
