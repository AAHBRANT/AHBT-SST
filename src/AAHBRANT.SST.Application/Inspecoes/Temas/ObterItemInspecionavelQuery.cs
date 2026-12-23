using AAHBRANT.SST.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.Inspecoes.Temas;

// Para onde o QR Code da etiqueta leva: a tela abre o tema, na obra do item, já no item lido.
public record ObterItemInspecionavelQuery(Guid Id) : IRequest<ItemDoQrDto?>;

public record ItemDoQrDto(Guid Id, Guid TemaInspecaoId, Guid ObraId, string Rotulo);

public class ObterItemInspecionavelQueryHandler : IRequestHandler<ObterItemInspecionavelQuery, ItemDoQrDto?>
{
    private readonly IAppDbContext _db;
    public ObterItemInspecionavelQueryHandler(IAppDbContext db) => _db = db;

    public async Task<ItemDoQrDto?> Handle(ObterItemInspecionavelQuery request, CancellationToken ct)
    {
        var i = await _db.ItensInspecionaveis.AsNoTracking().FirstOrDefaultAsync(x => x.Id == request.Id, ct);
        return i is null ? null : new ItemDoQrDto(i.Id, i.TemaInspecaoId, i.ObraId, LocalItem.Rotulo(i.Identificacao, i.Setor, i.Local));
    }
}
