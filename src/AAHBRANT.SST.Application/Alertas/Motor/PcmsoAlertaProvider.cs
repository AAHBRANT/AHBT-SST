using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Domain.Enums;
using AAHBRANT.SST.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.Alertas.Motor;

// Validade do PCMSO (pedido do usuário, 16/10/2026: "PGR e PCMSO também"). Mesmo desenho do
// PgrAlertaProvider: um item por documento com Validade preenchida. Rascunho ainda não vale como
// programa da obra, e Obsoleto/Cancelado já foi substituído — nenhum dos três gera alerta.
public class PcmsoAlertaProvider : IAlertaOrigemProvider
{
    public const string EntidadeOrigem = "PcmsoValidade";
    public const string EntidadeOrigemRevisaoPgr = "PcmsoRevisaoPgr";

    private readonly IAppDbContext _db;

    public TipoModuloAlerta Modulo => TipoModuloAlerta.Pcmso;

    public PcmsoAlertaProvider(IAppDbContext db) => _db = db;

    public async Task<List<AlertaOrigemItem>> ObterItensAsync(CancellationToken ct = default)
    {
        var pcmsos = await _db.PcmsoDetalhes
            .Where(p => p.Validade != null)
            .Where(p => p.Status != StatusPcmsoDocumento.Rascunho
                && p.Status != StatusPcmsoDocumento.Obsoleto
                && p.Status != StatusPcmsoDocumento.Cancelado)
            .Select(p => new { p.Id, p.Nome, p.Validade, p.ObraId })
            .ToListAsync(ct);

        var itens = pcmsos.Select(p => new AlertaOrigemItem
        {
            EntidadeOrigemTipo = EntidadeOrigem,
            EntidadeOrigemId = p.Id,
            DataVencimento = p.Validade!.Value,
            TipoAlertaVencendo = TipoAlerta.PcmsoVencendo,
            TipoAlertaVencido = TipoAlerta.PcmsoVencido,
            Titulo = $"PCMSO '{p.Nome}' — validade {p.Validade.Value:dd/MM/yyyy}",
            ObraId = p.ObraId,
        }).ToList();

        // Revisão do PGR com mudança que entra no PCMSO e PCMSO ainda não revisado (30/11/2026). Só para obra com PCMSO em
        // vigor ou em aprovação; vale como vencido desde a revisão do PGR, até a pendência fechar.
        var obrasComPcmso = await _db.PcmsoDetalhes
            .Where(p => p.ObraId != null && (p.Status == StatusPcmsoDocumento.Vigente || p.Status == StatusPcmsoDocumento.EmAprovacao))
            .Select(p => new { ObraId = p.ObraId!.Value, p.Nome }).ToListAsync(ct);
        var idsObras = obrasComPcmso.Select(o => o.ObraId).Distinct().ToList();
        var pendentes = await _db.ImpactosPcmsoRevisaoPgr
            .Where(i => i.Situacao == SituacaoImpactoPcmso.Pendente && idsObras.Contains(i.ObraId))
            .Select(i => new { i.Id, i.ObraId, i.DataRevisaoPgrUtc, i.QuantidadeMudancas }).ToListAsync(ct);
        itens.AddRange(pendentes.Select(i => new AlertaOrigemItem
        {
            EntidadeOrigemTipo = EntidadeOrigemRevisaoPgr,
            EntidadeOrigemId = i.Id,
            DataVencimento = i.DataRevisaoPgrUtc.Date,
            TipoAlertaVencendo = TipoAlerta.PcmsoRevisaoPendente,
            TipoAlertaVencido = TipoAlerta.PcmsoRevisaoPendente,
            Titulo = $"PCMSO '{obrasComPcmso.First(o => o.ObraId == i.ObraId).Nome}' — revisão pendente: o PGR mudou {i.QuantidadeMudancas} item(ns) em {i.DataRevisaoPgrUtc.AddHours(-3):dd/MM/yyyy}",
            ObraId = i.ObraId,
        }));
        return itens;
    }
}
