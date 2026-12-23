using AAHBRANT.SST.Application.Common;
using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Application.ExigenciasCliente;
using AAHBRANT.SST.Domain.Enums;
using AAHBRANT.SST.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.Alertas.Motor;

// Prazos das exigências da InterCement: validade de documento, envio mensal até o dia 25 e defesa em 5 dias
// úteis. Item já cumprido, ou de obra que desligou a opção, segue na lista como Substituido para o motor
// encerrar o alerta que estiver aberto.
public class ExigenciaClienteAlertaProvider(IAppDbContext db) : IAlertaOrigemProvider
{
    public TipoModuloAlerta Modulo => TipoModuloAlerta.ExigenciaCliente;

    public async Task<List<AlertaOrigemItem>> ObterItensAsync(CancellationToken ct = default)
    {
        var obras = await db.Obras.Where(o => o.ExigenciasInterCementDesde != null)
            .Select(o => new { o.Id, o.Nome, Desde = o.ExigenciasInterCementDesde!.Value, o.DataTerminoReal }).ToListAsync(ct);
        var ativas = obras.ToDictionary(o => o.Id);
        var itens = new List<AlertaOrigemItem>();

        var documentos = await db.DocumentosExigenciaCliente.Where(d => d.DataValidade != null)
            .Select(d => new { d.Id, d.ObraId, d.Titulo, Validade = d.DataValidade!.Value }).ToListAsync(ct);
        foreach (var d in documentos)
            itens.Add(Item("DocumentoExigenciaCliente", d.Id, d.ObraId, d.Validade,
                $"{d.Titulo} — validade {d.Validade:dd/MM/yyyy}", "Renove o documento e envie ao BancoDoc.", !ativas.ContainsKey(d.ObraId)));

        var hoje = FusoBrasilia.Hoje();
        var gravadas = (await db.CompetenciasExigenciaCliente.AsNoTracking().ToListAsync(ct)).ToLookup(c => c.ObraId);
        foreach (var o in obras)
            foreach (var c in CompetenciasExigencia.Montar(o.Desde, o.DataTerminoReal, hoje, gravadas[o.Id]))
                itens.Add(Item("CompetenciaExigenciaCliente", CompetenciasExigencia.IdAlerta(o.Id, c.Ano, c.Mes), o.Id, c.Prazo,
                    $"Envio mensal ao BancoDoc {c.Mes:00}/{c.Ano} — {o.Nome}",
                    "Prazo do dia 5 ao dia 25. O atraso gera multa de 0,5% ao dia, até 10% do valor mensal do contrato.", !c.Pendente));

        var desvios = await db.DesviosExigenciaCliente.Where(d => d.Origem == OrigemDesvioCliente.Notificacao && d.DataNotificacao != null)
            .Select(d => new { d.Id, d.ObraId, d.Codigo, Notificacao = d.DataNotificacao!.Value, d.DataDefesa, d.Resultado }).ToListAsync(ct);
        foreach (var d in desvios)
            itens.Add(Item("DesvioExigenciaCliente", d.Id, d.ObraId, RegrasDesvioCliente.PrazoDefesa(d.Notificacao),
                $"Defesa do desvio {d.Codigo} da InterCement", "Envie a defesa por escrito e registre a data no desvio. Confira feriados no prazo.",
                d.DataDefesa is not null || d.Resultado != ResultadoDesvioCliente.EmAnalise || !ativas.ContainsKey(d.ObraId)));
        return itens;
    }

    private static AlertaOrigemItem Item(string tipo, Guid id, Guid obraId, DateTime vencimento, string titulo, string descricao, bool encerrado) => new()
    {
        EntidadeOrigemTipo = tipo, EntidadeOrigemId = id, ObraId = obraId, DataVencimento = vencimento,
        TipoAlertaVencendo = TipoAlerta.ExigenciaClienteVencendo, TipoAlertaVencido = TipoAlerta.ExigenciaClienteVencida,
        Titulo = titulo, Descricao = descricao, Substituido = encerrado,
    };
}
