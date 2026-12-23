using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Application.Inspecoes.Adesivo;
using AAHBRANT.SST.Application.TagsIdentificacao;
using AAHBRANT.SST.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.Inspecoes.Temas;

public record EtiquetaItem(string UrlQr, string Tema, string Identificacao, string? Setor, string? Local, string Obra, string? Complemento);

// Folha A4 de etiquetas com QR Code.
public interface IEtiquetaItemPdfService
{
    byte[] Gerar(IReadOnlyList<EtiquetaItem> etiquetas);
}

public record GerarEtiquetasItensQuery(Guid TemaInspecaoId, Guid? ObraId, string? Setor, Guid? ItemId) : IRequest<byte[]>;

public class GerarEtiquetasItensQueryHandler : IRequestHandler<GerarEtiquetasItensQuery, byte[]>
{
    private readonly IAppDbContext _db;
    private readonly IEtiquetaItemPdfService _pdf;
    private readonly IQrCodePerfilPublicoService _qr;

    public GerarEtiquetasItensQueryHandler(IAppDbContext db, IEtiquetaItemPdfService pdf, IQrCodePerfilPublicoService qr)
    {
        _db = db;
        _pdf = pdf;
        _qr = qr;
    }

    public async Task<byte[]> Handle(GerarEtiquetasItensQuery request, CancellationToken ct)
    {
        var query = _db.ItensInspecionaveis.AsNoTracking().Where(i => i.TemaInspecaoId == request.TemaInspecaoId);
        if (request.ItemId is { } itemId) query = query.Where(i => i.Id == itemId);
        if (request.ObraId is { } obraId) query = query.Where(i => i.ObraId == obraId);
        if (!string.IsNullOrWhiteSpace(request.Setor)) query = query.Where(i => i.Setor == request.Setor);

        var itens = await query.OrderBy(i => i.Setor).ThenBy(i => i.Local).ThenBy(i => i.Identificacao)
            .Select(i => new { i.Id, Tema = i.TemaInspecao!.Nome, i.Identificacao, i.Setor, i.Local, Obra = i.Obra!.Nome, i.TipoExtintor, i.Capacidade })
            .Take(501).ToListAsync(ct);
        if (itens.Count == 0) throw new InvalidOperationException("Nenhum item cadastrado para gerar etiqueta.");
        if (itens.Count > 500) throw new InvalidOperationException("São mais de 500 etiquetas. Escolha a obra ou o setor e gere em partes.");

        // Mesmo QR do selo da inspeção: abre a página pública do item.
        var uids = await TagQrDoObjeto.GarantirAsync(_db, TipoEntidadeVinculada.ItemInspecionavel, itens.Select(i => i.Id).ToList(), ct);
        return _pdf.Gerar(itens.Select(i => new EtiquetaItem(_qr.MontarUrl(uids[i.Id]), i.Tema, i.Identificacao, i.Setor, i.Local, i.Obra,
            string.Join(" ", new[] { i.TipoExtintor, i.Capacidade }.Where(x => !string.IsNullOrWhiteSpace(x))))).ToList());
    }
}
