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
        // Sem a data de corte só os recebimentos ficam desligados; a lista de obras novas não mexe em estoque.
        if (o.AplicarRecebimentosAPartirDe is null)
            log.LogError("G-NESIS: recebimentos desligados. Defina GNesis:AplicarRecebimentosAPartirDe (data da última contagem física do estoque).");
        log.LogInformation("G-NESIS ligado. Simular={Simular}, intervalo={Min} min, corte={Corte:yyyy-MM-dd}.",
            o.Simular, o.IntervaloPollingMinutos, o.AplicarRecebimentosAPartirDe);
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(Math.Max(5, o.IntervaloPollingMinutos)));
        try
        {
            do { await RodadaAsync(stoppingToken); } while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
    }

    // Recebimentos e obras rodam isolados: falha de um não impede o outro.
    private async Task RodadaAsync(CancellationToken ct)
    {
        if (opcoes.Value.AplicarRecebimentosAPartirDe is not null) await RodadaRecebimentosAsync(ct);
        await RodadaObrasAsync(ct);
        await RodadaPedidosAsync(ct);
    }

    // Pedidos em aberto ("EPI a caminho"). Só leitura e exibição: não depende da data de corte do estoque.
    private async Task RodadaPedidosAsync(CancellationToken ct)
    {
        try
        {
            using var escopo = escopos.CreateScope();
            await escopo.ServiceProvider.GetRequiredService<GNesisPedidosSyncService>().SincronizarAsync(DateTime.UtcNow, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
        catch (GNesisException ex) { log.LogWarning("G-NESIS indisponível para pedidos nesta rodada: {Mensagem}", ex.Message); }
        catch (Exception ex) { log.LogError(ex, "Falha na sincronização de pedidos do G-NESIS."); }
    }

    private async Task RodadaObrasAsync(CancellationToken ct)
    {
        try
        {
            using var escopo = escopos.CreateScope();
            await escopo.ServiceProvider.GetRequiredService<GNesisObrasSyncService>().SincronizarAsync(ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
        catch (GNesisException ex) { log.LogWarning("G-NESIS indisponível para obras nesta rodada: {Mensagem}", ex.Message); }
        catch (Exception ex) { log.LogError(ex, "Falha na sincronização de obras do G-NESIS."); }
    }

    private async Task RodadaRecebimentosAsync(CancellationToken ct)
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
