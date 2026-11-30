namespace AAHBRANT.SST.Application.Tests.TestSupport;

// Relógio controlado pelo teste (sem pacote novo): parado num instante fixo e só anda quando o teste manda. Serve para provar
// limites exatos (>= contra >) das regras com tempo sem dormir e sem recuar datas gravadas no banco.
// Só o horário é controlado; temporizadores (CreateTimer) continuam os do sistema.
public sealed class RelogioDeTeste : TimeProvider
{
    // Instante padrão dos testes: 30/11/2026 12:00 UTC (09:00 em Brasília, longe da virada do dia).
    public static readonly DateTimeOffset InicioPadrao = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);

    private DateTimeOffset _agora;

    public RelogioDeTeste() : this(InicioPadrao) { }

    public RelogioDeTeste(DateTimeOffset inicio) => _agora = inicio.ToUniversalTime();

    public override DateTimeOffset GetUtcNow() => _agora;

    // Mesmo valor que o handler lê (_relogio.GetUtcNow().UtcDateTime), com Kind = Utc.
    public DateTime AgoraUtc => _agora.UtcDateTime;

    public void Avancar(TimeSpan quanto)
    {
        if (quanto < TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(quanto), "O relógio de teste só anda para frente.");
        _agora += quanto;
    }

    public void Definir(DateTimeOffset instante) => _agora = instante.ToUniversalTime();
}
