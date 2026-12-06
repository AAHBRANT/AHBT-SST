using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace AAHBRANT.SST.Infrastructure.Integracao.GNesis;

public static class GNesisRegistro
{
    // Chamado somente pelo Worker. O polling só é registrado com Habilitada=true E ApiKey preenchida.
    public static IServiceCollection AddGNesis(this IServiceCollection services, IConfiguration configuration)
    {
        var secao = configuration.GetSection("GNesis");
        services.Configure<GNesisOptions>(secao);
        services.AddHttpClient<IGNesisClient, GNesisClient>((sp, http) =>
        {
            http.BaseAddress = new Uri(sp.GetRequiredService<IOptions<GNesisOptions>>().Value.BaseUrl);
            http.Timeout = TimeSpan.FromSeconds(30);
        });
        services.AddScoped<GNesisRecebimentosSyncService>();
        services.AddScoped<GNesisObrasSyncService>();
        services.AddScoped<GNesisPedidosSyncService>();
        var o = secao.Get<GNesisOptions>();
        if (o is { Habilitada: true } && !string.IsNullOrWhiteSpace(o.ApiKey))
            services.AddHostedService<GNesisPollingService>();
        return services;
    }
}
