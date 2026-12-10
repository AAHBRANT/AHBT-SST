using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Domain.Enums;
using AAHBRANT.SST.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.Alertas.Motor;

public class TreinamentoAlertaProvider : IAlertaOrigemProvider
{
    private readonly IAppDbContext _db;

    public TipoModuloAlerta Modulo => TipoModuloAlerta.Treinamento;

    public TreinamentoAlertaProvider(IAppDbContext db) => _db = db;

    public async Task<List<AlertaOrigemItem>> ObterItensAsync(CancellationToken ct = default)
    {
        // AsNoTracking + projeção: antes o Include(Trabalhador) carregava a entidade inteira (com FotoConteudo) de todos.
        // A navegação na projeção mantém o mesmo INNER JOIN filtrado do Include, então o conjunto de itens não muda.
        var treinamentos = await _db.Treinamentos.AsNoTracking()
            .Select(t => new
            {
                t.Id, t.TrabalhadorId, t.CursoTreinamentoId, t.DataValidade, t.DataRealizacao,
                CursoNome = t.CursoTreinamento!.Nome,
                TrabalhadorNome = t.Trabalhador!.Nome, TrabalhadorObraId = t.Trabalhador.ObraId,
            })
            .ToListAsync(ct);

        // O treinamento vigente de cada trabalhador em cada curso é o de validade mais distante; os
        // anteriores foram renovados e não podem manter alerta de vencido aberto.
        var vigentePorCurso = treinamentos
            .GroupBy(t => (t.TrabalhadorId, t.CursoTreinamentoId))
            .ToDictionary(g => g.Key, g => g.OrderByDescending(t => t.DataValidade).ThenByDescending(t => t.DataRealizacao).First().Id);

        return treinamentos.Select(t => new AlertaOrigemItem
        {
            Substituido = vigentePorCurso[(t.TrabalhadorId, t.CursoTreinamentoId)] != t.Id,
            EntidadeOrigemTipo = "Treinamento",
            EntidadeOrigemId = t.Id,
            DataVencimento = t.DataValidade,
            TipoAlertaVencendo = TipoAlerta.TreinamentoVencendo,
            TipoAlertaVencido = TipoAlerta.TreinamentoVencido,
            Titulo = $"{t.CursoNome ?? "Treinamento"} de {t.TrabalhadorNome ?? "trabalhador"} — validade {t.DataValidade:dd/MM/yyyy}",
            TrabalhadorId = t.TrabalhadorId,
            ObraId = t.TrabalhadorObraId,
        }).ToList();
    }
}
