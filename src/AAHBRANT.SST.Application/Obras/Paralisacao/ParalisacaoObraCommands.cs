using AAHBRANT.SST.Application.Common;
using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Domain.Enums;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.Obras.Paralisacao;

// Paralisar / retomar obra (20/12/2026). Enquanto parada, a obra sai das médias e indicadores (DDS, alertas,
// pop-ups, envios). O histórico de períodos fica guardado para descontar os dias parados depois da retomada.
internal static class RegrasParalisacao
{
    public const int MaxObservacao = 500;

    public static async Task<Obra> ObraAsync(IAppDbContext db, Guid obraId, CancellationToken ct) =>
        await db.Obras.FirstOrDefaultAsync(o => o.Id == obraId, ct)
            ?? throw new KeyNotFoundException("Obra não encontrada.");

    public static async Task<List<ParalisacaoObra>> PeriodosAsync(IAppDbContext db, Guid obraId, CancellationToken ct) =>
        await db.ParalisacoesObra.Where(p => p.ObraId == obraId).ToListAsync(ct);

    public static StatusObra Normalizar(StatusObra s) => s == StatusObra.Planejada ? StatusObra.Planejada : StatusObra.EmAndamento;

    // Acerta o status da obra conforme os períodos (Concluída/Encerrada não mudam).
    public static void Ressincronizar(Obra obra, IEnumerable<ParalisacaoObra> periodos, DateTime hoje)
    {
        if (obra.Status is StatusObra.Concluida or StatusObra.Encerrada) return;
        var ativos = periodos.Where(p => p.Ativo).ToList();
        if (ativos.Any(p => p.ContemDia(hoje)))
        {
            obra.Status = StatusObra.Paralisada;
            return;
        }
        if (obra.Status == StatusObra.Paralisada)
        {
            var ultimo = ativos.Where(p => p.DataInicio.Date <= hoje.Date).OrderByDescending(p => p.DataInicio).FirstOrDefault()
                ?? periodos.OrderByDescending(p => p.DataInicio).FirstOrDefault();
            obra.Status = Normalizar(ultimo?.StatusAnterior ?? StatusObra.EmAndamento);
        }
    }

    // [inicio, retorno) se sobrepõe a outro período ativo? Retorno null = aberto.
    public static bool Sobrepoe(IEnumerable<ParalisacaoObra> outros, DateTime inicio, DateTime? retorno) =>
        outros.Any(o => o.Ativo
            && (retorno == null || o.DataInicio.Date < retorno.Value.Date)
            && (o.DataRetorno == null || inicio.Date < o.DataRetorno.Value.Date));

    public static string? Limpar(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}

// ---------- Paralisar ----------
public record ParalisarObraCommand(
    Guid ObraId,
    MotivoParalisacaoObra Motivo,
    DateTime DataInicio,
    DateTime? DataRetornoPrevista,
    bool RetomarAutomaticamente,
    string? Observacao,
    string? UsuarioNome = null) : IRequest<ParalisacaoObraDto>;

public class ParalisarObraCommandValidator : AbstractValidator<ParalisarObraCommand>
{
    public ParalisarObraCommandValidator()
    {
        RuleFor(x => x.ObraId).NotEmpty();
        RuleFor(x => x.Motivo).IsInEnum().WithMessage("Informe um motivo válido.");
        RuleFor(x => x.Observacao).MaximumLength(RegrasParalisacao.MaxObservacao);
        RuleFor(x => x.Observacao).NotEmpty().When(x => x.Motivo == MotivoParalisacaoObra.Outro)
            .WithMessage("Descreva o motivo na observação.");
        RuleFor(x => x.DataRetornoPrevista).Must((c, r) => r!.Value.Date > c.DataInicio.Date).When(x => x.DataRetornoPrevista.HasValue)
            .WithMessage("O retorno previsto deve ser depois do início.");
        RuleFor(x => x.RetomarAutomaticamente).Equal(false).When(x => !x.DataRetornoPrevista.HasValue)
            .WithMessage("Para retomar automaticamente, informe o retorno previsto.");
        RuleFor(x => x.DataInicio)
            .Must(d => d.Date >= FusoBrasilia.Hoje().AddDays(-90) && d.Date <= FusoBrasilia.Hoje().AddDays(60))
            .WithMessage("O início deve estar entre 90 dias atrás e 60 dias à frente.");
    }
}

public class ParalisarObraCommandHandler : IRequestHandler<ParalisarObraCommand, ParalisacaoObraDto>
{
    private readonly IAppDbContext _db;
    public ParalisarObraCommandHandler(IAppDbContext db) => _db = db;

    public async Task<ParalisacaoObraDto> Handle(ParalisarObraCommand request, CancellationToken ct)
    {
        var hoje = FusoBrasilia.Hoje();
        var obra = await RegrasParalisacao.ObraAsync(_db, request.ObraId, ct);
        if (obra.Status is StatusObra.Concluida or StatusObra.Encerrada)
            throw new InvalidOperationException("Obra concluída ou encerrada não pode ser paralisada.");

        var periodos = await RegrasParalisacao.PeriodosAsync(_db, obra.Id, ct);
        if (periodos.Any(p => p.Ativo && p.DataRetorno == null))
            throw new InvalidOperationException("A obra já tem uma paralisação aberta. Retome ou edite a existente.");
        var inicio = request.DataInicio.Date;
        if (RegrasParalisacao.Sobrepoe(periodos, inicio, null))
            throw new InvalidOperationException("O período informado se sobrepõe a outra paralisação desta obra.");

        var p = new ParalisacaoObra
        {
            ObraId = obra.Id,
            DataInicio = inicio,
            DataRetornoPrevista = request.DataRetornoPrevista?.Date,
            RetomarAutomaticamente = request.RetomarAutomaticamente && request.DataRetornoPrevista.HasValue,
            Motivo = request.Motivo,
            Observacao = RegrasParalisacao.Limpar(request.Observacao),
            StatusAnterior = obra.Status is StatusObra.EmAndamento or StatusObra.Planejada ? obra.Status : StatusObra.EmAndamento,
            RegistradaPorNome = RegrasParalisacao.Limpar(request.UsuarioNome),
        };
        _db.ParalisacoesObra.Add(p);
        if (inicio <= hoje) obra.Status = StatusObra.Paralisada;
        await _db.SaveChangesAsync(ct);
        return ParalisacaoObraMapeamento.ParaDto(p, hoje);
    }
}

// ---------- Retomar ----------
public record RetomarObraCommand(Guid ObraId, DateTime? DataRetorno, string? Observacao, string? UsuarioNome = null)
    : IRequest<ParalisacaoObraDto>;

public class RetomarObraCommandValidator : AbstractValidator<RetomarObraCommand>
{
    public RetomarObraCommandValidator()
    {
        RuleFor(x => x.ObraId).NotEmpty();
        RuleFor(x => x.Observacao).MaximumLength(RegrasParalisacao.MaxObservacao);
        RuleFor(x => x.DataRetorno).Must(d => d!.Value.Date <= FusoBrasilia.Hoje()).When(x => x.DataRetorno.HasValue)
            .WithMessage("O retorno não pode ser no futuro.");
    }
}

public class RetomarObraCommandHandler : IRequestHandler<RetomarObraCommand, ParalisacaoObraDto>
{
    private readonly IAppDbContext _db;
    public RetomarObraCommandHandler(IAppDbContext db) => _db = db;

    public async Task<ParalisacaoObraDto> Handle(RetomarObraCommand request, CancellationToken ct)
    {
        var hoje = FusoBrasilia.Hoje();
        var obra = await RegrasParalisacao.ObraAsync(_db, request.ObraId, ct);
        var periodos = await RegrasParalisacao.PeriodosAsync(_db, obra.Id, ct);
        var aberta = periodos.FirstOrDefault(p => p.Ativo && p.DataRetorno == null)
            ?? throw new InvalidOperationException("A obra não tem paralisação aberta.");

        var retorno = (request.DataRetorno ?? hoje).Date;
        if (aberta.DataInicio.Date > hoje)
        {
            // Paralisação ainda agendada: retomar = cancelar o agendamento.
            retorno = aberta.DataInicio.Date;
        }
        else if (retorno < aberta.DataInicio.Date)
        {
            throw new InvalidOperationException("O retorno não pode ser antes do início da paralisação.");
        }

        aberta.DataRetorno = retorno;
        aberta.RetomadaPorNome = RegrasParalisacao.Limpar(request.UsuarioNome);
        aberta.RetomadaEmUtc = FusoBrasilia.UtcAgora();
        aberta.RetomadaAutomaticamente = false;
        var obs = RegrasParalisacao.Limpar(request.Observacao);
        if (obs is not null)
            aberta.Observacao = Truncar(aberta.Observacao is null ? obs : $"{aberta.Observacao} | Retomada: {obs}");
        // Período de zero dias (retorno no próprio dia do início): não conta, sai do histórico.
        if (retorno == aberta.DataInicio.Date) aberta.Ativo = false;

        RegrasParalisacao.Ressincronizar(obra, periodos, hoje);
        await _db.SaveChangesAsync(ct);
        return ParalisacaoObraMapeamento.ParaDto(aberta, hoje);
    }

    private static string Truncar(string s) => s.Length <= RegrasParalisacao.MaxObservacao ? s : s[..RegrasParalisacao.MaxObservacao];
}

// ---------- Corrigir ----------
public record AtualizarParalisacaoObraCommand(
    Guid ObraId,
    Guid ParalisacaoId,
    MotivoParalisacaoObra Motivo,
    DateTime DataInicio,
    DateTime? DataRetornoPrevista,
    bool RetomarAutomaticamente,
    DateTime? DataRetorno,
    string? Observacao) : IRequest<ParalisacaoObraDto>;

public class AtualizarParalisacaoObraCommandValidator : AbstractValidator<AtualizarParalisacaoObraCommand>
{
    public AtualizarParalisacaoObraCommandValidator()
    {
        RuleFor(x => x.ObraId).NotEmpty();
        RuleFor(x => x.ParalisacaoId).NotEmpty();
        RuleFor(x => x.Motivo).IsInEnum().WithMessage("Informe um motivo válido.");
        RuleFor(x => x.Observacao).MaximumLength(RegrasParalisacao.MaxObservacao);
        RuleFor(x => x.Observacao).NotEmpty().When(x => x.Motivo == MotivoParalisacaoObra.Outro)
            .WithMessage("Descreva o motivo na observação.");
        RuleFor(x => x.DataRetornoPrevista).Must((c, r) => r!.Value.Date > c.DataInicio.Date).When(x => x.DataRetornoPrevista.HasValue)
            .WithMessage("O retorno previsto deve ser depois do início.");
        RuleFor(x => x.RetomarAutomaticamente).Equal(false).When(x => !x.DataRetornoPrevista.HasValue)
            .WithMessage("Para retomar automaticamente, informe o retorno previsto.");
        RuleFor(x => x.DataRetorno).Must((c, r) => r!.Value.Date > c.DataInicio.Date).When(x => x.DataRetorno.HasValue)
            .WithMessage("O retorno deve ser depois do início.");
        RuleFor(x => x.DataRetorno).Must(d => d!.Value.Date <= FusoBrasilia.Hoje()).When(x => x.DataRetorno.HasValue)
            .WithMessage("O retorno não pode ser no futuro.");
        RuleFor(x => x.DataInicio).Must(d => d.Date <= FusoBrasilia.Hoje().AddDays(60))
            .WithMessage("O início pode estar no máximo 60 dias à frente.");
    }
}

public class AtualizarParalisacaoObraCommandHandler : IRequestHandler<AtualizarParalisacaoObraCommand, ParalisacaoObraDto>
{
    private readonly IAppDbContext _db;
    public AtualizarParalisacaoObraCommandHandler(IAppDbContext db) => _db = db;

    public async Task<ParalisacaoObraDto> Handle(AtualizarParalisacaoObraCommand request, CancellationToken ct)
    {
        var hoje = FusoBrasilia.Hoje();
        var obra = await RegrasParalisacao.ObraAsync(_db, request.ObraId, ct);
        var periodos = await RegrasParalisacao.PeriodosAsync(_db, obra.Id, ct);
        var p = periodos.FirstOrDefault(x => x.Id == request.ParalisacaoId)
            ?? throw new KeyNotFoundException("Paralisação não encontrada.");

        var inicio = request.DataInicio.Date;
        var retorno = request.DataRetorno?.Date;
        var outros = periodos.Where(x => x.Id != p.Id).ToList();
        if (retorno is null && outros.Any(x => x.Ativo && x.DataRetorno == null))
            throw new InvalidOperationException("A obra já tem outra paralisação aberta.");
        if (RegrasParalisacao.Sobrepoe(outros, inicio, retorno))
            throw new InvalidOperationException("O período informado se sobrepõe a outra paralisação desta obra.");
        if (retorno is null && obra.Status is StatusObra.Concluida or StatusObra.Encerrada)
            throw new InvalidOperationException("Obra concluída ou encerrada não pode ficar com paralisação aberta.");

        p.Motivo = request.Motivo;
        p.DataInicio = inicio;
        p.DataRetornoPrevista = request.DataRetornoPrevista?.Date;
        p.RetomarAutomaticamente = request.RetomarAutomaticamente && request.DataRetornoPrevista.HasValue;
        p.DataRetorno = retorno;
        p.Observacao = RegrasParalisacao.Limpar(request.Observacao);
        if (retorno is null)
        {
            p.RetomadaPorNome = null;
            p.RetomadaEmUtc = null;
            p.RetomadaAutomaticamente = false;
        }

        RegrasParalisacao.Ressincronizar(obra, periodos, hoje);
        await _db.SaveChangesAsync(ct);
        return ParalisacaoObraMapeamento.ParaDto(p, hoje);
    }
}

// ---------- Excluir (soft delete, só Administrador) ----------
public record ExcluirParalisacaoObraCommand(Guid ObraId, Guid ParalisacaoId) : IRequest;

public class ExcluirParalisacaoObraCommandHandler : IRequestHandler<ExcluirParalisacaoObraCommand>
{
    private readonly IAppDbContext _db;
    public ExcluirParalisacaoObraCommandHandler(IAppDbContext db) => _db = db;

    public async Task Handle(ExcluirParalisacaoObraCommand request, CancellationToken ct)
    {
        var obra = await RegrasParalisacao.ObraAsync(_db, request.ObraId, ct);
        var periodos = await RegrasParalisacao.PeriodosAsync(_db, obra.Id, ct);
        var p = periodos.FirstOrDefault(x => x.Id == request.ParalisacaoId)
            ?? throw new KeyNotFoundException("Paralisação não encontrada.");
        p.Ativo = false;
        RegrasParalisacao.Ressincronizar(obra, periodos, FusoBrasilia.Hoje());
        await _db.SaveChangesAsync(ct);
    }
}

// ---------- Listar ----------
public record ListarParalisacoesObraQuery(Guid ObraId) : IRequest<List<ParalisacaoObraDto>>;

public class ListarParalisacoesObraQueryHandler : IRequestHandler<ListarParalisacoesObraQuery, List<ParalisacaoObraDto>>
{
    private readonly IAppDbContext _db;
    public ListarParalisacoesObraQueryHandler(IAppDbContext db) => _db = db;

    public async Task<List<ParalisacaoObraDto>> Handle(ListarParalisacoesObraQuery request, CancellationToken ct)
    {
        if (!await _db.Obras.AnyAsync(o => o.Id == request.ObraId, ct))
            throw new KeyNotFoundException("Obra não encontrada.");
        var hoje = FusoBrasilia.Hoje();
        var lista = await _db.ParalisacoesObra.AsNoTracking().Where(p => p.ObraId == request.ObraId)
            .OrderByDescending(p => p.DataInicio).ToListAsync(ct);
        return lista.Select(p => ParalisacaoObraMapeamento.ParaDto(p, hoje)).ToList();
    }
}

// ---------- Sincronizar (Worker, diário, idempotente) ----------
// Aplica paralisações agendadas que chegaram (status vira Paralisada) e a retomada automática no retorno previsto.
public record SincronizarParalisacoesObraCommand : IRequest<int>;

public class SincronizarParalisacoesObraCommandHandler : IRequestHandler<SincronizarParalisacoesObraCommand, int>
{
    public const string NomeRetomadaAutomatica = "Retomada automática";
    private readonly IAppDbContext _db;
    public SincronizarParalisacoesObraCommandHandler(IAppDbContext db) => _db = db;

    public async Task<int> Handle(SincronizarParalisacoesObraCommand request, CancellationToken ct)
    {
        var hoje = FusoBrasilia.Hoje();
        var periodos = await _db.ParalisacoesObra.IgnoreQueryFilters().Where(p => p.Ativo).ToListAsync(ct);
        if (periodos.Count == 0) return 0;
        var alteracoes = 0;

        foreach (var p in periodos.Where(p => p.DataRetorno == null && p.RetomarAutomaticamente
                     && p.DataRetornoPrevista is { } r && r.Date <= hoje))
        {
            p.DataRetorno = p.DataRetornoPrevista!.Value.Date;
            p.RetomadaPorNome = NomeRetomadaAutomatica;
            p.RetomadaEmUtc = FusoBrasilia.UtcAgora();
            p.RetomadaAutomaticamente = true;
            alteracoes++;
        }

        var obraIds = periodos.Select(p => p.ObraId).Distinct().ToList();
        var obras = await _db.Obras.IgnoreQueryFilters().Where(o => o.Ativo && obraIds.Contains(o.Id)).ToListAsync(ct);
        foreach (var obra in obras)
        {
            var antes = obra.Status;
            RegrasParalisacao.Ressincronizar(obra, periodos.Where(p => p.ObraId == obra.Id), hoje);
            if (obra.Status != antes) alteracoes++;
        }

        if (alteracoes > 0) await _db.SaveChangesAsync(ct);
        return alteracoes;
    }
}
