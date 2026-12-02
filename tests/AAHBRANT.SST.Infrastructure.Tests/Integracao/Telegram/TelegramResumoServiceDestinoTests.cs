using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Infrastructure.Integracao.Telegram;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace AAHBRANT.SST.Infrastructure.Tests.Integracao.Telegram;

// Listas nominais (confronto do ponto) só vão para um grupo próprio de resumos: Telegram:ResumoChatId preenchido e
// diferente do grupo do Suporte IA e do grupo de alertas técnicos (sem diferenciar espaços nas pontas nem caixa).
public class TelegramResumoServiceDestinoTests
{
    private static ITelegramResumoService Servico(string? suporte, string? resumo, string? alertas = null) =>
        new TelegramResumoService(null!, Options.Create(new TelegramSuporteOptions
            {
                BotToken = "t", SuporteChatId = suporte, ResumoChatId = resumo, AlertasChatId = alertas,
            }),
            NullLogger<TelegramResumoService>.Instance);

    [Theory]
    [InlineData("-100", null, false)]     // sem ResumoChatId: cai no grupo do Suporte IA
    [InlineData("-100", "", false)]
    [InlineData("-100", "   ", false)]
    [InlineData("-100", "-100", false)]   // igual ao do suporte
    [InlineData("-100", " -100 ", false)]
    [InlineData("-100", "-200", true)]
    [InlineData(null, "-200", true)]
    [InlineData("@GrupoSuporte", "@gruposuporte", false)] // caixa diferente, mesmo grupo
    public void DestinoDedicado_SoComResumoChatIdProprio(string? suporte, string? resumo, bool esperado) =>
        Assert.Equal(esperado, Servico(suporte, resumo).DestinoDedicadoParaResumo);

    [Theory]
    [InlineData("-300", "-300", false)]      // igual ao grupo de alertas
    [InlineData(" -300 ", "-300", false)]
    [InlineData("-300", " -300  ", false)]
    [InlineData("@Alertas", "@ALERTAS", false)]
    [InlineData("-300", "-200", true)]
    [InlineData(null, "-200", true)]         // sem grupo de alertas próprio
    [InlineData("", "-200", true)]
    [InlineData("   ", "-200", true)]
    public void DestinoDedicado_TambemDiferenteDoGrupoDeAlertas(string? alertas, string? resumo, bool esperado) =>
        Assert.Equal(esperado, Servico("-100", resumo, alertas).DestinoDedicadoParaResumo);
}
