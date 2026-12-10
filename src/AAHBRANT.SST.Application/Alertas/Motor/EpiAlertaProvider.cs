using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Domain.Enums;
using AAHBRANT.SST.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.Alertas.Motor;

public class EpiAlertaProvider : IAlertaOrigemProvider
{
    private readonly IAppDbContext _db;

    public TipoModuloAlerta Modulo => TipoModuloAlerta.Epi;

    public EpiAlertaProvider(IAppDbContext db) => _db = db;

    public async Task<List<AlertaOrigemItem>> ObterItensAsync(CancellationToken ct = default)
    {
        // Só entregas com DataValidade preenchida e ainda não devolvidas entram no motor — uma
        // entrega já devolvida (DataDevolucao preenchida) não precisa mais de alerta de vencimento.
        // AsNoTracking + projeção: antes o Include(Trabalhador) carregava a entidade inteira (com FotoConteudo) de todos.
        // A navegação na projeção mantém o mesmo INNER JOIN filtrado do Include, então o conjunto de itens não muda.
        var entregas = await _db.EntregasEpi.AsNoTracking()
            .Where(e => e.DataValidade != null && e.DataDevolucao == null)
            .Select(e => new
            {
                e.Id, e.TrabalhadorId, e.DataValidade,
                CatalogoNome = e.CatalogoEpi!.Nome,
                TrabalhadorNome = e.Trabalhador!.Nome, TrabalhadorObraId = e.Trabalhador.ObraId,
            })
            .ToListAsync(ct);

        return entregas.Select(entrega => new AlertaOrigemItem
        {
            EntidadeOrigemTipo = "EntregaEpi",
            EntidadeOrigemId = entrega.Id,
            DataVencimento = entrega.DataValidade!.Value,
            TipoAlertaVencendo = TipoAlerta.EpiValidadeProxima,
            TipoAlertaVencido = TipoAlerta.EpiVencido,
            Titulo = $"{entrega.CatalogoNome ?? "EPI"} de {entrega.TrabalhadorNome ?? "trabalhador"} — validade {entrega.DataValidade:dd/MM/yyyy}",
            TrabalhadorId = entrega.TrabalhadorId,
            ObraId = entrega.TrabalhadorObraId,
        }).ToList();
    }
}
