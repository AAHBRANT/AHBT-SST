using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using AAHBRANT.SST.Application.Common.Interfaces;
using Microsoft.Extensions.Options;

namespace AAHBRANT.SST.Infrastructure.Integracao.WhatsApp;

public class WhatsAppOptions
{
    public string? Token { get; set; }
    public string? PhoneNumberId { get; set; }
    public string Versao { get; set; } = "v23.0";
}

public class WhatsAppCloudService : IWhatsAppService
{
    private readonly IHttpClientFactory _http;
    private readonly WhatsAppOptions _opcoes;

    public WhatsAppCloudService(IHttpClientFactory http, IOptions<WhatsAppOptions> opcoes)
    {
        _http = http;
        _opcoes = opcoes.Value;
    }

    public bool Configurado => !string.IsNullOrWhiteSpace(_opcoes.Token) && !string.IsNullOrWhiteSpace(_opcoes.PhoneNumberId);

    private string Base => $"https://graph.facebook.com/{_opcoes.Versao}/{_opcoes.PhoneNumberId}";

    private HttpClient Cliente()
    {
        var c = _http.CreateClient();
        c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _opcoes.Token);
        return c;
    }

    public async Task<string> EnviarMidiaAsync(byte[] arquivo, string tipoConteudo, string nomeArquivo, CancellationToken ct = default)
    {
        using var corpo = new MultipartFormDataContent();
        corpo.Add(new StringContent("whatsapp"), "messaging_product");
        var parte = new ByteArrayContent(arquivo);
        parte.Headers.ContentType = new MediaTypeHeaderValue(tipoConteudo);
        corpo.Add(parte, "file", nomeArquivo);
        var resposta = await Cliente().PostAsync($"{Base}/media", corpo, ct);
        using var json = await LerAsync(resposta, ct);
        return json.RootElement.GetProperty("id").GetString()!;
    }

    public async Task<string> EnviarModeloAsync(MensagemModeloWhatsApp m, CancellationToken ct = default)
    {
        var payload = MontarPayload(m);
        var conteudo = new StringContent(payload, Encoding.UTF8, "application/json");
        var resposta = await Cliente().PostAsync($"{Base}/messages", conteudo, ct);
        using var json = await LerAsync(resposta, ct);
        return json.RootElement.GetProperty("messages")[0].GetProperty("id").GetString()!;
    }

    public static string MontarPayload(MensagemModeloWhatsApp m)
    {
        var componentes = new List<object>();
        if (m.Cabecalho == TipoCabecalhoWhatsApp.Imagem)
            componentes.Add(new { type = "header", parameters = new object[] { new { type = "image", image = new { id = m.MidiaId } } } });
        else if (m.Cabecalho == TipoCabecalhoWhatsApp.Documento)
            componentes.Add(new { type = "header", parameters = new object[] { new { type = "document", document = new { id = m.MidiaId, filename = m.NomeDocumento } } } });
        componentes.Add(new { type = "body", parameters = m.ParametrosCorpo.Select(p => (object)new { type = "text", text = LimparParametro(p) }).ToArray() });
        if (m.ParametroBotaoUrl is not null)
            componentes.Add(new { type = "button", sub_type = "url", index = "0", parameters = new object[] { new { type = "text", text = m.ParametroBotaoUrl } } });

        return JsonSerializer.Serialize(new
        {
            messaging_product = "whatsapp",
            to = m.Destino.TrimStart('+'),
            type = "template",
            template = new { name = m.Modelo, language = new { code = "pt_BR" }, components = componentes },
        });
    }

    // A Meta recusa parâmetro com quebra de linha, tabulação ou mais de 4 espaços seguidos.
    public static string LimparParametro(string texto)
    {
        var s = texto.Replace("\r", " ").Replace("\n", " ").Replace("\t", " ");
        while (s.Contains("     ")) s = s.Replace("     ", "    ");
        return s.Trim();
    }

    private static async Task<JsonDocument> LerAsync(HttpResponseMessage resposta, CancellationToken ct)
    {
        var texto = await resposta.Content.ReadAsStringAsync(ct);
        if (!resposta.IsSuccessStatusCode)
        {
            var erro = texto;
            try
            {
                using var d = JsonDocument.Parse(texto);
                if (d.RootElement.TryGetProperty("error", out var e))
                    erro = $"{(e.TryGetProperty("code", out var c) ? c.ToString() : "?")}: {(e.TryGetProperty("message", out var msg) ? msg.GetString() : texto)}";
            }
            catch (JsonException) { }
            throw new InvalidOperationException($"WhatsApp recusou ({(int)resposta.StatusCode}) {erro}");
        }
        return JsonDocument.Parse(texto);
    }
}
