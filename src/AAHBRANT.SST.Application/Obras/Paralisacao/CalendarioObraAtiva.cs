using AAHBRANT.SST.Application.Common;
using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.Obras.Paralisacao;

// Períodos de paralisação de uma obra (puro, sem banco). Intervalos [Inicio, Retorno) — Retorno exclusivo;
// null = aberto.
public sealed class PeriodosParalisacao
{
    public static readonly PeriodosParalisacao Vazio = new(Array.Empty<(DateTime, DateTime?)>());

    private readonly List<(DateTime Inicio, DateTime? Retorno)> _periodos;

    public PeriodosParalisacao(IEnumerable<(DateTime Inicio, DateTime? Retorno)> periodos) =>
        _periodos = periodos.Select(p => (p.Inicio.Date, p.Retorno?.Date)).OrderBy(p => p.Item1).ToList();

    public IReadOnlyList<(DateTime Inicio, DateTime? Retorno)> Itens => _periodos;

    public bool Contem(DateTime dia)
    {
        var d = dia.Date;
        return _periodos.Any(p => p.Inicio <= d && (p.Retorno == null || d < p.Retorno.Value));
    }

    public int DiasParalisados(DateTime de, DateTime ateInclusivo)
    {
        var total = 0;
        for (var d = de.Date; d <= ateInclusivo.Date; d = d.AddDays(1))
            if (Contem(d)) total++;
        return total;
    }

    public int DiasAtivos(DateTime de, DateTime ateInclusivo) =>
        ateInclusivo.Date < de.Date ? 0 : (int)(ateInclusivo.Date - de.Date).TotalDays + 1 - DiasParalisados(de, ateInclusivo);

    // Estende um vencimento pelos dias parados entre "desde" e o vencimento. Os dias acrescentados podem cair
    // num novo período parado, por isso repete até estabilizar. Período aberto: não empurra (fim desconhecido).
    public DateTime EmpurrarVencimento(DateTime desde, DateTime vencimento)
    {
        var inicio = desde.Date;
        var venc = vencimento.Date;
        if (_periodos.Count == 0 || venc < inicio) return vencimento;
        // Período aberto (sem retorno) que começa até o vencimento: fim desconhecido, não empurra.
        // Enquanto a obra estiver parada o motor já pula o item; ao retomar, o período fecha e o cálculo vale.
        if (_periodos.Any(p => p.Retorno == null && p.Inicio <= venc)) return vencimento;
        var extra = 0;
        for (var i = 0; i < 50; i++)
        {
            var novo = venc.AddDays(extra);
            var parados = DiasParalisados(inicio, novo);
            if (parados == extra) break;
            extra = parados;
        }
        return vencimento.AddDays(extra);
    }
}

public interface ICalendarioObraAtiva
{
    Task<HashSet<Guid>> ObrasParalisadasEmAsync(DateTime dia, CancellationToken ct);
    Task<bool> EstaParalisadaAsync(Guid obraId, DateTime dia, CancellationToken ct);
    Task<Dictionary<Guid, PeriodosParalisacao>> PeriodosAsync(IEnumerable<Guid>? obraIds, CancellationToken ct);
}

// Calendário da obra ativa (20/12/2026): diz em que dias cada obra esteve paralisada. Roda também no Worker,
// por isso ignora o filtro de escopo (só considera períodos ativos).
public class CalendarioObraAtiva : ICalendarioObraAtiva
{
    private readonly IAppDbContext _db;
    public CalendarioObraAtiva(IAppDbContext db) => _db = db;

    public Task<HashSet<Guid>> ObrasParalisadasEmAsync(DateTime dia, CancellationToken ct) => ObrasParalisadasEmAsync(_db, dia, ct);

    public async Task<bool> EstaParalisadaAsync(Guid obraId, DateTime dia, CancellationToken ct) =>
        (await ObrasParalisadasEmAsync(_db, dia, ct)).Contains(obraId);

    public Task<Dictionary<Guid, PeriodosParalisacao>> PeriodosAsync(IEnumerable<Guid>? obraIds, CancellationToken ct) =>
        PeriodosAsync(_db, obraIds, ct);

    public static async Task<HashSet<Guid>> ObrasParalisadasEmAsync(IAppDbContext db, DateTime dia, CancellationToken ct)
    {
        var d = dia.Date;
        return (await db.ParalisacoesObra.IgnoreQueryFilters().AsNoTracking()
            .Where(p => p.Ativo && p.DataInicio <= d && (p.DataRetorno == null || d < p.DataRetorno))
            .Select(p => p.ObraId).ToListAsync(ct)).ToHashSet();
    }

    public static async Task<Dictionary<Guid, PeriodosParalisacao>> PeriodosAsync(IAppDbContext db, IEnumerable<Guid>? obraIds, CancellationToken ct)
    {
        var q = db.ParalisacoesObra.IgnoreQueryFilters().AsNoTracking().Where(p => p.Ativo);
        if (obraIds is not null)
        {
            var ids = obraIds.Distinct().ToList();
            q = q.Where(p => ids.Contains(p.ObraId));
        }
        var linhas = await q.Select(p => new { p.ObraId, p.DataInicio, p.DataRetorno }).ToListAsync(ct);
        return linhas.GroupBy(l => l.ObraId)
            .ToDictionary(g => g.Key, g => new PeriodosParalisacao(g.Select(l => (l.DataInicio, l.DataRetorno))));
    }

    // Motivo da paralisação em cada dia parado do intervalo (inclusive), para telas e PDFs por dia (DDS semanal).
    public static async Task<Dictionary<DateTime, MotivoParalisacaoObra>> MotivosPorDiaAsync(
        IAppDbContext db, Guid obraId, DateTime de, DateTime ateInclusivo, CancellationToken ct)
    {
        var ini = de.Date;
        var fim = ateInclusivo.Date;
        var periodos = await db.ParalisacoesObra.IgnoreQueryFilters().AsNoTracking()
            .Where(p => p.Ativo && p.ObraId == obraId && p.DataInicio <= fim && (p.DataRetorno == null || p.DataRetorno > ini))
            .ToListAsync(ct);
        var resultado = new Dictionary<DateTime, MotivoParalisacaoObra>();
        for (var d = ini; d <= fim; d = d.AddDays(1))
            if (periodos.FirstOrDefault(p => p.ContemDia(d)) is { } p)
                resultado[d] = p.Motivo;
        return resultado;
    }

    // Status que a obra deve ter hoje, dado o período aberto (em curso ou agendado). Concluída/Encerrada não mudam.
    public static StatusObra StatusEsperado(StatusObra atual, ParalisacaoObra? aberta, DateTime hoje)
    {
        if (atual is StatusObra.Concluida or StatusObra.Encerrada) return atual;
        var emCurso = aberta is not null && aberta.ContemDia(hoje);
        if (emCurso) return StatusObra.Paralisada;
        if (atual == StatusObra.Paralisada)
            return aberta?.StatusAnterior is StatusObra.Planejada ? StatusObra.Planejada : StatusObra.EmAndamento;
        return atual;
    }
}
