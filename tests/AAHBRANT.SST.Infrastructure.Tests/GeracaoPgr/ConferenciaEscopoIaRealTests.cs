using System.Diagnostics;
using System.Text.Json;
using AAHBRANT.SST.Application.GeracaoPgr;
using AAHBRANT.SST.Infrastructure.Integracao.SuporteIa;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace AAHBRANT.SST.Infrastructure.Tests.GeracaoPgr;

// Conferência manual com a IA real, sem banco. Só roda quando ESCOPO_IA_TEXTO, ESCOPO_IA_RASCUNHO, ESCOPO_IA_SAIDA e
// ESCOPO_IA_SEGREDOS (secrets.json com Claude:ApiKey) estão definidos; nunca roda no CI e nunca grava a chave.
public class ConferenciaEscopoIaRealTests
{
    private sealed class Fabrica : IHttpClientFactory { public HttpClient CreateClient(string name) => new(); }

    [Fact]
    public async Task PropostaReal()
    {
        static string? Var(string n) => Environment.GetEnvironmentVariable(n);
        if (Var("ESCOPO_IA_TEXTO") is not { Length: > 0 } arquivoTexto) return;

        using var segredos = JsonDocument.Parse(File.ReadAllText(Var("ESCOPO_IA_SEGREDOS")!));
        string? Segredo(string n) => segredos.RootElement.TryGetProperty(n, out var v) ? v.GetString() : null;
        var chat = new ClaudeChatJsonCliente(new Fabrica(), Options.Create(new AzureOpenAiOptions()),
            Options.Create(new ClaudeOptions { ApiKey = Segredo("Claude:ApiKey"), WorkspaceId = Segredo("Claude:WorkspaceId") }),
            NullLogger<ClaudeChatJsonCliente>.Instance);
        var ia = new ClaudeConferenciaEscopo(chat);

        var texto = File.ReadAllText(arquivoTexto);
        var e = JsonSerializer.Deserialize<EstruturaGeracaoPgr>(File.ReadAllText(Var("ESCOPO_IA_RASCUNHO")!), new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        ConferenciaEscopo.GarantirPerguntasPadrao(e);

        var relogio = Stopwatch.StartNew();
        var fatos = await ia.ExtrairFatosAsync(texto, CancellationToken.None);
        var segundosFatos = relogio.Elapsed.TotalSeconds;
        var r = await ia.CompararAsync(PendenciasGeracaoPgr.AtividadesDaEap(e), e.Lacunas, fatos, CancellationToken.None);
        var segundosTotal = relogio.Elapsed.TotalSeconds;
        var novas = ConferenciaEscopo.Juntar(e, "proposta", texto, fatos, r);

        File.WriteAllText(Var("ESCOPO_IA_SAIDA")!, JsonSerializer.Serialize(new
        {
            segundosFatos, segundosTotal, novas, fatos, e.Lacunas, e.ForaDoEscopo,
            Detalhes = e.Itens.Where(i => i.Detalhe != null).Select(i => new { i.Codigo, i.Nome, i.Detalhe }),
        }, new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
        Assert.NotEmpty(fatos);
    }
}
