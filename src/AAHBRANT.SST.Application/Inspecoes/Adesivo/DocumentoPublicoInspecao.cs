using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Application.Inspecoes.Queries;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.Inspecoes.Adesivo;

// Documento da inspeção aberto pelo QR, sem login: com as fotos e sem a assinatura (decisão do usuário em 23/12/2026;
// LGPD a validar). É montado na hora; o PDF assinado guardado nunca sai por aqui. Só existe para inspeção já assinada.
// O acesso é decidido pelo UID da tag (128 bits aleatórios) via ResolverEquipamentoPublicoQuery: tag
// Desativada/Perdida ou objeto excluído não abre nada.
public static class DocumentoPublicoInspecao
{
    public static IQueryable<DocumentoAssinatura> Consulta(IAppDbContext db, Guid inspecaoId)
        => db.DocumentosAssinatura.IgnoreQueryFilters()
            .Where(d => d.Ativo
                && d.EntidadeTipo == nameof(Inspecao)
                && d.EntidadeId == inspecaoId
                && d.Status == StatusDocumentoAssinatura.Finalizado
                && d.PdfConteudo != null);
}

public record ObterDocumentoEquipamentoPublicoQuery(string Uid, string? ProtocoloAdesivo) : IRequest<DocumentoEquipamentoPublico?>;

public record DocumentoEquipamentoPublico(byte[] Conteudo, string NomeArquivo);

public class ObterDocumentoEquipamentoPublicoQueryHandler : IRequestHandler<ObterDocumentoEquipamentoPublicoQuery, DocumentoEquipamentoPublico?>
{
    private readonly IMediator _mediator;
    private readonly IAppDbContext _db;
    private readonly ICurrentUserService _usuarioAtual;

    public ObterDocumentoEquipamentoPublicoQueryHandler(IMediator mediator, IAppDbContext db, ICurrentUserService usuarioAtual)
    {
        _mediator = mediator;
        _db = db;
        _usuarioAtual = usuarioAtual;
    }

    public async Task<DocumentoEquipamentoPublico?> Handle(ObterDocumentoEquipamentoPublicoQuery request, CancellationToken ct)
    {
        var equipamento = await _mediator.Send(new ResolverEquipamentoPublicoQuery(request.Uid, request.ProtocoloAdesivo), ct);
        if (equipamento is null || !equipamento.TemDocumento) return null;

        // Requisição anônima tem o escopo de obra zerado. Com o QR validado, o escopo desta requisição é a obra da
        // inspeção, e só ela.
        var obraId = await _db.Inspecoes.IgnoreQueryFilters()
            .Where(i => i.Id == equipamento.InspecaoDocumentoId).Select(i => i.ObraId).FirstAsync(ct);
        _usuarioAtual.DefinirEscopo(temAcessoGlobal: false, new[] { obraId });
        var pdf = await _mediator.Send(new ExportarInspecaoPdfQuery(equipamento.InspecaoDocumentoId, Publico: true), ct);
        if (pdf is not { Length: > 0 }) return null;

        var nome = string.IsNullOrWhiteSpace(equipamento.Protocolo) ? "inspecao" : equipamento.Protocolo;
        return new DocumentoEquipamentoPublico(pdf, $"{nome}.pdf");
    }
}
