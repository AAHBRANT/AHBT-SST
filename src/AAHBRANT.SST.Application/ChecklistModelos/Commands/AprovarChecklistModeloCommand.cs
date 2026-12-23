using AAHBRANT.SST.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.ChecklistModelos.Commands;

// Libera para uso o checklist que estava aguardando aprovação (23/12/2026). Depois disso, mudar gera nova versão.
public record AprovarChecklistModeloCommand(Guid Id) : IRequest;

public class AprovarChecklistModeloCommandHandler : IRequestHandler<AprovarChecklistModeloCommand>
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUserService _usuario;

    public AprovarChecklistModeloCommandHandler(IAppDbContext db, ICurrentUserService usuario)
    {
        _db = db;
        _usuario = usuario;
    }

    public async Task Handle(AprovarChecklistModeloCommand request, CancellationToken ct)
    {
        var checklist = await _db.ChecklistModelos.Include(c => c.Itens).FirstOrDefaultAsync(c => c.Id == request.Id, ct)
            ?? throw new KeyNotFoundException($"Checklist {request.Id} não encontrado.");
        if (!checklist.AguardandoAprovacao)
            throw new InvalidOperationException("Este checklist já está aprovado.");
        if (!checklist.Itens.Any(i => i.Ativo))
            throw new InvalidOperationException("Adicione ao menos um item antes de aprovar o checklist.");

        checklist.AguardandoAprovacao = false;
        checklist.AprovadoPorUsuarioId = _usuario.UsuarioId;
        checklist.AprovadoEm = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
    }
}
