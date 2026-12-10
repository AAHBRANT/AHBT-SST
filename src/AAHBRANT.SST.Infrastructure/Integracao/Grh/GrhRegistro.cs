using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace AAHBRANT.SST.Infrastructure.Integracao.Grh;

public static class GrhRegistro
{
    // Chamado somente pelo Worker (mesmo padrão do AddGNesis): o polling não pode rodar na Api, senão cada processo
    // e cada réplica repete a sincronização e os e-mails. Os clientes/serviços que ele usa continuam em AddInfrastructure.
    // Correção de emergência (22/09): Colaborador entrou nesta mesma rodada de polling como rede de segurança pro evento
    // de Service Bus que pode se perder — por isso o serviço liga quando GrhDb:ConnectionString OU Grh:ClientSecret
    // está configurado (são integrações independentes que só compartilham o mesmo BackgroundService).
    public static IServiceCollection AddGrhPolling(this IServiceCollection services, IConfiguration configuration)
    {
        if (!string.IsNullOrWhiteSpace(configuration["GrhDb:ConnectionString"]) || !string.IsNullOrWhiteSpace(configuration["Grh:ClientSecret"]))
            services.AddHostedService<GrhDbPollingService>();
        return services;
    }
}
