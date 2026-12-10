namespace AAHBRANT.SST.Application.Common;

// Fuso de Brasília para regras de negócio. O container roda em UTC: depois das 21h locais o UTC já
// virou o dia seguinte, então "hoje" para vencimento (ASO, treinamento, APR, PT, alertas) deve vir
// daqui, nunca de DateTime.UtcNow.Date. Timestamps de gravação/auditoria continuam em UTC.
public static class FusoBrasilia
{
    private static readonly TimeZoneInfo Fuso = Obter();

    // Relógio substituível só em testes; AsyncLocal isola testes rodando em paralelo.
    private static readonly AsyncLocal<Func<DateTime>?> RelogioUtc = new();

    public static DateTime UtcAgora() => RelogioUtc.Value?.Invoke() ?? DateTime.UtcNow;

    public static IDisposable FixarRelogioUtc(DateTime utc)
    {
        var anterior = RelogioUtc.Value;
        RelogioUtc.Value = () => utc;
        return new Restaurar(() => RelogioUtc.Value = anterior);
    }

    public static DateTime ParaBrasilia(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Fuso);

    // Horário de Brasília (sem Kind) para UTC, usado para filtrar no banco colunas gravadas em UTC.
    public static DateTime ParaUtc(DateTime brasilia) =>
        TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(brasilia, DateTimeKind.Unspecified), Fuso);

    public static DateTime Agora() => ParaBrasilia(UtcAgora());

    public static DateTime Hoje() => Agora().Date;

    private static TimeZoneInfo Obter()
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo"); }
        catch (TimeZoneNotFoundException) { return TimeZoneInfo.FindSystemTimeZoneById("E. South America Standard Time"); }
    }

    private sealed class Restaurar(Action acao) : IDisposable
    {
        public void Dispose() => acao();
    }
}
