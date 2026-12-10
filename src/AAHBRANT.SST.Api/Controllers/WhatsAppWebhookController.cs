using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AAHBRANT.SST.Application.Assinatura;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace AAHBRANT.SST.Api.Controllers;

// Webhook da API oficial do WhatsApp (Meta Cloud API), 09/12/2026. A Meta só informa o destino de cada mensagem
// (enviada, entregue, lida ou falhou, com o código do erro) por aqui; sem ele, um envio aceito que não chega fica
// sem explicação. Registra no log e atualiza a trilha de assinatura (RastreioEnvioWhatsApp) dos avisos enviados.
// GET: verificação do cadastro do webhook (hub.verify_token = WhatsApp:WebhookTokenVerificacao).
// POST: só aceita corpo assinado pela Meta (X-Hub-Signature-256, HMAC-SHA256 com WhatsApp:AppSecret).
// Sem as duas configurações a rota fica desligada (404).
[ApiController]
[AllowAnonymous]
[EnableRateLimiting("publico")]
[Route(Rota)]
public class WhatsAppWebhookController : ControllerBase
{
    public const string Rota = "api/whatsapp/webhook";
    public const string CabecalhoAssinatura = "X-Hub-Signature-256";
    public const string ConfiguracaoTokenVerificacao = "WhatsApp:WebhookTokenVerificacao";
    public const string ConfiguracaoAppSecret = "WhatsApp:AppSecret";
    private const int TamanhoMinimo = 16;

    private readonly IConfiguration _configuracao;
    private readonly ILogger<WhatsAppWebhookController> _logger;
    private readonly IMediator _mediator;

    public WhatsAppWebhookController(IConfiguration configuracao, ILogger<WhatsAppWebhookController> logger, IMediator mediator)
    {
        _configuracao = configuracao;
        _logger = logger;
        _mediator = mediator;
    }

    [HttpGet]
    public IActionResult Verificar(
        [FromQuery(Name = "hub.mode")] string? modo,
        [FromQuery(Name = "hub.verify_token")] string? token,
        [FromQuery(Name = "hub.challenge")] string? desafio)
    {
        var esperado = _configuracao[ConfiguracaoTokenVerificacao];
        if (string.IsNullOrWhiteSpace(esperado) || esperado.Length < TamanhoMinimo) return NotFound();
        if (modo != "subscribe" || !Iguais(esperado, token ?? string.Empty) || string.IsNullOrEmpty(desafio))
            return Unauthorized();
        return Content(desafio, "text/plain");
    }

    [HttpPost]
    public async Task<IActionResult> Receber(CancellationToken ct)
    {
        var segredo = _configuracao[ConfiguracaoAppSecret];
        if (string.IsNullOrWhiteSpace(segredo) || segredo.Length < TamanhoMinimo) return NotFound();

        using var leitor = new MemoryStream();
        await Request.Body.CopyToAsync(leitor, ct);
        var corpo = leitor.ToArray();

        if (!AssinaturaValida(segredo, corpo, Request.Headers[CabecalhoAssinatura].ToString()))
            return Unauthorized();

        try
        {
            var status = LerStatus(corpo);
            foreach (var s in status)
            {
                if (s.Status == "failed")
                    _logger.LogWarning("WhatsApp: mensagem {MensagemId} para {Destino} FALHOU. Erro {Codigo}: {Titulo} {Detalhe}",
                        s.MensagemId, s.DestinoMascarado, s.CodigoErro, s.TituloErro, s.DetalheErro);
                else
                    _logger.LogInformation("WhatsApp: mensagem {MensagemId} para {Destino} {Status}.",
                        s.MensagemId, s.DestinoMascarado, s.Status);
            }
            if (status.Count > 0)
                await _mediator.Send(new AtualizarStatusWhatsAppCommand(status
                    .Select(s => new StatusWhatsAppRecebido(s.MensagemId, s.Status, s.EmUtc,
                        s.CodigoErro is null ? s.TituloErro : $"{s.CodigoErro}: {s.TituloErro} {s.DetalheErro}".Trim()))
                    .ToList()), ct);
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "WhatsApp: corpo do webhook ilegível.");
        }
        catch (Exception ex)
        {
            // Nunca devolve erro à Meta (ela reenviaria em loop); o log basta.
            _logger.LogError(ex, "WhatsApp: falha ao gravar a trilha de assinatura.");
        }

        // Sempre 200 depois da assinatura válida: senão a Meta fica reenviando.
        return Ok();
    }

    public static bool AssinaturaValida(string segredo, byte[] corpo, string? cabecalho)
    {
        if (string.IsNullOrEmpty(cabecalho) || !cabecalho.StartsWith("sha256=", StringComparison.Ordinal)) return false;
        var esperado = "sha256=" + Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(segredo), corpo)).ToLowerInvariant();
        return Iguais(esperado, cabecalho.ToLowerInvariant());
    }

    public sealed record StatusMensagem(string MensagemId, string Status, string DestinoMascarado, int? CodigoErro, string? TituloErro, string? DetalheErro,
        DateTime? EmUtc = null);

    public static IReadOnlyList<StatusMensagem> LerStatus(byte[] corpo)
    {
        var lista = new List<StatusMensagem>();
        using var doc = JsonDocument.Parse(corpo);
        if (!doc.RootElement.TryGetProperty("entry", out var entradas) || entradas.ValueKind != JsonValueKind.Array) return lista;
        foreach (var entrada in entradas.EnumerateArray())
        {
            if (!entrada.TryGetProperty("changes", out var mudancas) || mudancas.ValueKind != JsonValueKind.Array) continue;
            foreach (var mudanca in mudancas.EnumerateArray())
            {
                if (!mudanca.TryGetProperty("value", out var valor) || !valor.TryGetProperty("statuses", out var statuses)
                    || statuses.ValueKind != JsonValueKind.Array) continue;
                foreach (var s in statuses.EnumerateArray())
                {
                    int? codigo = null; string? titulo = null, detalhe = null;
                    if (s.TryGetProperty("errors", out var erros) && erros.ValueKind == JsonValueKind.Array && erros.GetArrayLength() > 0)
                    {
                        var e = erros[0];
                        if (e.TryGetProperty("code", out var c) && c.TryGetInt32(out var n)) codigo = n;
                        titulo = Texto(e, "title");
                        detalhe = e.TryGetProperty("error_data", out var d) ? Texto(d, "details") : null;
                    }
                    lista.Add(new StatusMensagem(Texto(s, "id") ?? "?", Texto(s, "status") ?? "?",
                        Mascarar(Texto(s, "recipient_id")), codigo, titulo, detalhe, Momento(Texto(s, "timestamp"))));
                }
            }
        }
        return lista;
    }

    // A Meta manda o horário em segundos Unix, como texto.
    private static DateTime? Momento(string? unix) =>
        long.TryParse(unix, out var seg) ? DateTimeOffset.FromUnixTimeSeconds(seg).UtcDateTime : null;

    // Só os 4 últimos dígitos no log (LGPD).
    public static string Mascarar(string? numero) =>
        string.IsNullOrEmpty(numero) ? "?" : numero.Length <= 4 ? "****" : "****" + numero[^4..];

    private static string? Texto(JsonElement e, string nome) =>
        e.TryGetProperty(nome, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static bool Iguais(string a, string b) =>
        CryptographicOperations.FixedTimeEquals(SHA256.HashData(Encoding.UTF8.GetBytes(a)), SHA256.HashData(Encoding.UTF8.GetBytes(b)));
}
