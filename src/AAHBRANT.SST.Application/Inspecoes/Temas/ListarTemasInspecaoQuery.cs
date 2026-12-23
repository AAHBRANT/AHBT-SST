using AAHBRANT.SST.Application.Common;
using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.Inspecoes.Temas;

// Um card por tema na tela de Inspeções. TotalItens respeita o escopo de obra do usuário (filtro
// global de ItemInspecionavel); ChecklistModeloId é o checklist vigente do tema.
public record TemaInspecaoResumoDto(
    Guid Id,
    string Nome,
    int TotalItens,
    int ItensComInspecaoEmAndamento,
    int TotalInspecoes,
    Guid? ChecklistModeloId,
    int TotalItensChecklist,
    int? PeriodicidadeDiasPadrao = null,
    // Ponto de prazo no card (25/11/2026): itens com inspeção periódica vencendo em até 7 dias e
    // itens que já passaram da data. Sem periodicidade, o item não entra em nenhum dos dois.
    int ItensVencendo = 0,
    int ItensForaDoPrazo = 0,
    // O checklist que vale na obra escolhida é o da InterCement (23/12/2026).
    bool ModeloInterCement = false,
    // Ainda não há checklist aprovado: dá para cadastrar itens, mas não para inspecionar.
    bool AguardandoAprovacao = false,
    // Item deste tema tem os campos de extintor (cilindro, tipo, validades).
    bool ControlaExtintor = false);

// Com ObraId, o checklist mostrado é o que vale nela. Sem ObraId, mostra o geral; o tema exclusivo da InterCement só
// aparece se o usuário enxerga alguma obra que segue as exigências dela.
public record ListarTemasInspecaoQuery(Guid? ObraId = null) : IRequest<List<TemaInspecaoResumoDto>>;

public class ListarTemasInspecaoQueryHandler : IRequestHandler<ListarTemasInspecaoQuery, List<TemaInspecaoResumoDto>>
{
    private readonly IAppDbContext _db;
    public ListarTemasInspecaoQueryHandler(IAppDbContext db) => _db = db;

    public async Task<List<TemaInspecaoResumoDto>> Handle(ListarTemasInspecaoQuery request, CancellationToken ct)
    {
        var temInterCement = await _db.Obras.AnyAsync(
            o => o.ExigenciasInterCementDesde != null && (request.ObraId == null || o.Id == request.ObraId), ct);
        var temas = await _db.TemasInspecao.AsNoTracking().Where(t => temInterCement || !t.SomenteInterCement).OrderBy(t => t.Nome).Select(t => new { t.Id, t.Nome, t.PeriodicidadeDiasPadrao, t.SomenteInterCement }).ToListAsync(ct);
        var itens = await _db.ItensInspecionaveis.AsNoTracking()
            .Select(i => new { i.Id, i.TemaInspecaoId, i.PeriodicidadeInspecaoDias, i.CreatedAtUtc })
            .ToListAsync(ct);
        var inspecoes = await _db.Inspecoes.AsNoTracking()
            .Where(i => i.ItemInspecionavelId != null)
            .Select(i => new { ItemId = i.ItemInspecionavelId!.Value, i.Status, i.Data })
            .ToListAsync(ct);
        var hoje = FusoBrasilia.Hoje();
        // Próxima inspeção de cada item: mesma regra da lista de itens (ListarItensInspecionaveisQuery).
        var proximaPorItem = itens.ToDictionary(
            i => i.Id,
            i => PeriodicidadeInspecao.ProximaEm(
                i.PeriodicidadeInspecaoDias,
                inspecoes.Where(x => x.ItemId == i.Id && x.Status == StatusInspecao.Concluida).Select(x => (DateTime?)x.Data).Max(),
                i.CreatedAtUtc));
        var checklists = await _db.ChecklistModelos.AsNoTracking()
            .Where(c => c.TipoInspecao == TipoInspecao.Tema && c.TemaInspecaoId != null)
            .Select(c => new { c.Id, TemaId = c.TemaInspecaoId!.Value, c.Versao, c.InterCement, c.AguardandoAprovacao, Itens = c.Itens.Count(i => i.Ativo) })
            .ToListAsync(ct);

        return temas.Select(t =>
        {
            var idsDoTema = itens.Where(i => i.TemaInspecaoId == t.Id).Select(i => i.Id).ToHashSet();
            var doTema = inspecoes.Where(i => idsDoTema.Contains(i.ItemId)).ToList();
            var usaInterCement = t.SomenteInterCement || (temInterCement && request.ObraId is not null);
            var vigente = checklists.Where(c => c.TemaId == t.Id && (usaInterCement || !c.InterCement))
                .OrderBy(c => c.AguardandoAprovacao).ThenByDescending(c => c.InterCement).ThenByDescending(c => c.Versao).FirstOrDefault();
            return new TemaInspecaoResumoDto(
                t.Id, t.Nome, idsDoTema.Count,
                doTema.Where(i => i.Status == StatusInspecao.EmAndamento).Select(i => i.ItemId).Distinct().Count(),
                doTema.Count,
                vigente?.Id, vigente?.Itens ?? 0, t.PeriodicidadeDiasPadrao,
                ItensVencendo: idsDoTema.Count(id => proximaPorItem[id] is { } p && p.Date >= hoje && p.Date <= hoje.AddDays(7)),
                ItensForaDoPrazo: idsDoTema.Count(id => proximaPorItem[id] is { } p && p.Date < hoje),
                ModeloInterCement: vigente?.InterCement ?? false,
                AguardandoAprovacao: vigente?.AguardandoAprovacao ?? false,
                ControlaExtintor: TemaExtintor.Eh(t.Nome));
        }).ToList();
    }
}
