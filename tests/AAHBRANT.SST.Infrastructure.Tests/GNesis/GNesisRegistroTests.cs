using AAHBRANT.SST.Infrastructure.Integracao.GNesis;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace AAHBRANT.SST.Infrastructure.Tests.GNesis;

public class GNesisRegistroTests
{
    private static bool PollingRegistrado(Dictionary<string, string?> cfg)
    {
        var configuracao = new ConfigurationBuilder().AddInMemoryCollection(cfg).Build();
        var services = new ServiceCollection();
        services.AddGNesis(configuracao);
        return services.Any(s => s.ServiceType == typeof(IHostedService) && s.ImplementationType == typeof(GNesisPollingService));
    }

    [Fact]
    public void Polling_so_e_registrado_com_habilitada_e_chave()
    {
        Assert.True(PollingRegistrado(new() { ["GNesis:Habilitada"] = "true", ["GNesis:ApiKey"] = "chave-de-teste" }));
        Assert.False(PollingRegistrado(new() { ["GNesis:Habilitada"] = "true", ["GNesis:ApiKey"] = "" }));
        Assert.False(PollingRegistrado(new() { ["GNesis:Habilitada"] = "false", ["GNesis:ApiKey"] = "chave-de-teste" }));
        Assert.False(PollingRegistrado(new()));
    }
}
