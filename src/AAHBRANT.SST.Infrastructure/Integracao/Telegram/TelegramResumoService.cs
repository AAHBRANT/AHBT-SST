using System.Net.Http.Json;
using AAHBRANT.SST.Application.Common.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AAHBRANT.SST.Infrastructure.Integracao.Telegram;

// Mesmo bot e, por padrão, o mesmo grupo do Suporte IA (Telegram:BotToken e Telegram:SuporteChatId, decisão
// do usuário em 07/10). Se um dia quiser separar, basta preencher Telegram:ResumoChatId. O token e o chat
// são segredos de configuração do ambiente; sem eles o envio é ignorado.
//
// Alertas das câmeras (Fase 0): vão SOMENTE para Telegram:CamerasChatId, grupo próprio. Sem ele não envia (nunca cai
// no grupo do resumo do DDS nem no do Suporte IA: foto de trabalhador não pode parar num grupo que não é o das câmeras).
// Cada envio das câmeras tem tempo limite próprio, curto, para um Telegram lento não segurar a análise do quadro.
public class TelegramResumoService : ITelegramResumoService
{
    internal static readonly TimeSpan TempoLimiteCamerasPadrao = TimeSpan.FromSeconds(15);

    // Ajustável só nos testes (para não esperar 15 s).
    internal TimeSpan TempoLimiteCameras { get; init; } = TempoLimiteCamerasPadrao;

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IOptions<TelegramSuporteOptions> _options;
    private readonly ILogger<TelegramResumoService> _logger;

    public TelegramResumoService(
        IHttpClientFactory httpClientFactory,
        IOptions<TelegramSuporteOptions> options,
        ILogger<TelegramResumoService> logger)
    {
        _httpClientFactory = httpClientFactory;
        _options = options;
        _logger = logger;
    }

    public Task<bool> EnviarImagemAsync(byte[] imagemPng, string legenda, CancellationToken ct = default)
        => EnviarImagemResumoAsync(imagemPng, legenda, ct);

    public bool AlertasCameraConfigurados =>
        !string.IsNullOrWhiteSpace(_options.Value.BotToken) && !string.IsNullOrWhiteSpace(_options.Value.CamerasChatId);

    // Foto do alerta de EPI das câmeras: só para o grupo das câmeras.
    public async Task<bool> EnviarFotoAsync(byte[] imagemJpeg, string legenda, CancellationToken ct = default)
    {
        if (!AlertasCameraConfigurados)
        {
            _logger.LogInformation("Telegram das câmeras não configurado (Telegram:BotToken e Telegram:CamerasChatId): foto do alerta não enviada.");
            return false;
        }

        var token = _options.Value.BotToken!;
        var chatId = _options.Value.CamerasChatId!;
        return await ComTempoLimiteDasCamerasAsync(limite => EnviarFotoInternoAsync(
            token, chatId, imagemJpeg, "image/jpeg", "alerta-epi.jpg", legenda,
            "Falha ao enviar a foto do alerta de EPI ao Telegram: {StatusCode}", limite), "foto do alerta", ct);
    }

    // Texto simples para o grupo das câmeras (mesmas regras da foto: sem grupo configurado não envia; 15 s de limite).
    public async Task<bool> EnviarTextoCamerasAsync(string texto, CancellationToken ct)
    {
        if (!AlertasCameraConfigurados)
        {
            _logger.LogInformation("Telegram das câmeras não configurado (Telegram:BotToken e Telegram:CamerasChatId): mensagem não enviada.");
            return false;
        }

        var token = _options.Value.BotToken!;
        var chatId = _options.Value.CamerasChatId!;
        return await ComTempoLimiteDasCamerasAsync(async limite =>
        {
            var client = _httpClientFactory.CreateClient();
            using var response = await client.PostAsJsonAsync(
                $"https://api.telegram.org/bot{token}/sendMessage",
                new { chat_id = chatId, text = texto.Length > 3900 ? texto[..3900] : texto },
                limite);
            if (!response.IsSuccessStatusCode)
            {
                // Nunca registra o texto (pode ter nome de trabalhador); só o status.
                _logger.LogWarning("Falha ao enviar mensagem das câmeras ao Telegram: {StatusCode}", response.StatusCode);
                return false;
            }
            return true;
        }, "mensagem", ct);
    }

    // Tempo limite próprio, vinculado ao token de quem chama. Estourou o limite ou a rede falhou: devolve false (o chamador
    // trata como "não enviado"). Cancelamento pedido por quem chama continua subindo como cancelamento.
    private async Task<bool> ComTempoLimiteDasCamerasAsync(Func<CancellationToken, Task<bool>> enviar, string oQue, CancellationToken ct)
    {
        using var limite = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limite.CancelAfter(TempoLimiteCameras);
        try
        {
            return await enviar(limite.Token);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            _logger.LogWarning("Envio da {OQue} das câmeras ao Telegram passou do tempo limite de {Segundos} s.", oQue, TempoLimiteCameras.TotalSeconds);
            return false;
        }
        catch (HttpRequestException ex)
        {
            // Sem a exceção inteira no log: só o tipo e o status (nada do conteúdo, nada da URL com o token do bot).
            _logger.LogWarning("Falha de rede ao enviar a {OQue} das câmeras ao Telegram ({Tipo}, {StatusCode}).", oQue, ex.GetType().Name, ex.StatusCode);
            return false;
        }
    }

    private async Task<bool> EnviarImagemResumoAsync(byte[] imagem, string legenda, CancellationToken ct)
    {
        var token = _options.Value.BotToken;
        var chatId = ObterChatId();
        if (string.IsNullOrWhiteSpace(token) || string.IsNullOrWhiteSpace(chatId))
        {
            _logger.LogInformation("Telegram de resumos não configurado (Telegram:BotToken e Telegram:SuporteChatId ou ResumoChatId): imagem não enviada.");
            return false;
        }

        return await EnviarFotoInternoAsync(token, chatId, imagem, "image/png", "resumo-dds.png", legenda,
            "Falha ao enviar a imagem do resumo ao Telegram: {StatusCode}", ct);
    }

    private async Task<bool> EnviarFotoInternoAsync(string token, string chatId, byte[] imagem, string tipoConteudo, string nomeArquivo,
        string legenda, string mensagemFalha, CancellationToken ct)
    {
        using var corpo = new MultipartFormDataContent();
        corpo.Add(new StringContent(chatId), "chat_id");
        corpo.Add(new StringContent(legenda.Length > 1000 ? legenda[..1000] : legenda), "caption");
        var foto = new ByteArrayContent(imagem);
        foto.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(tipoConteudo);
        corpo.Add(foto, "photo", nomeArquivo);

        var client = _httpClientFactory.CreateClient();
        var response = await client.PostAsync($"https://api.telegram.org/bot{token}/sendPhoto", corpo, ct);
        if (!response.IsSuccessStatusCode)
        {
            _logger.LogWarning(mensagemFalha, response.StatusCode);
            return false;
        }
        return true;
    }

    public async Task<bool> EnviarDocumentoAsync(byte[] arquivo, string nomeArquivo, string legenda, CancellationToken ct = default)
    {
        var token = _options.Value.BotToken;
        var chatId = ObterChatId();
        if (string.IsNullOrWhiteSpace(token) || string.IsNullOrWhiteSpace(chatId))
        {
            _logger.LogInformation("Telegram de resumos não configurado (Telegram:BotToken e Telegram:SuporteChatId ou ResumoChatId): documento não enviado.");
            return false;
        }

        using var corpo = new MultipartFormDataContent();
        corpo.Add(new StringContent(chatId), "chat_id");
        corpo.Add(new StringContent(legenda.Length > 1000 ? legenda[..1000] : legenda), "caption");
        var documento = new ByteArrayContent(arquivo);
        documento.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/pdf");
        corpo.Add(documento, "document", nomeArquivo);

        var client = _httpClientFactory.CreateClient();
        var response = await client.PostAsync($"https://api.telegram.org/bot{token}/sendDocument", corpo, ct);
        if (!response.IsSuccessStatusCode)
        {
            _logger.LogWarning("Falha ao enviar o documento do relatório ao Telegram: {StatusCode}", response.StatusCode);
            return false;
        }
        return true;
    }

    private string? ObterChatId() =>
        string.IsNullOrWhiteSpace(_options.Value.ResumoChatId) ? _options.Value.SuporteChatId : _options.Value.ResumoChatId;

    public async Task EnviarAsync(string mensagem, CancellationToken ct = default)
    {
        var token = _options.Value.BotToken;
        var chatId = ObterChatId();

        if (string.IsNullOrWhiteSpace(token) || string.IsNullOrWhiteSpace(chatId))
        {
            _logger.LogInformation("Telegram de resumos não configurado (Telegram:BotToken e Telegram:SuporteChatId ou ResumoChatId): resumo não enviado.");
            return;
        }

        var client = _httpClientFactory.CreateClient();
        var response = await client.PostAsJsonAsync(
            $"https://api.telegram.org/bot{token}/sendMessage",
            new { chat_id = chatId, text = mensagem.Length > 3900 ? mensagem[..3900] : mensagem },
            ct);

        if (!response.IsSuccessStatusCode)
        {
            // Nunca registra o corpo da mensagem (pode ter dado de funcionário); só o status.
            _logger.LogWarning("Falha ao enviar resumo ao Telegram: {StatusCode}", response.StatusCode);
        }
    }
}
