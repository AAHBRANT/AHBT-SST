using System.Text.Json;
using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Domain.Enums;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.Acidentes.Commands;

// "Revisar registro" (09/12/2026, mockup aprovado): corrige a redação da descrição e da conclusão da
// ocorrência ANTES da assinatura. Regra do usuário: depois de assinado, nunca. Cada revisão grava o texto
// anterior, o novo e o motivo na trilha de auditoria (cadeia de hash), para o texto antigo não sumir.
// Data, hora, local e envolvidos não entram aqui de propósito.
public record RevisarRegistroAcidenteCommand(Guid Id, string Descricao, string? ConclusaoInvestigacao, string Motivo) : IRequest;

public class RevisarRegistroAcidenteCommandValidator : AbstractValidator<RevisarRegistroAcidenteCommand>
{
    public RevisarRegistroAcidenteCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Descricao).NotEmpty().MaximumLength(2000);
        RuleFor(x => x.ConclusaoInvestigacao).MaximumLength(4000);
        RuleFor(x => x.Motivo).NotEmpty().WithMessage("Informe o motivo da revisão.").MinimumLength(10).MaximumLength(500);
    }
}

public class RevisarRegistroAcidenteCommandHandler : IRequestHandler<RevisarRegistroAcidenteCommand>
{
    public const string AcaoAuditoria = "Acidente.Revisado";

    private readonly IAppDbContext _db;
    private readonly IAuditoriaService _auditoria;
    private readonly ICurrentUserService _usuario;

    public RevisarRegistroAcidenteCommandHandler(IAppDbContext db, IAuditoriaService auditoria, ICurrentUserService usuario)
    {
        _db = db;
        _auditoria = auditoria;
        _usuario = usuario;
    }

    public async Task Handle(RevisarRegistroAcidenteCommand request, CancellationToken ct)
    {
        var acidente = await _db.Acidentes.FirstOrDefaultAsync(a => a.Id == request.Id, ct)
            ?? throw new KeyNotFoundException($"Ocorrência {request.Id} não encontrada.");

        if (await AssinaturaOcorrencia.EstaAssinadaAsync(_db, acidente.Id, ct))
            throw new InvalidOperationException(
                "A ocorrência já foi assinada e não pode mais ser revisada. Documentos novos entram como anexo.");

        var descricao = request.Descricao.Trim();
        var conclusao = string.IsNullOrWhiteSpace(request.ConclusaoInvestigacao) ? null : request.ConclusaoInvestigacao.Trim();
        if (descricao == acidente.Descricao && conclusao == acidente.ConclusaoInvestigacao)
            throw new InvalidOperationException("Nenhum texto foi alterado.");

        var antes = new { acidente.Descricao, acidente.ConclusaoInvestigacao };
        acidente.Descricao = descricao;
        acidente.ConclusaoInvestigacao = conclusao;

        await _auditoria.RegistrarAsync(AcaoAuditoria, "Acidente", acidente.Id, _usuario.UsuarioId, null,
            new { Motivo = request.Motivo.Trim(), Antes = antes, Depois = new { Descricao = descricao, ConclusaoInvestigacao = conclusao } }, ct);

        await _db.SaveChangesAsync(ct);
    }
}

// Ocorrência assinada = documento de assinatura não cancelado já finalizado ou com alguma assinatura.
// Documento cancelado não conta (caso Ponte Rio Cuiá, 09/12/2026).
public static class AssinaturaOcorrencia
{
    public static Task<bool> EstaAssinadaAsync(IAppDbContext db, Guid acidenteId, CancellationToken ct) =>
        db.DocumentosAssinatura.IgnoreQueryFilters()
            .Where(d => d.EntidadeTipo == "Acidente" && d.EntidadeId == acidenteId && d.Status != StatusDocumentoAssinatura.Cancelado)
            .AnyAsync(d => d.Status == StatusDocumentoAssinatura.Finalizado
                || db.DocumentoSignatarios.Any(s => s.DocumentoAssinaturaId == d.Id), ct);
}

public record RevisaoRegistroAcidenteDto(DateTime Quando, string Acao, string? Usuario, string? Motivo,
    string? DescricaoAntes, string? DescricaoDepois, string? ConclusaoAntes, string? ConclusaoDepois,
    string? Arquivo = null);

// Histórico do registro: assinaturas, finalização, cancelamento e revisões, em ordem.
public record ListarHistoricoRegistroAcidenteQuery(Guid Id) : IRequest<List<RevisaoRegistroAcidenteDto>>;

public class ListarHistoricoRegistroAcidenteQueryHandler : IRequestHandler<ListarHistoricoRegistroAcidenteQuery, List<RevisaoRegistroAcidenteDto>>
{
    private readonly IAppDbContext _db;
    public ListarHistoricoRegistroAcidenteQueryHandler(IAppDbContext db) => _db = db;

    public async Task<List<RevisaoRegistroAcidenteDto>> Handle(ListarHistoricoRegistroAcidenteQuery request, CancellationToken ct)
    {
        var linhas = await (from t in _db.TrilhaAuditoria
                            where t.EntidadeTipo == "Acidente" && t.EntidadeId == request.Id
                            join u in _db.Usuarios on t.UsuarioId equals u.Id into us
                            from u in us.DefaultIfEmpty()
                            orderby t.Timestamp
                            select new { t.Timestamp, t.Acao, Usuario = u != null ? u.Nome : null, t.DadosDepoisJson })
            .ToListAsync(ct);

        return linhas.Select(l =>
        {
            string? motivo = null, arquivo = null, dAntes = null, dDepois = null, cAntes = null, cDepois = null;
            if (!string.IsNullOrWhiteSpace(l.DadosDepoisJson))
            {
                try
                {
                    using var doc = JsonDocument.Parse(l.DadosDepoisJson);
                    var raiz = doc.RootElement;
                    motivo = Texto(raiz, "Motivo");
                    arquivo = Texto(raiz, "Arquivo");
                    if (raiz.TryGetProperty("Antes", out var a)) { dAntes = Texto(a, "Descricao"); cAntes = Texto(a, "ConclusaoInvestigacao"); }
                    if (raiz.TryGetProperty("Depois", out var d)) { dDepois = Texto(d, "Descricao"); cDepois = Texto(d, "ConclusaoInvestigacao"); }
                }
                catch (JsonException) { }
            }
            return new RevisaoRegistroAcidenteDto(DateTime.SpecifyKind(l.Timestamp, DateTimeKind.Utc), l.Acao, l.Usuario, motivo, dAntes, dDepois, cAntes, cDepois, arquivo);
        }).ToList();
    }

    private static string? Texto(JsonElement e, string nome) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(nome, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
}
