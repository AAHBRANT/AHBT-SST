using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Domain.Enums;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.EstoquesEpi.Minimo;

// Regra única do prazo de reposição: obra com prazo calculado pelo G-NESIS usa o dela; as demais
// usam o padrão definido pelo Administrador (15 dias enquanto ninguém mudar).
public static class PrazoReposicaoEpi
{
    public const int MinimoDias = 1;
    public const int MaximoDias = 120;

    public static async Task<int> PadraoAsync(IAppDbContext db, CancellationToken ct)
        => await db.ConfiguracoesEstoqueEpi.Select(c => (int?)c.PrazoReposicaoPadraoDias).FirstOrDefaultAsync(ct)
           ?? ConfiguracaoEstoqueEpi.PrazoPadraoInicialDias;

    public static int Efetivo(int prazoDaObra, DateTime? calculadoEmUtc, int padrao)
        => calculadoEmUtc != null && prazoDaObra > 0 ? prazoDaObra : padrao;

    public static async Task<int> DaObraAsync(IAppDbContext db, Guid obraId, CancellationToken ct)
    {
        var obra = await db.Obras.Where(o => o.Id == obraId)
            .Select(o => new { o.PrazoReposicaoEpiDias, o.PrazoReposicaoEpiCalculadoEmUtc }).FirstOrDefaultAsync(ct)
            ?? throw new KeyNotFoundException("Obra não encontrada.");
        return Efetivo(obra.PrazoReposicaoEpiDias, obra.PrazoReposicaoEpiCalculadoEmUtc, await PadraoAsync(db, ct));
    }
}

public record PrazoReposicaoObraDto(Guid ObraId, string ObraNome, int Dias, bool Calculado, int PedidosMedidos, DateTime? CalculadoEmUtc);
public record PrazoReposicaoConfiguracaoDto(int PadraoDias, DateTime? AlteradoEmUtc, string? AlteradoPor,
    IReadOnlyList<PrazoReposicaoObraDto> Obras);

public record ObterPrazoReposicaoConfiguracaoQuery : IRequest<PrazoReposicaoConfiguracaoDto>;

public class ObterPrazoReposicaoConfiguracaoQueryHandler(IAppDbContext db)
    : IRequestHandler<ObterPrazoReposicaoConfiguracaoQuery, PrazoReposicaoConfiguracaoDto>
{
    public async Task<PrazoReposicaoConfiguracaoDto> Handle(ObterPrazoReposicaoConfiguracaoQuery request, CancellationToken ct)
    {
        var config = await db.ConfiguracoesEstoqueEpi
            .Select(c => new { c.PrazoReposicaoPadraoDias, Em = c.UpdatedAtUtc ?? c.CreatedAtUtc, Por = c.UpdatedBy ?? c.CreatedBy })
            .FirstOrDefaultAsync(ct);
        var padrao = config?.PrazoReposicaoPadraoDias ?? ConfiguracaoEstoqueEpi.PrazoPadraoInicialDias;
        string? alteradoPor = null;
        if (config?.Por is Guid usuarioId)
            alteradoPor = await db.Usuarios.IgnoreQueryFilters().Where(u => u.Id == usuarioId).Select(u => u.Nome).FirstOrDefaultAsync(ct);

        var obras = await db.Obras
            .Where(o => o.Status != StatusObra.Concluida && o.Status != StatusObra.Encerrada)
            .Select(o => new { o.Id, o.Nome, o.PrazoReposicaoEpiDias, o.PrazoReposicaoEpiCalculadoEmUtc, o.PrazoReposicaoEpiAmostras })
            .ToListAsync(ct);
        var linhas = obras
            .Select(o => new PrazoReposicaoObraDto(o.Id, o.Nome,
                PrazoReposicaoEpi.Efetivo(o.PrazoReposicaoEpiDias, o.PrazoReposicaoEpiCalculadoEmUtc, padrao),
                o.PrazoReposicaoEpiCalculadoEmUtc != null, o.PrazoReposicaoEpiAmostras, o.PrazoReposicaoEpiCalculadoEmUtc))
            .OrderByDescending(o => o.Calculado).ThenBy(o => o.ObraNome)
            .ToList();
        return new PrazoReposicaoConfiguracaoDto(padrao, config == null ? null : config.Em, alteradoPor, linhas);
    }
}

public record DefinirPrazoReposicaoPadraoCommand(int Dias) : IRequest;

public class DefinirPrazoReposicaoPadraoCommandValidator : AbstractValidator<DefinirPrazoReposicaoPadraoCommand>
{
    public DefinirPrazoReposicaoPadraoCommandValidator()
    {
        RuleFor(x => x.Dias).InclusiveBetween(PrazoReposicaoEpi.MinimoDias, PrazoReposicaoEpi.MaximoDias)
            .WithMessage($"O prazo padrão deve ficar entre {PrazoReposicaoEpi.MinimoDias} e {PrazoReposicaoEpi.MaximoDias} dias.");
    }
}

// Grava o padrão e o copia para as obras sem prazo calculado, para que telas que leem a obra
// direto também vejam o valor novo. Obra com prazo calculado não é tocada.
public class DefinirPrazoReposicaoPadraoCommandHandler(IAppDbContext db) : IRequestHandler<DefinirPrazoReposicaoPadraoCommand>
{
    public async Task Handle(DefinirPrazoReposicaoPadraoCommand request, CancellationToken ct)
    {
        var config = await db.ConfiguracoesEstoqueEpi.FirstOrDefaultAsync(ct);
        if (config == null)
        {
            config = new ConfiguracaoEstoqueEpi();
            db.ConfiguracoesEstoqueEpi.Add(config);
        }
        config.PrazoReposicaoPadraoDias = request.Dias;

        var semCalculo = await db.Obras.Where(o => o.PrazoReposicaoEpiCalculadoEmUtc == null).ToListAsync(ct);
        foreach (var obra in semCalculo) obra.PrazoReposicaoEpiDias = request.Dias;

        await db.SaveChangesAsync(ct);
    }
}
