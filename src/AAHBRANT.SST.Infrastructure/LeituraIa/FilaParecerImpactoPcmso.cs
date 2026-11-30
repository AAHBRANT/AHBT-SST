using System.Threading.Channels;
using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Application.EscopoPcmso;
using AAHBRANT.SST.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace AAHBRANT.SST.Infrastructure.LeituraIa;

// Parecer da IA da revisão do PGR x PCMSO (30/11/2026): fila em memória (singleton), mesmo desenho da leitura com IA.
// O consumidor só roda na Api; no Worker a fila existe, mas ninguém enfileira.
public class FilaParecerImpactoPcmso : IFilaParecerImpactoPcmso
{
    private readonly Channel<Guid> _canal = Channel.CreateUnbounded<Guid>();

    public ChannelReader<Guid> Leitor => _canal.Reader;

    public ValueTask EnfileirarAsync(Guid impactoId, CancellationToken ct = default) => _canal.Writer.WriteAsync(impactoId, ct);
}

public class ParecerImpactoPcmsoBackgroundService : BackgroundService
{
    private readonly FilaParecerImpactoPcmso _fila;
    private readonly IServiceScopeFactory _escopos;
    private readonly ILogger<ParecerImpactoPcmsoBackgroundService> _logger;

    public ParecerImpactoPcmsoBackgroundService(FilaParecerImpactoPcmso fila, IServiceScopeFactory escopos, ILogger<ParecerImpactoPcmsoBackgroundService> logger)
    {
        _fila = fila;
        _escopos = escopos;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await RetomarSemParecerAsync(stoppingToken);

        await foreach (var impactoId in _fila.Leitor.ReadAllAsync(stoppingToken))
        {
            try
            {
                using var escopo = _escopos.CreateScope();
                await escopo.ServiceProvider.GetRequiredService<IMediator>().Send(new GerarParecerIaImpactoPcmsoCommand(impactoId), stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                // Sem parecer a pendência continua; a tela oferece "Gerar parecer de novo".
                _logger.LogWarning(ex, "Não foi possível gerar o parecer da IA da revisão do PGR {ImpactoId}", impactoId);
            }
        }
    }

    // Fila em memória: pendência que ficou sem parecer (reinício no meio, deploy) volta para a fila, até 3 tentativas.
    private async Task RetomarSemParecerAsync(CancellationToken ct)
    {
        try
        {
            using var escopo = _escopos.CreateScope();
            var db = escopo.ServiceProvider.GetRequiredService<IAppDbContext>();
            var ids = await db.ImpactosPcmsoRevisaoPgr
                .Where(i => i.Situacao == SituacaoImpactoPcmso.Pendente && i.ParecerIa == null && i.TentativasParecerIa < 3)
                .Select(i => i.Id).ToListAsync(ct);
            foreach (var id in ids) await _fila.EnfileirarAsync(id, ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            _logger.LogWarning(ex, "Não foi possível retomar os pareceres da IA pendentes");
        }
    }
}
