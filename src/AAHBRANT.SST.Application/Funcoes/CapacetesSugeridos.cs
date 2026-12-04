using AAHBRANT.SST.Application.CatalogosEpi;
using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Application.Funcoes.Commands;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.Funcoes;

// Capacete sugerido para cada função da obra (pedido do usuário, 03/12/2026): a cor da função (a gravada na tela de
// Funções ou, na falta dela, a do padrão AAHBRANT pelo nome) aponta para o item "Capacete <cor>" do catálogo da obra.
// O técnico ou engenheiro de segurança aprova ou recusa. Aprovar vincula o item à função na matriz de EPI da obra.
// Status: "pendente" (ainda não decidido) ou "recusado". Quem já está na matriz não aparece.
public record CapaceteSugeridoDto(
    Guid FuncaoId,
    string FuncaoNome,
    CorCapacete Cor,
    Guid CatalogoEpiId,
    string EpiNome,
    bool TemFoto,
    string Status);

public record ListarCapacetesSugeridosQuery(Guid ObraId) : IRequest<List<CapaceteSugeridoDto>>;

public class ListarCapacetesSugeridosQueryHandler : IRequestHandler<ListarCapacetesSugeridosQuery, List<CapaceteSugeridoDto>>
{
    private readonly IAppDbContext _db;
    public ListarCapacetesSugeridosQueryHandler(IAppDbContext db) => _db = db;

    public async Task<List<CapaceteSugeridoDto>> Handle(ListarCapacetesSugeridosQuery request, CancellationToken ct)
    {
        var itens = await CapacetesDaObra(_db, request.ObraId, ct);
        if (itens.Count == 0) return new List<CapaceteSugeridoDto>();

        var funcoes = await _db.Funcoes.AsNoTracking().OrderBy(f => f.Nome)
            .Select(f => new { f.Id, f.Nome, f.CorCapacete }).ToListAsync(ct);
        var naMatriz = (await _db.MatrizEpiFuncoes.ParaObra(request.ObraId)
                .Select(m => new { m.FuncaoId, m.CatalogoEpiId }).ToListAsync(ct))
            .Select(m => (m.FuncaoId, m.CatalogoEpiId)).ToHashSet();
        var recusados = (await _db.VinculosCapaceteFuncao
                .Where(v => v.ObraId == request.ObraId && v.Decisao == DecisaoVinculoCapacete.Recusado)
                .Select(v => new { v.FuncaoId, v.CatalogoEpiId }).ToListAsync(ct))
            .Select(v => (v.FuncaoId, v.CatalogoEpiId)).ToHashSet();

        var resultado = new List<CapaceteSugeridoDto>();
        foreach (var f in funcoes)
        {
            var cor = f.CorCapacete != CorCapacete.SemPadrao ? f.CorCapacete : SugestaoCorCapacete.Sugerir(f.Nome);
            if (!itens.TryGetValue(cor, out var item)) continue;
            if (naMatriz.Contains((f.Id, item.Id))) continue;
            var status = recusados.Contains((f.Id, item.Id)) ? "recusado" : "pendente";
            resultado.Add(new CapaceteSugeridoDto(f.Id, f.Nome, cor, item.Id, item.Nome, item.FotoConteudo != null, status));
        }
        return resultado;
    }

    // Um item de catálogo por cor: o da própria obra vale antes do antigo compartilhado (ObraId nulo).
    internal static async Task<Dictionary<CorCapacete, CatalogoEpi>> CapacetesDaObra(IAppDbContext db, Guid obraId, CancellationToken ct)
    {
        var candidatos = await db.CatalogoEpis.AsNoTracking()
            .Where(e => (e.ObraId == obraId || e.ObraId == null) && EF.Functions.Like(e.Nome, "%capacete%"))
            .ToListAsync(ct);
        return candidatos
            .Select(e => (Item: e, Cor: CapacetePadrao.CorDoNome(e.Nome)))
            .Where(x => x.Cor is not null)
            .GroupBy(x => x.Cor!.Value)
            .ToDictionary(
                g => g.Key,
                g => g.OrderBy(x => x.Item.ObraId == obraId ? 0 : 1).ThenBy(x => x.Item.Nome).First().Item);
    }
}

public record AprovarCapaceteFuncaoCommand(Guid ObraId, Guid FuncaoId, Guid CatalogoEpiId) : IRequest;
public record RecusarCapaceteFuncaoCommand(Guid ObraId, Guid FuncaoId, Guid CatalogoEpiId) : IRequest;

public class AprovarCapaceteFuncaoCommandHandler : IRequestHandler<AprovarCapaceteFuncaoCommand>
{
    private readonly IAppDbContext _db;
    private readonly IMediator _mediator;
    public AprovarCapaceteFuncaoCommandHandler(IAppDbContext db, IMediator mediator) { _db = db; _mediator = mediator; }

    public async Task Handle(AprovarCapaceteFuncaoCommand request, CancellationToken ct)
    {
        await CapacetesSugeridosDecisao.ValidarAsync(_db, request.ObraId, request.FuncaoId, request.CatalogoEpiId, ct);

        // Mantém o que a função já tem na matriz da obra (ParaObra cai na matriz antiga enquanto a obra não tem a sua) e soma o capacete.
        var ids = await _db.MatrizEpiFuncoes.ParaObra(request.ObraId)
            .Where(m => m.FuncaoId == request.FuncaoId).Select(m => m.CatalogoEpiId).ToListAsync(ct);
        if (!ids.Contains(request.CatalogoEpiId)) ids.Add(request.CatalogoEpiId);
        await _mediator.Send(new DefinirMatrizEpiFuncaoCommand(request.FuncaoId, ids, request.ObraId), ct);

        await CapacetesSugeridosDecisao.GravarAsync(_db, request.ObraId, request.FuncaoId, request.CatalogoEpiId, DecisaoVinculoCapacete.Aprovado, ct);
    }
}

public class RecusarCapaceteFuncaoCommandHandler : IRequestHandler<RecusarCapaceteFuncaoCommand>
{
    private readonly IAppDbContext _db;
    public RecusarCapaceteFuncaoCommandHandler(IAppDbContext db) => _db = db;

    public async Task Handle(RecusarCapaceteFuncaoCommand request, CancellationToken ct)
    {
        await CapacetesSugeridosDecisao.ValidarAsync(_db, request.ObraId, request.FuncaoId, request.CatalogoEpiId, ct);
        await CapacetesSugeridosDecisao.GravarAsync(_db, request.ObraId, request.FuncaoId, request.CatalogoEpiId, DecisaoVinculoCapacete.Recusado, ct);
    }
}

internal static class CapacetesSugeridosDecisao
{
    // O item precisa ser um capacete com cor do catálogo daquela obra (ou do antigo compartilhado).
    public static async Task ValidarAsync(IAppDbContext db, Guid obraId, Guid funcaoId, Guid catalogoEpiId, CancellationToken ct)
    {
        if (!await db.Obras.AnyAsync(o => o.Id == obraId, ct)) throw new KeyNotFoundException("Obra não encontrada ou sem acesso.");
        if (!await db.Funcoes.AnyAsync(f => f.Id == funcaoId, ct)) throw new KeyNotFoundException($"Função {funcaoId} não encontrada.");
        var item = await db.CatalogoEpis.AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == catalogoEpiId && (e.ObraId == obraId || e.ObraId == null), ct)
            ?? throw new KeyNotFoundException("Item de catálogo não encontrado nesta obra.");
        if (CapacetePadrao.CorDoNome(item.Nome) is null)
            throw new InvalidOperationException("O item escolhido não é um capacete do padrão de cores.");
    }

    public static async Task GravarAsync(IAppDbContext db, Guid obraId, Guid funcaoId, Guid catalogoEpiId, DecisaoVinculoCapacete decisao, CancellationToken ct)
    {
        var existente = await db.VinculosCapaceteFuncao.IgnoreQueryFilters()
            .FirstOrDefaultAsync(v => v.ObraId == obraId && v.FuncaoId == funcaoId && v.CatalogoEpiId == catalogoEpiId, ct);
        if (existente is null)
        {
            db.VinculosCapaceteFuncao.Add(new VinculoCapaceteFuncao
            {
                ObraId = obraId, FuncaoId = funcaoId, CatalogoEpiId = catalogoEpiId,
                Decisao = decisao, DecididoEmUtc = DateTime.UtcNow,
            });
        }
        else
        {
            existente.Ativo = true;
            existente.Decisao = decisao;
            existente.DecididoEmUtc = DateTime.UtcNow;
        }
        await db.SaveChangesAsync(ct);
    }
}
