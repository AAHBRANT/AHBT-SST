using System.Security.Cryptography;
using System.Text;
using AAHBRANT.SST.Api.Controllers;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace AAHBRANT.SST.Api.IntegrationTests.Autorizacao;

// Webhook de status do WhatsApp: verificação com token, corpo só com assinatura da Meta, e leitura do erro de entrega.
public class WhatsAppWebhookTests
{
    private const string Token = "token-de-verificacao-123";
    private const string Segredo = "app-secret-da-meta-1234";

    private static WhatsAppWebhookController Montar(string? token = Token, string? segredo = Segredo)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            [WhatsAppWebhookController.ConfiguracaoTokenVerificacao] = token,
            [WhatsAppWebhookController.ConfiguracaoAppSecret] = segredo,
        }).Build();
        return new WhatsAppWebhookController(config, NullLogger<WhatsAppWebhookController>.Instance)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };
    }

    private const string CorpoFalha = """
        {"object":"whatsapp_business_account","entry":[{"id":"1","changes":[{"field":"messages","value":{
          "statuses":[{"id":"wamid.X","status":"failed","recipient_id":"558391734606",
            "errors":[{"code":131042,"title":"Business eligibility payment issue","error_data":{"details":"Pagamento"}}]}]}}]}]}
        """;

    private static string Assinar(string segredo, byte[] corpo) =>
        "sha256=" + Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(segredo), corpo)).ToLowerInvariant();

    [Fact]
    public void Verificacao_TokenCerto_DevolveDesafio()
    {
        var r = Montar().Verificar("subscribe", Token, "12345");
        Assert.Equal("12345", Assert.IsType<ContentResult>(r).Content);
    }

    [Fact]
    public void Verificacao_TokenErrado_401() =>
        Assert.IsType<UnauthorizedResult>(Montar().Verificar("subscribe", "outro", "12345"));

    [Fact]
    public void SemConfiguracao_RotaDesligada() =>
        Assert.IsType<NotFoundResult>(Montar(token: null).Verificar("subscribe", Token, "1"));

    [Fact]
    public async Task Post_SemAssinatura_401()
    {
        var c = Montar();
        c.HttpContext.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes(CorpoFalha));
        Assert.IsType<UnauthorizedResult>(await c.Receber(CancellationToken.None));
    }

    [Fact]
    public async Task Post_AssinaturaValida_200()
    {
        var corpo = Encoding.UTF8.GetBytes(CorpoFalha);
        var c = Montar();
        c.HttpContext.Request.Body = new MemoryStream(corpo);
        c.HttpContext.Request.Headers[WhatsAppWebhookController.CabecalhoAssinatura] = Assinar(Segredo, corpo);
        Assert.IsType<OkResult>(await c.Receber(CancellationToken.None));
    }

    [Fact]
    public void LerStatus_PegaCodigoDoErroEMascaraNumero()
    {
        var s = Assert.Single(WhatsAppWebhookController.LerStatus(Encoding.UTF8.GetBytes(CorpoFalha)));
        Assert.Equal("failed", s.Status);
        Assert.Equal(131042, s.CodigoErro);
        Assert.Equal("****4606", s.DestinoMascarado);
        Assert.Equal("Pagamento", s.DetalheErro);
    }
}
