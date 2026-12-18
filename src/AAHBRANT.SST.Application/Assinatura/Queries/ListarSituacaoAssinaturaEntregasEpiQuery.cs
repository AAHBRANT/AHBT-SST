using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Domain.Enums;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.Assinatura.Queries;

// Situação das duas assinaturas de cada entrega de EPI da lista (14/12, pedido do usuário): a tela mostra
// "Falta técnico" / "Falta funcionário" lado a lado e o selo "Assinado" quando as duas existem. Mesma regra do
// AssinaturaEntregaEpiLoteDialog: técnico (entregador) = assinatura do responsável (facial/digital com papel ResponsavelSst,
// ou a sessão logada antiga — ver AssinaturaDoResponsavel); funcionário (recebedor) = qualquer outra. Uma consulta só para a lista inteira.
public record ListarSituacaoAssinaturaEntregasEpiQuery(List<Guid> Ids) : IRequest<List<SituacaoAssinaturaEntregaEpiDto>>;

public record AssinanteResumoDto(string Nome, DateTime AssinadoEm);

public record SituacaoAssinaturaEntregaEpiDto(Guid EntregaId, AssinanteResumoDto? Tecnico, AssinanteResumoDto? Funcionario);

public class ListarSituacaoAssinaturaEntregasEpiQueryValidator : AbstractValidator<ListarSituacaoAssinaturaEntregasEpiQuery>
{
    public ListarSituacaoAssinaturaEntregasEpiQueryValidator()
    {
        RuleFor(x => x.Ids).NotNull().Must(ids => ids.Count <= 1000).WithMessage("Informe no máximo 1000 registros.");
    }
}

public class ListarSituacaoAssinaturaEntregasEpiQueryHandler
    : IRequestHandler<ListarSituacaoAssinaturaEntregasEpiQuery, List<SituacaoAssinaturaEntregaEpiDto>>
{
    private readonly IAppDbContext _db;

    public ListarSituacaoAssinaturaEntregasEpiQueryHandler(IAppDbContext db) => _db = db;

    public async Task<List<SituacaoAssinaturaEntregaEpiDto>> Handle(ListarSituacaoAssinaturaEntregasEpiQuery request, CancellationToken ct)
    {
        var pedidos = request.Ids.Distinct().ToList();
        if (pedidos.Count == 0) return new List<SituacaoAssinaturaEntregaEpiDto>();

        // Só entregas que o chamador enxerga (filtros de escopo/obra normais): os nomes dos assinantes não
        // vazam para quem mandar ids de outra obra.
        var ids = await _db.EntregasEpi.Where(e => pedidos.Contains(e.Id)).Select(e => e.Id).ToListAsync(ct);
        if (ids.Count == 0) return new List<SituacaoAssinaturaEntregaEpiDto>();

        // Sem join com Trabalhador aqui: trabalhador desligado/excluído (soft delete) não pode esconder a
        // assinatura. Os nomes vêm depois, ignorando os filtros.
        var assinaturas = await _db.DocumentoSignatarios.IgnoreQueryFilters()
            .Join(_db.DocumentosAssinatura.IgnoreQueryFilters()
                    .Where(d => d.EntidadeTipo == "EntregaEpi" && ids.Contains(d.EntidadeId)),
                s => s.DocumentoAssinaturaId, d => d.Id,
                (s, d) => new { d.EntidadeId, s.TrabalhadorId, s.MetodoAutenticacao, s.Papel, s.AssinadoEm })
            .ToListAsync(ct);

        var trabalhadorIds = assinaturas.Select(a => a.TrabalhadorId).Distinct().ToList();
        var nomes = await _db.Trabalhadores.IgnoreQueryFilters()
            .Where(t => trabalhadorIds.Contains(t.Id))
            .Select(t => new { t.Id, t.Nome })
            .ToDictionaryAsync(t => t.Id, t => t.Nome, ct);

        AssinanteResumoDto? Resumo(Guid entregaId, bool tecnico)
        {
            var a = assinaturas
                .Where(x => x.EntidadeId == entregaId
                    && AssinaturaDoResponsavel.Eh(x.MetodoAutenticacao, x.Papel) == tecnico)
                .OrderBy(x => x.AssinadoEm)
                .FirstOrDefault();
            return a is null ? null : new AssinanteResumoDto(nomes.GetValueOrDefault(a.TrabalhadorId) ?? "—", a.AssinadoEm);
        }

        return ids.Select(id => new SituacaoAssinaturaEntregaEpiDto(id, Resumo(id, true), Resumo(id, false))).ToList();
    }
}
