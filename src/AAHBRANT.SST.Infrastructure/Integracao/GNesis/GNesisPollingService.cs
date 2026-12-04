using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AAHBRANT.SST.Infrastructure.Integracao.GNesis;

// Roda só no Worker. Intervalo mínimo de 5 min para respeitar o limite de 300 req/min da API com folga.
public class GNesisPollingService(IServiceScopeFactory escopos, IOptions<GNesisOptions> opcoes, ILogger<GNesisPollingService> log)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var o = opcoes.Value;
        if (o.AplicarRecebimentosAPartirDe is null)
        {
            log.LogError("G-NESIS desligado: defina GNesis:AplicarRecebimentosAPartirDe (data da última contagem física do estoque).");
            return;
        }
        log.LogInformation("G-NESIS ligado. Simular={Simular}, intervalo={Min} min, corte={Corte:yyyy-MM-dd}.",
            o.Simular, o.IntervaloPollingMinutos, o.AplicarRecebimentosAPartirDe);
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(Math.Max(5, o.IntervaloPollingMinutos)));
        try
        {
            do { await RodadaAsync(stoppingToken); } while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
    }

    private async Task RodadaAsync(CancellationToken ct)
    {
        try
        {
            using var escopo = escopos.CreateScope();
            var r = await escopo.ServiceProvider.GetRequiredService<GNesisRecebimentosSyncService>().SincronizarAsync(DateTimeOffset.UtcNow, ct);
            var nivel = r.Falhas == 0 ? LogLevel.Information
                : r.Falhas == r.Lidos && r.Lidos > 0 ? LogLevel.Error
                : LogLevel.Warning;
            log.Log(nivel, "G-NESIS: {Lidos} lido(s), {Enviados} enviado(s), {SemMudanca} sem mudança, {Reprocessados} reprocessado(s), {Falhas} falha(s){Simulado}.",
                r.Lidos, r.Enviados, r.SemMudanca, r.Reprocessados, r.Falhas, r.Simulado ? " [SIMULAÇÃO]" : "");
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
        catch (GNesisException ex) { log.LogWarning("G-NESIS indisponível nesta rodada: {Mensagem}", ex.Message); }
        catch (Exception ex) { log.LogError(ex, "Falha na rodada do G-NESIS."); }
    }
}
