using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using AAHBRANT.SST.Application.Cameras.Commands;
using AAHBRANT.SST.Infrastructure.Integracao.Cameras;
using AAHBRANT.SST.Infrastructure.Integracao.SuporteIa;
using AAHBRANT.SST.Infrastructure.Integracao.Telegram;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace AAHBRANT.SST.Infrastructure.Tests.Integracao;

// Política de novas tentativas do cliente do Claude (30/11/2026). Os padrões (PGR, PCMSO, Suporte IA, classificadores) não podem
// mudar: 3 tentativas para 429/5xx, espera do Retry-After SEM teto, tempo esgotado sem nova tentativa. A análise de EPI das
// câmeras usa um orçamento próprio: 20 s por tentativa, 2 tentativas, espera de até 5 s e prazo total de 45 s.
// As esperas entre tentativas são medidas pelo gancho Esperar (sem dormir).
public class ClaudeChatJsonClienteTentativasTests
{
    // Responde a sequência de status informada (o último se repete); "Pendurar" não responde até ser cancelado.
    private sealed class HandlerSequencia : HttpMessageHandler
    {
        private readonly Queue<HttpStatusCode> _status;
        private readonly HttpStatusCode _ultimo;
        public TimeSpan? RetryAfter { get; init; }
        public bool Pendurar { get; init; }
        // Corpo da resposta 200 (nulo = RespostaOk).
        public string? CorpoOk { get; init; }
        public int Chamadas { get; private set; }
        public bool RecebeuCancelamento { get; private set; }

        public HandlerSequencia(params HttpStatusCode[] status)
        {
            _status = new Queue<HttpStatusCode>(status);
            _ultimo = status.Length > 0 ? status[^1] : HttpStatusCode.OK;
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Chamadas++;
            if (Pendurar)
            {
                try
                {
                    await Task.Delay(Timeout.Infinite, ct);
                }
                catch (OperationCanceledException)
                {
                    RecebeuCancelamento = true;
                    throw;
                }
            }
            var status = _status.Count > 0 ? _status.Dequeue() : _ultimo;
            var resposta = new HttpResponseMessage(status)
            {
                Content = new StringContent(status == HttpStatusCode.OK ? CorpoOk ?? RespostaOk : "{\"erro\":\"temporario\"}"),
            };
            if (RetryAfter is { } espera) resposta.Headers.RetryAfter = new RetryConditionHeaderValue(espera);
            return resposta;
        }
    }

    private sealed class FabricaFalsa : IHttpClientFactory
    {
        private readonly HttpMessageHandler _handler;
        public FabricaFalsa(HttpMessageHandler handler) => _handler = handler;
        public HttpClient CreateClient(string name) => new(_handler, disposeHandler: false);
    }

    private sealed record Valor(int N);

    private static readonly string RespostaOk = JsonSerializer.Serialize(new
    {
        content = new object[] { new { type = "text", text = "{\"pessoas\":1,\"semCapacete\":0,\"semColete\":0,\"confianca\":\"alta\",\"n\":7}" } },
    });

    private static (ClaudeChatJsonCliente Cliente, List<TimeSpan> Esperas) Criar(HttpMessageHandler handler)
    {
        var esperas = new List<TimeSpan>();
        var cliente = new ClaudeChatJsonCliente(new FabricaFalsa(handler), Options.Create(new AzureOpenAiOptions()),
            Options.Create(new ClaudeOptions { ApiKey = "chave-de-teste" }), NullLogger<ClaudeChatJsonCliente>.Instance)
        {
            Esperar = (espera, _) =>
            {
                esperas.Add(espera);
                return Task.CompletedTask;
            },
        };
        return (cliente, esperas);
    }

    private static readonly object Schema = new { type = "object", properties = new { n = new { type = "integer" } } };

    // ---------- Política padrão (sem mudança) ----------

    [Fact]
    public async Task Padrao_503_TresTentativas_EsperaDoRetryAfterSemTeto()
    {
        var handler = new HandlerSequencia(HttpStatusCode.ServiceUnavailable) { RetryAfter = TimeSpan.FromSeconds(120) };
        var (cliente, esperas) = Criar(handler);

        await Assert.ThrowsAsync<InvalidOperationException>(() => cliente.ObterComUsoAsync<Valor>("s", "u", "x", Schema, default));

        Assert.Equal(3, handler.Chamadas);
        Assert.Equal(new[] { TimeSpan.FromSeconds(120), TimeSpan.FromSeconds(120) }, esperas);
    }

    [Fact]
    public async Task Padrao_429SemRetryAfter_Espera5sVezesATentativa()
    {
        var handler = new HandlerSequencia(HttpStatusCode.TooManyRequests);
        var (cliente, esperas) = Criar(handler);

        await Assert.ThrowsAsync<InvalidOperationException>(() => cliente.ObterAsync<Valor>("s", "u", "x", Schema, default));

        Assert.Equal(3, handler.Chamadas);
        Assert.Equal(new[] { TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(10) }, esperas);
    }

    [Fact]
    public async Task Padrao_SucessoNaTerceira_DevolveOValor()
    {
        var handler = new HandlerSequencia(HttpStatusCode.InternalServerError, HttpStatusCode.BadGateway, HttpStatusCode.OK);
        var (cliente, _) = Criar(handler);

        var (valor, _, _) = await cliente.ObterComUsoAsync<Valor>("s", "u", "x", Schema, default);

        Assert.Equal(7, valor.N);
        Assert.Equal(3, handler.Chamadas);
    }

    [Fact]
    public async Task Padrao_TempoEsgotado_NaoTentaDeNovo()
    {
        var handler = new HandlerSequencia { Pendurar = true };
        var (cliente, esperas) = Criar(handler);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => cliente.ObterComUsoAsync<Valor>("s", "u", "x", Schema, default, timeoutSegundos: 1));

        Assert.Equal(1, handler.Chamadas);
        Assert.Empty(esperas);
    }

    [Fact]
    public void Padrao_SaoTresTentativas()
        => Assert.Equal(3, ClaudeChatJsonCliente.MaxTentativasPadrao);

    // ---------- Parâmetros novos ----------

    [Fact]
    public async Task TempoEsgotado_ComNovaTentativaLigada_TentaDeNovoAteOMaximo()
    {
        var handler = new HandlerSequencia { Pendurar = true };
        var (cliente, esperas) = Criar(handler);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => cliente.ObterComUsoAsync<Valor>("s", "u", "x", Schema, default,
            timeoutSegundos: 1, maxTentativas: 2, esperaMaximaEntreTentativas: TimeSpan.FromSeconds(5), novaTentativaAposTempoEsgotado: true));

        Assert.Equal(2, handler.Chamadas);
        Assert.Equal(new[] { TimeSpan.FromSeconds(5) }, esperas);
    }

    [Fact]
    public void CalcularEspera_RespeitaOTeto_ESemTetoMantemORetryAfter()
    {
        Assert.Equal(TimeSpan.FromSeconds(120), ClaudeChatJsonCliente.CalcularEspera(TimeSpan.FromSeconds(120), 1, null));
        Assert.Equal(TimeSpan.FromSeconds(5), ClaudeChatJsonCliente.CalcularEspera(TimeSpan.FromSeconds(120), 1, TimeSpan.FromSeconds(5)));
        Assert.Equal(TimeSpan.FromSeconds(2), ClaudeChatJsonCliente.CalcularEspera(TimeSpan.FromSeconds(2), 1, TimeSpan.FromSeconds(5)));
        Assert.Equal(TimeSpan.FromSeconds(10), ClaudeChatJsonCliente.CalcularEspera(null, 2, null));
        Assert.Equal(TimeSpan.FromSeconds(5), ClaudeChatJsonCliente.CalcularEspera(null, 2, TimeSpan.FromSeconds(5)));
    }

    // ---------- Resposta cortada pelo limite de tokens ----------

    // 200 com stop_reason "max_tokens" e o JSON cortado no meio: mensagem amigável (não o erro de leitura do JSON) e nenhuma nova
    // tentativa (não é erro temporário). Comportamento atual, documentado e não alterado aqui: como a exceção sai antes da leitura
    // de "usage", os tokens desta resposta (que a Anthropic cobra) NÃO entram na conta de quem chamou (ObterComUsoAsync não devolve
    // nada; nas câmeras, FinalizarCameraAsync não soma esse consumo).
    [Fact]
    public async Task RespostaCortadaPorMaxTokens_MensagemAmigavel_UmaUnicaChamada()
    {
        var cortada = JsonSerializer.Serialize(new
        {
            content = new object[] { new { type = "text", text = "{\"pessoas\":1,\"semCapac" } },
            stop_reason = "max_tokens",
            usage = new { input_tokens = 1500, output_tokens = 3000 },
        });
        var handler = new HandlerSequencia(HttpStatusCode.OK) { CorpoOk = cortada };
        var (cliente, esperas) = Criar(handler);

        var erro = await Assert.ThrowsAsync<InvalidOperationException>(
            () => cliente.ObterComUsoAsync<Valor>("s", "u", "x", Schema, default));

        Assert.Equal("O documento é grande demais para a IA responder de uma vez e a resposta veio incompleta. "
            + "Divida o arquivo em partes menores e envie de novo.", erro.Message);
        Assert.Equal(1, handler.Chamadas);
        Assert.Empty(esperas);
    }

    // ---------- Modo câmeras (ClaudeAnalisadorEpiImagem) ----------

    [Fact]
    public void Cameras_Orcamento_CabeNoPrazoTotal_EAbaixoDos90sDoAgente()
    {
        Assert.Equal(20, ClaudeAnalisadorEpiImagem.TimeoutPorTentativaSegundos);
        Assert.Equal(2, ClaudeAnalisadorEpiImagem.MaxTentativas);
        Assert.Equal(TimeSpan.FromSeconds(5), ClaudeAnalisadorEpiImagem.EsperaMaximaEntreTentativas);
        Assert.Equal(TimeSpan.FromSeconds(45), ClaudeAnalisadorEpiImagem.PrazoTotalPadrao);

        var piorCasoIa = TimeSpan.FromSeconds(ClaudeAnalisadorEpiImagem.TimeoutPorTentativaSegundos * ClaudeAnalisadorEpiImagem.MaxTentativas)
            + ClaudeAnalisadorEpiImagem.EsperaMaximaEntreTentativas * (ClaudeAnalisadorEpiImagem.MaxTentativas - 1);
        Assert.True(piorCasoIa <= ClaudeAnalisadorEpiImagem.PrazoTotalPadrao);
        // IA + facial (TempoMaximoIdentificacaoFacial, 20 s) + Telegram (tempo limite das câmeras, 15 s) + banco (~5 s, sem constante
        // no código) abaixo da espera do agente (90 s). As duas primeiras parcelas vêm das constantes reais: mudar uma delas sem
        // rever o orçamento quebra este teste.
        var servidor = ClaudeAnalisadorEpiImagem.PrazoTotalPadrao
            + AnalisarQuadroCameraCommandHandler.TempoMaximoIdentificacaoFacial
            + TelegramResumoService.TempoLimiteCamerasPadrao
            + TimeSpan.FromSeconds(5);
        Assert.True(servidor < TimeSpan.FromSeconds(90));
    }

    [Fact]
    public async Task Cameras_503_DuasTentativas_EsperaLimitadaA5s()
    {
        var handler = new HandlerSequencia(HttpStatusCode.ServiceUnavailable) { RetryAfter = TimeSpan.FromSeconds(120) };
        var (cliente, esperas) = Criar(handler);
        var analisador = new ClaudeAnalisadorEpiImagem(cliente);

        await Assert.ThrowsAsync<InvalidOperationException>(() => analisador.AnalisarAsync(new byte[] { 0xFF, 0xD8, 1 }, default));

        Assert.Equal(2, handler.Chamadas);
        Assert.Equal(new[] { TimeSpan.FromSeconds(5) }, esperas);
    }

    [Fact]
    public async Task Cameras_503ESucessoNaSegunda_DevolveAAnalise()
    {
        var handler = new HandlerSequencia(HttpStatusCode.ServiceUnavailable, HttpStatusCode.OK);
        var (cliente, _) = Criar(handler);

        var resultado = await new ClaudeAnalisadorEpiImagem(cliente).AnalisarAsync(new byte[] { 0xFF, 0xD8, 1 }, default);

        Assert.Equal(1, resultado.Pessoas);
        Assert.Equal(2, handler.Chamadas);
    }

    [Fact]
    public async Task Cameras_PrazoTotalEstourado_CancelaELancaOperationCanceled()
    {
        var handler = new HandlerSequencia { Pendurar = true };
        var (cliente, _) = Criar(handler);
        var analisador = new ClaudeAnalisadorEpiImagem(cliente) { PrazoTotal = TimeSpan.FromMilliseconds(300) };
        var relogio = Stopwatch.StartNew();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => analisador.AnalisarAsync(new byte[] { 0xFF, 0xD8, 1 }, default));

        Assert.True(relogio.Elapsed < TimeSpan.FromSeconds(10), $"Demorou {relogio.Elapsed}.");
        Assert.True(handler.RecebeuCancelamento);
        // Cancelamento pelo prazo não gera nova tentativa (o token de quem chamou foi cancelado).
        Assert.Equal(1, handler.Chamadas);
    }
}
