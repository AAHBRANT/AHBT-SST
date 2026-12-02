using AAHBRANT.SST.Application.Common.Interfaces;
using MediatR;

namespace AAHBRANT.SST.Application.Tests.TestSupport;

// IMediator controlado pelo teste: a função recebe a requisição e devolve a resposta.
public sealed class MediatorSimulado : IMediator
{
    private readonly Func<object, object?> _responder;
    public List<object> Requisicoes { get; } = new();

    public MediatorSimulado(Func<object, object?> responder) => _responder = responder;

    public Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default)
    {
        Requisicoes.Add(request);
        return Task.FromResult((TResponse)_responder(request)!);
    }

    public Task<object?> Send(object request, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    public Task Send<TRequest>(TRequest request, CancellationToken cancellationToken = default) where TRequest : IRequest => throw new NotSupportedException();
    public IAsyncEnumerable<TResponse> CreateStream<TResponse>(IStreamRequest<TResponse> request, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    public IAsyncEnumerable<object?> CreateStream(object request, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    public Task Publish(object notification, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    public Task Publish<TNotification>(TNotification notification, CancellationToken cancellationToken = default) where TNotification : INotification => throw new NotSupportedException();
}

public sealed class TelegramSimulado : ITelegramResumoService
{
    public List<string> Textos { get; } = new();
    public List<(byte[] Png, string Legenda)> Imagens { get; } = new();
    public List<(byte[] Arquivo, string Nome, string Legenda)> Documentos { get; } = new();
    public bool ImagemFunciona { get; init; } = true;
    public bool DocumentoFunciona { get; init; } = true;
    public bool LancarExcecao { get; init; }

    // Grupo de resumos dedicado (Telegram:ResumoChatId próprio). Os testes do confronto partem de um destino dedicado.
    public bool DestinoDedicadoParaResumo { get; init; } = true;

    public Task EnviarAsync(string mensagem, CancellationToken ct = default)
    {
        if (LancarExcecao) throw new InvalidOperationException("Telegram fora do ar");
        Textos.Add(mensagem);
        return Task.CompletedTask;
    }

    public Task<bool> EnviarImagemAsync(byte[] imagemPng, string legenda, CancellationToken ct = default)
    {
        if (LancarExcecao) throw new InvalidOperationException("Telegram fora do ar");
        if (!ImagemFunciona) return Task.FromResult(false);
        Imagens.Add((imagemPng, legenda));
        return Task.FromResult(true);
    }

    public Task<bool> EnviarFotoAsync(byte[] imagemJpeg, string legenda, CancellationToken ct = default) => Task.FromResult(true);

    public Task<bool> EnviarDocumentoAsync(byte[] arquivo, string nomeArquivo, string legenda, CancellationToken ct = default)
    {
        if (!DocumentoFunciona) return Task.FromResult(false);
        Documentos.Add((arquivo, nomeArquivo, legenda));
        return Task.FromResult(true);
    }
}

// Ponto do G-RH controlado pelo teste: registra cada consulta (por data) e devolve as entradas do dia.
public sealed class PontoGrhSimulado : IPontoGrhClient
{
    public List<DateOnly> Consultas { get; } = new();
    public Func<DateOnly, PontoDiaGrhResultado>? Responder { get; init; }
    public Exception? Falha { get; set; }

    public Task<PontoDiaGrhResultado> ListarEntradasDoDiaAsync(DateOnly data, CancellationToken ct = default)
    {
        Consultas.Add(data);
        if (Falha is not null) throw Falha;
        return Task.FromResult(Responder?.Invoke(data) ?? new PontoDiaGrhResultado(Array.Empty<EntradaPontoGrhDto>(), null));
    }
}

// Logger que guarda as mensagens já formatadas (para conferir que nada pessoal vai para o log).
public sealed class LoggerSimulado<T> : Microsoft.Extensions.Logging.ILogger<T>
{
    public List<(Microsoft.Extensions.Logging.LogLevel Nivel, string Mensagem, Exception? Excecao)> Registros { get; } = new();

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
    public bool IsEnabled(Microsoft.Extensions.Logging.LogLevel logLevel) => true;

    public void Log<TState>(Microsoft.Extensions.Logging.LogLevel logLevel, Microsoft.Extensions.Logging.EventId eventId, TState state,
        Exception? exception, Func<TState, Exception?, string> formatter) =>
        Registros.Add((logLevel, formatter(state, exception), exception));
}

public sealed class SininhoSimulado : INotificacaoTeamsService
{
    public List<(Guid UsuarioId, string Titulo, string? Descricao)> Enviadas { get; } = new();
    public HashSet<Guid> FalhaPara { get; } = new();

    public Task<bool> EnviarAsync(Guid usuarioId, string titulo, string? descricao, CancellationToken ct = default)
    {
        if (FalhaPara.Contains(usuarioId)) throw new InvalidOperationException("Usuário sem AzureAdObjectId.");
        Enviadas.Add((usuarioId, titulo, descricao));
        return Task.FromResult(true);
    }
}

// Troca a cultura da thread durante o teste por uma cultura "hostil" (separadores de data e hora diferentes de "/"
// e ":"), para provar que um texto não depende da cultura do servidor. Construída a partir da invariante: funciona
// também com DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1.
public sealed class CulturaHostil : IDisposable
{
    private readonly System.Globalization.CultureInfo _cultura = System.Globalization.CultureInfo.CurrentCulture;
    private readonly System.Globalization.CultureInfo _culturaUi = System.Globalization.CultureInfo.CurrentUICulture;

    public CulturaHostil()
    {
        var hostil = (System.Globalization.CultureInfo)System.Globalization.CultureInfo.InvariantCulture.Clone();
        hostil.DateTimeFormat.DateSeparator = "-";
        hostil.DateTimeFormat.TimeSeparator = ".";
        hostil.NumberFormat.NegativeSign = "~";
        System.Globalization.CultureInfo.CurrentCulture = hostil;
        System.Globalization.CultureInfo.CurrentUICulture = hostil;
    }

    public void Dispose()
    {
        System.Globalization.CultureInfo.CurrentCulture = _cultura;
        System.Globalization.CultureInfo.CurrentUICulture = _culturaUi;
    }
}
