using AAHBRANT.SST.Application.Relatorios;
using AAHBRANT.SST.Application.Relatorios.Auditoria;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AAHBRANT.SST.Infrastructure.Persistencia.Seed;

// Tela unificada Envios automáticos (10/12/2026): na primeira subida, quem já recebia itens vencidos, assinaturas
// pendentes e documento para assinar pelos perfis vira linha visível e editável em "Quem recebe, por obra".
// Roda uma vez por envio (ConfiguracaoEnvioAgendado.DestinatariosIniciaisEm).
public static class EnviosAutomaticosSeeder
{
    public static async Task ExecutarAsync(IServiceProvider services)
    {
        using var escopo = services.CreateScope();
        var db = escopo.ServiceProvider.GetRequiredService<SstDbContext>();
        var opcoes = escopo.ServiceProvider.GetService<IOptions<AuditoriaAssinaturasOpcoes>>()?.Value;
        try
        {
            await DestinatariosEnvio.SemearIniciaisAsync(db, opcoes?.WhatsApp, CancellationToken.None);
        }
        catch (Exception ex)
        {
            escopo.ServiceProvider.GetService<ILoggerFactory>()?.CreateLogger(nameof(EnviosAutomaticosSeeder))
                .LogError(ex, "Envios automáticos: falha ao trazer os destinatários iniciais dos perfis.");
        }
    }
}
