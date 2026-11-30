using System.Net;
using AAHBRANT.SST.Infrastructure.Integracao.Telegram;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace AAHBRANT.SST.Application.Tests.Dds;

// O resumo do DDS vai para o mesmo grupo do Suporte IA, salvo se ResumoChatId for preenchido.
public class TelegramResumoServiceTests
{
    private sealed class Captura : HttpMessageHandler
    {
        public List<string> Corpos { get; } = new();
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Corpos.Add(request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken));
            return new HttpResponseMessage(HttpStatusCode.OK);
        }
    }

    private sealed class Fabrica : IHttpClientFactory
    {
        private readonly HttpMessageHandler _handler;
        public Fabrica(HttpMessageHandler handler) => _handler = handler;
        public HttpClient CreateClient(string name) => new(_handler, disposeHandler: false);
    }

    private static TelegramResumoService Criar(Captura captura, TelegramSuporteOptions opcoes) =>
        new(new Fabrica(captura), Options.Create(opcoes), NullLogger<TelegramResumoService>.Instance);

    [Fact]
    public async Task SemResumoChatId_UsaOGrupoDoSuporte()
    {
        var captura = new Captura();

        await Criar(captura, new TelegramSuporteOptions { BotToken = "t", SuporteChatId = "grupo-sst" }).EnviarAsync("oi");

        Assert.Contains("grupo-sst", Assert.Single(captura.Corpos));
    }

    [Fact]
    public async Task ComResumoChatId_UsaOChatProprio()
    {
        var captura = new Captura();

        await Criar(captura, new TelegramSuporteOptions { BotToken = "t", SuporteChatId = "grupo-sst", ResumoChatId = "so-resumos" }).EnviarAsync("oi");

        var corpo = Assert.Single(captura.Corpos);
        Assert.Contains("so-resumos", corpo);
        Assert.DoesNotContain("grupo-sst", corpo);
    }

    private sealed class CapturaMultipart : HttpMessageHandler
    {
        public string? Url { get; private set; }
        public string? Corpo { get; private set; }
        public string? TipoDoConteudo { get; private set; }
        public HttpStatusCode Resposta { get; init; } = HttpStatusCode.OK;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Url = request.RequestUri!.ToString();
            TipoDoConteudo = request.Content!.Headers.ContentType!.MediaType;
            Corpo = System.Text.Encoding.Latin1.GetString(await request.Content.ReadAsByteArrayAsync(cancellationToken));
            return new HttpResponseMessage(Resposta);
        }
    }

    [Fact]
    public async Task EnviarImagem_MandaSendPhotoComChatLegendaEArquivo()
    {
        var captura = new CapturaMultipart();
        var servico = new TelegramResumoService(new Fabrica(captura), Options.Create(new TelegramSuporteOptions { BotToken = "t", SuporteChatId = "grupo-sst" }), NullLogger<TelegramResumoService>.Instance);

        var ok = await servico.EnviarImagemAsync(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, "DDS encerrado, Obra Sul.");

        Assert.True(ok);
        Assert.EndsWith("/bott/sendPhoto", captura.Url);
        Assert.Equal("multipart/form-data", captura.TipoDoConteudo);
        Assert.Contains("grupo-sst", captura.Corpo);
        Assert.Contains("DDS encerrado, Obra Sul.", captura.Corpo);
        Assert.Contains("name=photo", captura.Corpo);
        Assert.Contains("resumo-dds.png", captura.Corpo);
    }

    [Fact]
    public async Task EnviarImagem_QuandoOTelegramRecusa_DevolveFalse()
    {
        var captura = new CapturaMultipart { Resposta = HttpStatusCode.BadRequest };
        var servico = new TelegramResumoService(new Fabrica(captura), Options.Create(new TelegramSuporteOptions { BotToken = "t", SuporteChatId = "grupo-sst" }), NullLogger<TelegramResumoService>.Instance);

        Assert.False(await servico.EnviarImagemAsync(new byte[] { 1 }, "x"));
    }

    [Fact]
    public async Task EnviarImagem_SemConfiguracao_NaoEnviaEDevolveFalse()
    {
        var captura = new CapturaMultipart();
        var servico = new TelegramResumoService(new Fabrica(captura), Options.Create(new TelegramSuporteOptions()), NullLogger<TelegramResumoService>.Instance);

        Assert.False(await servico.EnviarImagemAsync(new byte[] { 1 }, "x"));
        Assert.Null(captura.Url);
    }

    // ---------- Alertas das câmeras: grupo próprio (Telegram:CamerasChatId), sem fallback ----------

    private static TelegramSuporteOptions TodosOsGrupos(string? camerasChatId = "grupo-cameras") => new()
    {
        BotToken = "t", SuporteChatId = "grupo-suporte", ResumoChatId = "grupo-resumo", CamerasChatId = camerasChatId,
    };

    private static TelegramResumoService Criar(HttpMessageHandler handler, TelegramSuporteOptions opcoes) =>
        new(new Fabrica(handler), Options.Create(opcoes), NullLogger<TelegramResumoService>.Instance);

    [Fact]
    public async Task FotoDaCamera_VaiSoParaOGrupoDasCameras()
    {
        var captura = new CapturaMultipart();
        var servico = Criar(captura, TodosOsGrupos());

        var ok = await servico.EnviarFotoAsync(new byte[] { 0xFF, 0xD8, 1 }, "Sem capacete, Betoneira.");

        Assert.True(ok);
        Assert.True(servico.AlertasCameraConfigurados);
        Assert.EndsWith("/bott/sendPhoto", captura.Url);
        Assert.Contains("grupo-cameras", captura.Corpo);
        Assert.DoesNotContain("grupo-resumo", captura.Corpo);
        Assert.DoesNotContain("grupo-suporte", captura.Corpo);
        Assert.Contains("alerta-epi.jpg", captura.Corpo);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public async Task FotoDaCamera_SemGrupoDasCameras_NaoChamaAApi_MesmoComOsOutrosGrupos(string? camerasChatId)
    {
        var captura = new CapturaMultipart();
        var servico = Criar(captura, TodosOsGrupos(camerasChatId));

        Assert.False(servico.AlertasCameraConfigurados);
        Assert.False(await servico.EnviarFotoAsync(new byte[] { 0xFF, 0xD8, 1 }, "x"));
        Assert.Null(captura.Url);
    }

    [Fact]
    public async Task FotoDaCamera_SemToken_NaoChamaAApi()
    {
        var captura = new CapturaMultipart();
        var opcoes = TodosOsGrupos();
        opcoes.BotToken = "";
        var servico = Criar(captura, opcoes);

        Assert.False(servico.AlertasCameraConfigurados);
        Assert.False(await servico.EnviarFotoAsync(new byte[] { 1 }, "x"));
        Assert.Null(captura.Url);
    }

    [Fact]
    public async Task TextoDasCameras_VaiSoParaOGrupoDasCameras()
    {
        var captura = new CapturaMultipart();

        var ok = await Criar(captura, TodosOsGrupos()).EnviarTextoCamerasAsync("Câmera Betoneira sem sinal.", default);

        Assert.True(ok);
        Assert.EndsWith("/bott/sendMessage", captura.Url);
        Assert.Contains("grupo-cameras", captura.Corpo);
        Assert.DoesNotContain("grupo-resumo", captura.Corpo);
        Assert.DoesNotContain("grupo-suporte", captura.Corpo);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task TextoDasCameras_SemGrupoDasCameras_NaoChamaAApi_EDevolveFalse(string? camerasChatId)
    {
        var captura = new CapturaMultipart();

        Assert.False(await Criar(captura, TodosOsGrupos(camerasChatId)).EnviarTextoCamerasAsync("x", default));
        Assert.Null(captura.Url);
    }

    [Fact]
    public async Task TextoDasCameras_QuandoOTelegramRecusa_DevolveFalse()
    {
        var captura = new CapturaMultipart { Resposta = HttpStatusCode.BadRequest };

        Assert.False(await Criar(captura, TodosOsGrupos()).EnviarTextoCamerasAsync("x", default));
    }

    // Telegram que não responde: segura até o token ser cancelado.
    private sealed class TelegramTravado : HttpMessageHandler
    {
        public bool TokenCancelado { get; private set; }
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            try
            {
                await Task.Delay(Timeout.Infinite, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                TokenCancelado = true;
                throw;
            }
            return new HttpResponseMessage(HttpStatusCode.OK);
        }
    }

    [Fact]
    public void TempoLimiteDasCameras_E15Segundos()
    {
        Assert.Equal(TimeSpan.FromSeconds(15), TelegramResumoService.TempoLimiteCamerasPadrao);
        Assert.Equal(TimeSpan.FromSeconds(15), Criar(new CapturaMultipart(), TodosOsGrupos()).TempoLimiteCameras);
    }

    [Fact]
    public async Task FotoETextoDasCameras_TelegramTravado_DesistemNoTempoLimite_EDevolvemFalse()
    {
        var travado = new TelegramTravado();
        var servico = new TelegramResumoService(new Fabrica(travado), Options.Create(TodosOsGrupos()), NullLogger<TelegramResumoService>.Instance)
        {
            TempoLimiteCameras = TimeSpan.FromMilliseconds(100),
        };

        Assert.False(await servico.EnviarFotoAsync(new byte[] { 0xFF, 0xD8, 1 }, "x"));
        Assert.True(travado.TokenCancelado);
        Assert.False(await servico.EnviarTextoCamerasAsync("x", default));
    }

    [Fact]
    public async Task FotoDasCameras_CanceladaPorQuemChama_ContinuaSendoCancelamento()
    {
        var servico = Criar(new TelegramTravado(), TodosOsGrupos());
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => servico.EnviarFotoAsync(new byte[] { 1 }, "x", cts.Token));
    }

    [Fact]
    public async Task FotoDasCameras_FalhaDeRede_DevolveFalse()
    {
        var servico = Criar(new FalhaDeRede(), TodosOsGrupos());

        Assert.False(await servico.EnviarFotoAsync(new byte[] { 1 }, "x"));
        Assert.False(await servico.EnviarTextoCamerasAsync("x", default));
    }

    private sealed class FalhaDeRede : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => throw new HttpRequestException("sem rede");
    }

    // O resumo do DDS continua no grupo de hoje (ResumoChatId, senão SuporteChatId): o grupo das câmeras não muda nada nele.
    [Fact]
    public async Task ResumoDoDds_ComGrupoDasCameras_ContinuaNoGrupoDoResumoOuDoSuporte()
    {
        var captura = new Captura();
        await Criar(captura, new TelegramSuporteOptions { BotToken = "t", SuporteChatId = "grupo-suporte", CamerasChatId = "grupo-cameras" }).EnviarAsync("oi");
        await Criar(captura, TodosOsGrupos()).EnviarAsync("oi");

        Assert.Equal(2, captura.Corpos.Count);
        Assert.Contains("grupo-suporte", captura.Corpos[0]);
        Assert.Contains("grupo-resumo", captura.Corpos[1]);
        Assert.All(captura.Corpos, c => Assert.DoesNotContain("grupo-cameras", c));

        var imagem = new CapturaMultipart();
        Assert.True(await Criar(imagem, TodosOsGrupos()).EnviarImagemAsync(new byte[] { 0x89, 0x50 }, "DDS"));
        Assert.Contains("grupo-resumo", imagem.Corpo);
        Assert.DoesNotContain("grupo-cameras", imagem.Corpo);
    }

    [Fact]
    public async Task SemTokenOuSemChat_NaoEnvia()
    {
        var captura = new Captura();

        await Criar(captura, new TelegramSuporteOptions { BotToken = "", SuporteChatId = "grupo-sst" }).EnviarAsync("oi");
        await Criar(captura, new TelegramSuporteOptions { BotToken = "t" }).EnviarAsync("oi");

        Assert.Empty(captura.Corpos);
    }
}
