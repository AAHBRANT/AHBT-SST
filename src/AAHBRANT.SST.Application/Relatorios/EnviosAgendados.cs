using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Domain.Entidades;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.Relatorios;

// Envios agendados (10/12/2026, pedido do usuário): o Administrador liga, desliga e pausa (feriado, recesso) cada envio
// automático pela tela, sem depender de configuração no Azure. Cada envio consulta LiberadoHojeAsync antes de sair.
public static class EnviosAgendados
{
    // Os envios que de fato existem hoje. Boletim semanal e aviso de ocorrência ainda não têm disparo automático.
    public static readonly TipoRelatorio[] Tipos =
    {
        TipoRelatorio.ListaPresencaDds,
        TipoRelatorio.AvisoDocumentosVencidos,
        TipoRelatorio.AuditoriaAssinaturas,
    };

    // Sem linha na tabela: lista e aviso continuam como estavam (ligados). Assinaturas pendentes nasce desligado,
    // porque o modelo do WhatsApp ainda depende da aprovação da Meta.
    public static bool PadraoLigado(TipoRelatorio tipo) => tipo != TipoRelatorio.AuditoriaAssinaturas;

    public static bool EmPausa(ConfiguracaoEnvioAgendado? c, DateTime hoje) =>
        c?.PausadoAte is { } ate && hoje.Date <= ate.Date && hoje.Date >= (c.PausadoDe?.Date ?? DateTime.MinValue);

    public static async Task<bool> LiberadoHojeAsync(IAppDbContext db, TipoRelatorio tipo, DateTime hoje, CancellationToken ct)
    {
        var c = await db.ConfiguracoesEnvioAgendado.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(x => x.Tipo == tipo, ct);
        var ligado = c?.Ligado ?? PadraoLigado(tipo);
        return ligado && !EmPausa(c, hoje);
    }
}

public record EnvioAgendadoDto(
    TipoRelatorio Tipo,
    bool Ligado,
    DateTime? PausadoDe,
    DateTime? PausadoAte,
    bool EmPausaHoje,
    DateTime? UltimaExecucaoEm,
    int? UltimaQuantidade,
    string? AlteradoPorNome,
    DateTime? AlteradoEm);

public record ListarEnviosAgendadosQuery(DateTime? HojeBrasilia = null) : IRequest<List<EnvioAgendadoDto>>;

public class ListarEnviosAgendadosQueryHandler : IRequestHandler<ListarEnviosAgendadosQuery, List<EnvioAgendadoDto>>
{
    private readonly IAppDbContext _db;
    public ListarEnviosAgendadosQueryHandler(IAppDbContext db) => _db = db;

    public async Task<List<EnvioAgendadoDto>> Handle(ListarEnviosAgendadosQuery request, CancellationToken ct)
    {
        var hoje = (request.HojeBrasilia ?? FusoBrasilia.Agora()).Date;
        var configs = await _db.ConfiguracoesEnvioAgendado.IgnoreQueryFilters().AsNoTracking().ToListAsync(ct);
        var execucoes = await _db.ExecucoesRelatorioAgendado.IgnoreQueryFilters().AsNoTracking()
            .Where(e => EnviosAgendados.Tipos.Contains(e.Tipo))
            .GroupBy(e => e.Tipo)
            .Select(g => g.OrderByDescending(e => e.ExecutadoEm).First())
            .ToListAsync(ct);

        return EnviosAgendados.Tipos.Select(t =>
        {
            var c = configs.FirstOrDefault(x => x.Tipo == t);
            var ultima = execucoes.FirstOrDefault(e => e.Tipo == t);
            return new EnvioAgendadoDto(t, c?.Ligado ?? EnviosAgendados.PadraoLigado(t), c?.PausadoDe, c?.PausadoAte,
                EnviosAgendados.EmPausa(c, hoje), ultima?.ExecutadoEm, ultima?.RelatoriosGerados, c?.AlteradoPorNome, c?.AlteradoEm);
        }).ToList();
    }
}

// Liga/desliga e pausa um envio. Pausa sem início começa hoje; sem fim, não há pausa.
public record SalvarEnvioAgendadoCommand(TipoRelatorio Tipo, bool Ligado, DateTime? PausadoDe, DateTime? PausadoAte, string? Nome)
    : IRequest<Unit>;

public class SalvarEnvioAgendadoCommandHandler : IRequestHandler<SalvarEnvioAgendadoCommand, Unit>
{
    private readonly IAppDbContext _db;
    public SalvarEnvioAgendadoCommandHandler(IAppDbContext db) => _db = db;

    public async Task<Unit> Handle(SalvarEnvioAgendadoCommand r, CancellationToken ct)
    {
        await AplicarAsync(_db, r.Tipo, r.Ligado, r.PausadoDe, r.PausadoAte, r.Nome, ct);
        await _db.SaveChangesAsync(ct);
        return Unit.Value;
    }

    internal static async Task AplicarAsync(IAppDbContext db, TipoRelatorio tipo, bool ligado, DateTime? de, DateTime? ate,
        string? nome, CancellationToken ct)
    {
        if (!EnviosAgendados.Tipos.Contains(tipo))
            throw new InvalidOperationException("Este envio não é agendado.");
        if (ate is null) de = null;
        else
        {
            de ??= FusoBrasilia.Agora().Date;
            if (ate.Value.Date < de.Value.Date)
                throw new InvalidOperationException("A data final da pausa não pode ser antes da inicial.");
        }

        var c = await db.ConfiguracoesEnvioAgendado.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.Tipo == tipo, ct);
        if (c is null)
        {
            c = new ConfiguracaoEnvioAgendado { Tipo = tipo };
            db.ConfiguracoesEnvioAgendado.Add(c);
        }
        c.Ligado = ligado;
        c.PausadoDe = de?.Date;
        c.PausadoAte = ate?.Date;
        c.AlteradoPorNome = string.IsNullOrWhiteSpace(nome) ? "Administração" : nome.Trim();
        c.AlteradoEm = DateTime.UtcNow;
    }
}

// Recesso ou feriado: a mesma pausa para todos os envios, sem mexer no liga/desliga de cada um.
public record PausarTodosEnviosCommand(DateTime De, DateTime Ate, string? Nome) : IRequest<Unit>;

public class PausarTodosEnviosCommandHandler : IRequestHandler<PausarTodosEnviosCommand, Unit>
{
    private readonly IAppDbContext _db;
    public PausarTodosEnviosCommandHandler(IAppDbContext db) => _db = db;

    public async Task<Unit> Handle(PausarTodosEnviosCommand r, CancellationToken ct)
    {
        var configs = await _db.ConfiguracoesEnvioAgendado.IgnoreQueryFilters().AsNoTracking().ToListAsync(ct);
        foreach (var t in EnviosAgendados.Tipos)
        {
            var ligado = configs.FirstOrDefault(c => c.Tipo == t)?.Ligado ?? EnviosAgendados.PadraoLigado(t);
            await SalvarEnvioAgendadoCommandHandler.AplicarAsync(_db, t, ligado, r.De, r.Ate, r.Nome, ct);
        }
        await _db.SaveChangesAsync(ct);
        return Unit.Value;
    }
}
