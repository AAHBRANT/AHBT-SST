using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Domain.Enums;
using AAHBRANT.SST.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.Alertas.Motor;

public class ExtintorAlertaProvider : IAlertaOrigemProvider
{
    private readonly IAppDbContext _db;

    public TipoModuloAlerta Modulo => TipoModuloAlerta.Extintor;

    public ExtintorAlertaProvider(IAppDbContext db) => _db = db;

    public async Task<List<AlertaOrigemItem>> ObterItensAsync(CancellationToken ct = default)
    {
        var ativos = await _db.AtivosSst
            .Include(a => a.Obra)
            .Where(a => a.TipoAtivo == TipoAtivo.Extintor)
            .ToListAsync(ct);

        // Extintor cadastrado em Inspeções (23/12/2026): carga e teste hidrostático vencem separados, cada um com a sua
        // chave de origem, e avisam o responsável do próprio item.
        var itens = await _db.ItensInspecionaveis.AsNoTracking()
            .Where(i => i.ValidadeCarga != null || i.ValidadeTesteHidrostatico != null)
            .Select(i => new { i.Id, i.ObraId, i.Identificacao, i.Setor, i.Local, i.ValidadeCarga, i.ValidadeTesteHidrostatico, i.ResponsavelInspecaoUsuarioId })
            .ToListAsync(ct);
        var validades = itens.SelectMany(i => new[]
            {
                (Item: i, Data: i.ValidadeCarga, Origem: "ExtintorCarga", Nome: "Recarga"),
                (Item: i, Data: i.ValidadeTesteHidrostatico, Origem: "ExtintorTesteHidrostatico", Nome: "Teste hidrostático"),
            })
            .Where(v => v.Data != null)
            .Select(v => new AlertaOrigemItem
            {
                EntidadeOrigemTipo = v.Origem,
                EntidadeOrigemId = v.Item.Id,
                DataVencimento = v.Data!.Value,
                TipoAlertaVencendo = TipoAlerta.ExtintorVencendo,
                TipoAlertaVencido = TipoAlerta.ExtintorVencido,
                Titulo = $"{v.Nome} do extintor {Inspecoes.Temas.LocalItem.Rotulo(v.Item.Identificacao, v.Item.Setor, v.Item.Local)} — validade {v.Data:dd/MM/yyyy}",
                ObraId = v.Item.ObraId,
                DestinatarioUsuarioId = v.Item.ResponsavelInspecaoUsuarioId,
            });

        return ativos.Select(ativo => new AlertaOrigemItem
        {
            EntidadeOrigemTipo = "AtivoSst",
            EntidadeOrigemId = ativo.Id,
            DataVencimento = ativo.DataValidade,
            TipoAlertaVencendo = TipoAlerta.ExtintorVencendo,
            TipoAlertaVencido = TipoAlerta.ExtintorVencido,
            Titulo = $"Extintor {ativo.Identificacao} — {ativo.Descricao} — validade {ativo.DataValidade:dd/MM/yyyy}",
            ObraId = ativo.ObraId,
        }).Concat(validades).ToList();
    }
}
