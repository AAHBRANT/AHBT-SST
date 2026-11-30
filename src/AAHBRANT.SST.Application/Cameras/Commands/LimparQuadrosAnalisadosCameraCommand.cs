using AAHBRANT.SST.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.Cameras.Commands;

// Tarefa periódica do Worker (de hora em hora): apaga os registros de quadro do agente (QuadroAnalisadoCamera) iniciados há mais
// de 48 h, concluídos ou não. Passado esse prazo o agente não reenvia mais o quadro. Devolve quantos apagou.
public record LimparQuadrosAnalisadosCameraCommand : IRequest<int>;

public class LimparQuadrosAnalisadosCameraCommandHandler : IRequestHandler<LimparQuadrosAnalisadosCameraCommand, int>
{
    public static readonly TimeSpan Retencao = TimeSpan.FromHours(48);

    private readonly IAppDbContext _db;
    private readonly TimeProvider _relogio;

    public LimparQuadrosAnalisadosCameraCommandHandler(IAppDbContext db, TimeProvider relogio)
    {
        _db = db;
        _relogio = relogio;
    }

    public Task<int> Handle(LimparQuadrosAnalisadosCameraCommand request, CancellationToken ct)
    {
        var limite = _relogio.GetUtcNow().UtcDateTime - Retencao;
        // Exclusão física direta no banco (sem carregar as linhas). Sem filtro de obra: rotina do sistema, sem usuário.
        return _db.QuadrosAnalisadosCamera.IgnoreQueryFilters()
            .Where(q => q.IniciadoEmUtc < limite)
            .ExecuteDeleteAsync(ct);
    }
}
