using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.Acidentes.Queries;

public record ListarAcidentesQuery(TipoOcorrencia? Tipo, StatusAcidente? Status, Guid? ObraId)
    : IRequest<List<AcidenteDto>>;

public class ListarAcidentesQueryHandler : IRequestHandler<ListarAcidentesQuery, List<AcidenteDto>>
{
    private readonly IAppDbContext _db;

    public ListarAcidentesQueryHandler(IAppDbContext db) => _db = db;

    public async Task<List<AcidenteDto>> Handle(ListarAcidentesQuery request, CancellationToken ct)
    {
        var query = _db.Acidentes.AsNoTracking().AsQueryable();

        // Registro de ocorrência (fora da obra) só aparece na aba própria, pedido com tipo=8. Sem filtro de
        // tipo ele fica de fora: assim nenhum painel, contador de dias sem acidente ou indicador o conta.
        if (request.Tipo.HasValue)
            query = query.Where(a => a.Tipo == request.Tipo.Value);
        else
            query = query.Where(a => a.Tipo != TipoOcorrencia.RegistroOcorrencia);

        if (request.Status.HasValue)
            query = query.Where(a => a.Status == request.Status.Value);

        if (request.ObraId.HasValue)
            query = query.Where(a => a.ObraId == request.ObraId.Value);

        var lista = await query
            .Include(a => a.Obra)
            .Include(a => a.Trabalhador)
            .Include(a => a.Atividade)
            .OrderByDescending(a => a.Data)
            .Select(a => new AcidenteDto
            {
                Id = a.Id,
                Tipo = a.Tipo,
                ObraId = a.ObraId,
                ObraNome = a.Obra != null ? a.Obra.Nome : null,
                TrabalhadorId = a.TrabalhadorId,
                TrabalhadorNome = a.Trabalhador != null ? a.Trabalhador.Nome : null,
                AtividadeId = a.AtividadeId,
                AtividadeNome = a.Atividade != null ? a.Atividade.Nome : null,
                Local = a.Local,
                Data = a.Data,
                Hora = a.Hora,
                Descricao = a.Descricao,
                Lesao = a.Lesao,
                Consequencia = a.Consequencia,
                Atendimento = a.Atendimento,
                HouveAfastamento = a.HouveAfastamento,
                DiasAfastamento = a.DiasAfastamento,
                NumeroCat = a.NumeroCat,
                Gravidade = a.Gravidade,
                DiasDebitados = a.DiasDebitados,
                MetodologiaInvestigacao = a.MetodologiaInvestigacao,
                Causas = a.Causas,
                Status = a.Status,
                DataConclusaoInvestigacao = a.DataConclusaoInvestigacao,
                ConclusaoInvestigacao = a.ConclusaoInvestigacao,
                LaudoObservacao = a.LaudoObservacao,
                AguardandoLaudoDesde = a.AguardandoLaudoDesde,
            })
            .ToListAsync(ct);

        var envolvidos = await AcidenteEnvolvidosSync.CarregarAsync(_db, lista.Select(a => a.Id).ToList(), ct);
        var ids = lista.Select(a => a.Id).ToList();
        var testemunhas = await AcidenteEnvolvidosSync.CarregarTestemunhasAsync(_db, ids, ct);
        var pessoasExternas = await AcidentePessoasExternasSync.CarregarAsync(_db, ids, ct);
        var criadoEm = await _db.Acidentes.Where(a => ids.Contains(a.Id))
            .Select(a => new { a.Id, a.CreatedAtUtc }).ToDictionaryAsync(a => a.Id, a => a.CreatedAtUtc, ct);
        foreach (var a in lista)
        {
            a.ExigeTresFotos = criadoEm.TryGetValue(a.Id, out var c)
                && Commands.AvancarStatusAcidenteCommandHandler.ExigeTresFotos(a.Tipo, c);
            a.Envolvidos = envolvidos.GetValueOrDefault(a.Id) ?? new();
            a.Testemunhas = testemunhas.GetValueOrDefault(a.Id) ?? new();
            a.PessoasExternas = pessoasExternas.GetValueOrDefault(a.Id) ?? new();
        }
        await PrazoCatAcidente.PreencherAsync(_db, lista, ct);
        return lista;
    }
}
