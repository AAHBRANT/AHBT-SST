namespace AAHBRANT.SST.Application.Relatorios;

// Horários já convertidos para Brasília (o banco guarda UTC).
public record PresencaLinha(string Nome, string? Matricula, DateTime? AssinadoEm);

public record AusenteLinha(string Nome, string? Matricula, int FaltasSeguidas);

// Números do confronto que dependem do Id do trabalhador (calculados na montagem; a regra devolve só nome e
// matrícula). Alimentam os gráficos da imagem:
// BateramPonto = próprios (CLT/estagiário) da obra ou do DDS com entrada no ponto no dia;
// AusentesComPontoSemDds / AusentesQueChegaramDepois = quantos dos AUSENTES deste DDS estão nessas situações
// (subconjuntos de Ausentes, para a rosquinha somar exatamente o Total).
public record NumerosConfrontoPonto(int BateramPonto, int AusentesComPontoSemDds, int AusentesQueChegaramDepois);

// Dados da lista de presença de um DDS. Duração = da 1ª à última assinatura de participante (o tempo em que
// o DDS aconteceu de fato). O fechamento é mostrado à parte: pode acontecer bem depois do DDS, por causa das
// fotos de evidência. Confronto (opcional): confronto do ponto de entrada do G-RH com o DDS, só quando
// RelatorioPresenca:ConfrontoPonto:Habilitado=true; nulo = relatório exatamente como antes.
public record ListaPresencaDados(
    Guid DdsId,
    string Obra,
    DateTime DataDds,
    string? Tema,
    DateTime GeradoEm,
    int Total,
    IReadOnlyList<PresencaLinha> Presentes,
    IReadOnlyList<AusenteLinha> Ausentes,
    DateTime? PrimeiraAssinatura,
    DateTime? UltimaAssinatura,
    int? DuracaoMinutos,
    DateTime? FechadoEm,
    int? MinutosAteFechar,
    ConfrontoPontoResultado? Confronto = null,
    NumerosConfrontoPonto? NumerosConfronto = null,
    // Só no gatilho "após o fechamento": quantos outros DDS da mesma obra e dia ainda estavam em andamento quando a
    // lista saiu (passada a espera máxima, a lista não fica presa a um DDS irmão aberto). Só número, vai na legenda.
    int DdsEmAndamentoNaObra = 0)
{
    public int QuantidadePresentes => Presentes.Count;
}

// Gera a imagem (PNG) da lista de presença no padrão AAHBRANT. Implementação na Infrastructure (QuestPDF).
public interface IImagemListaPresencaService
{
    byte[] Gerar(ListaPresencaDados dados);
}

public static class FusoBrasilia
{
    private static readonly TimeZoneInfo Fuso = Obter();

    public static DateTime ParaBrasilia(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Fuso);

    // Horário de Brasília (sem Kind) para UTC, usado para filtrar no banco colunas gravadas em UTC.
    public static DateTime ParaUtc(DateTime brasilia) =>
        TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(brasilia, DateTimeKind.Unspecified), Fuso);

    public static DateTime Agora() => ParaBrasilia(DateTime.UtcNow);

    public static DateTime Hoje() => Agora().Date;

    private static TimeZoneInfo Obter()
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo"); }
        catch (TimeZoneNotFoundException) { return TimeZoneInfo.FindSystemTimeZoneById("E. South America Standard Time"); }
    }
}
