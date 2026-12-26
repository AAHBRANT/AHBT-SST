using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using AAHBRANT.SST.Application.GeracaoPgr;
using AAHBRANT.SST.Infrastructure.Integracao.SuporteIa;
using AAHBRANT.SST.Infrastructure.Tests.Assinatura;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace AAHBRANT.SST.Infrastructure.Tests.GeracaoPgr;

// 26/12/2026: a planilha de cotação de Caxitu estourou o limite da resposta única da comparação.
public class ComparacaoEscopoEmLotesTests
{
    private static readonly List<ItemEapGerado> Itens = new() { new() { Codigo = "01", Nome = "Terraplenagem" } };

    private static List<FatoEscopoIa> Fatos(int n) =>
        Enumerable.Range(0, n).Select(i => new FatoEscopoIa("Servico", $"Serviço {i:000}", $"trecho do serviço {i:000}")).ToList();

    // Cada fato vira uma lacuna. Acima de "maximo" fatos, a resposta vem cortada, como na homologação.
    private static (ClaudeConferenciaEscopo Ia, List<int> Lotes) Criar(int maximo, Func<string> consolidacao, Func<int, string>? nome = null)
    {
        var lotes = new List<int>();
        var fabrica = new HttpClientFactoryFalso(req =>
        {
            using var corpo = JsonDocument.Parse(req.Content!.ReadAsStringAsync().Result);
            var mensagem = corpo.RootElement.GetProperty("messages")[0].GetProperty("content").GetString()!;
            string texto, parada = "end_turn";
            if (mensagem.StartsWith("Perguntas (número")) texto = consolidacao();
            else
            {
                var numeros = Regex.Matches(mensagem, @"^(\d+) \| Servico", RegexOptions.Multiline).Select(m => int.Parse(m.Groups[1].Value)).ToList();
                lock (lotes) lotes.Add(numeros.Count);
                if (numeros.Count > maximo) (texto, parada) = ("{\"lacunas\":[", "max_tokens");
                else texto = JsonSerializer.Serialize(new
                {
                    lacunas = numeros.Select(n => new { fatos = new[] { n }, tipo = "Serviço", nome = nome?.Invoke(n) ?? $"Lacuna {n}", motivo = "m", funcoes = new[] { "Pedreiro" }, pergunta = "" }),
                    detalhes = Array.Empty<object>(),
                    foraDoEscopo = Array.Empty<object>(),
                });
            }
            var json = JsonSerializer.Serialize(new { stop_reason = parada, content = new[] { new { type = "text", text = texto } } });
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
        });
        var chat = new ClaudeChatJsonCliente(fabrica, Options.Create(new AzureOpenAiOptions()),
            Options.Create(new ClaudeOptions { ApiKey = "chave-de-teste" }), NullLogger<ClaudeChatJsonCliente>.Instance);
        return (new ClaudeConferenciaEscopo(chat), lotes);
    }

    private static Task<ComparacaoEscopoIa> Comparar(ClaudeConferenciaEscopo ia, int n) =>
        ia.CompararAsync(Itens, Array.Empty<LacunaEscopo>(), Fatos(n), CancellationToken.None);

    [Fact]
    public async Task MuitosFatos_VaoEmLotes_SemPerderNenhum()
    {
        var (ia, lotes) = Criar(50, () => """{"grupos":[]}""");

        var r = await Comparar(ia, 320);

        Assert.All(lotes, l => Assert.True(l <= 50));
        Assert.Equal(Enumerable.Range(0, 320), r.Lacunas.SelectMany(l => l.Fatos).Order());
    }

    [Fact]
    public async Task LoteCortadoPelaIa_DivideDeNovo_SemPerderNenhum()
    {
        var (ia, _) = Criar(13, () => """{"grupos":[]}""");

        var r = await Comparar(ia, 120);

        Assert.Equal(Enumerable.Range(0, 120), r.Lacunas.SelectMany(l => l.Fatos).Order());
    }

    [Fact]
    public async Task MesmoNomeEmLotesDiferentes_ViraUmaPergunta()
    {
        var (ia, _) = Criar(50, () => """{"grupos":[]}""", _ => "Operação de rolo");

        var r = await Comparar(ia, 120);

        Assert.Equal(120, Assert.Single(r.Lacunas).Fatos.Count);
    }

    [Fact]
    public async Task Consolidacao_JuntaSoOGrupo_EIgnoraNumeroInvalido()
    {
        var (ia, _) = Criar(50, () => """{"grupos":[{"numeros":[0,1,999],"nome":"Junto"},{"numeros":[1,2],"nome":"Repetido"}]}""");

        var r = await Comparar(ia, 60);

        Assert.Equal(59, r.Lacunas.Count);
        Assert.Equal(2, r.Lacunas.Single(l => l.Nome == "Junto").Fatos.Count);
        Assert.DoesNotContain(r.Lacunas, l => l.Nome == "Repetido");
    }

    [Fact]
    public async Task ConsolidacaoComFalha_MantemTodasAsPerguntas()
    {
        var (ia, _) = Criar(50, () => "isto não é json");

        Assert.Equal(60, (await Comparar(ia, 60)).Lacunas.Count);
    }
}
