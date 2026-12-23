using AAHBRANT.SST.Application.Alojamentos.Commands;
using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Application.Inspecoes.Temas;
using AAHBRANT.SST.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.Inspecoes.Adesivo;

// Pelo QR Code do item, só o Técnico de Segurança da obra inspeciona (decisão do usuário, 23/12/2026). Os demais só
// consultam; dentro do sistema continua valendo a permissão inspecao:criar.
public static class InspecaoPeloQr
{
    public static async Task<Guid?> ItemQuePodeInspecionarAsync(IAppDbContext db, string uid, string? azureAdObjectId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(azureAdObjectId)) return null;
        var itemId = await db.TagsIdentificacao
            .Where(t => t.Uid == uid && t.Status != StatusTag.Desativada && t.Status != StatusTag.Perdida
                && t.EntidadeVinculadaTipo == TipoEntidadeVinculada.ItemInspecionavel)
            .Select(t => t.EntidadeVinculadaId).FirstOrDefaultAsync(ct);
        if (itemId is null) return null;
        var obraId = await db.ItensInspecionaveis.Where(i => i.Id == itemId).Select(i => (Guid?)i.ObraId).FirstOrDefaultAsync(ct);
        if (obraId is null) return null;

        // Vínculo sem obra vale para todas.
        var tecnico = await db.Usuarios
            .Where(u => u.AzureAdObjectId == azureAdObjectId && u.Status == StatusUsuario.Ativo)
            .SelectMany(u => u.PerfisPorObra)
            .AnyAsync(v => v.Ativo && v.PerfilAcesso!.Tipo == TipoPerfilAcesso.TecnicoSeguranca && (v.ObraId == null || v.ObraId == obraId), ct);
        return tecnico ? itemId : null;
    }
}

public record PodeInspecionarPeloQrQuery(string Uid, string? AzureAdObjectId) : IRequest<bool>;

public class PodeInspecionarPeloQrQueryHandler : IRequestHandler<PodeInspecionarPeloQrQuery, bool>
{
    private readonly IAppDbContext _db;
    public PodeInspecionarPeloQrQueryHandler(IAppDbContext db) => _db = db;

    public async Task<bool> Handle(PodeInspecionarPeloQrQuery request, CancellationToken ct)
        => await InspecaoPeloQr.ItemQuePodeInspecionarAsync(_db, request.Uid, request.AzureAdObjectId, ct) is not null;
}

// Nulo = quem pediu não é técnico da obra do item (ou o QR não é de um item).
public record IniciarInspecaoPeloQrCommand(string Uid, string? AzureAdObjectId) : IRequest<InspecaoAtualDto?>;

public class IniciarInspecaoPeloQrCommandHandler : IRequestHandler<IniciarInspecaoPeloQrCommand, InspecaoAtualDto?>
{
    private readonly IAppDbContext _db;
    private readonly IMediator _mediator;

    public IniciarInspecaoPeloQrCommandHandler(IAppDbContext db, IMediator mediator)
    {
        _db = db;
        _mediator = mediator;
    }

    public async Task<InspecaoAtualDto?> Handle(IniciarInspecaoPeloQrCommand request, CancellationToken ct)
        => await InspecaoPeloQr.ItemQuePodeInspecionarAsync(_db, request.Uid, request.AzureAdObjectId, ct) is { } itemId
            ? await _mediator.Send(new ObterOuCriarInspecaoItemCommand(itemId, request.AzureAdObjectId), ct)
            : null;
}
