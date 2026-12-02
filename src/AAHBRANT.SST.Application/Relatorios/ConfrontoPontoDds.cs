using System.Text;
using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Domain.Enums;

namespace AAHBRANT.SST.Application.Relatorios;

// Confronto da batida de ENTRADA do ponto (G-RH/Solides) com a presença no DDS, exibido na Lista de Presença.
// Regra PURA: sem IO, sem relógio, sem logger. Todos os horários chegam já em Brasília e o CPF chega só como
// CpfHash (quem chama calcula o hash com ICpfHashService e descarta o CPF em texto).
// As listas de saída trazem só Nome e Matrícula: nunca o horário da batida nem o motivo de ausência.

// CalcularDdsAntesDoPonto: flag desligada por padrão, pendente de validação jurídica (DDS antes da jornada).
// LatenciaPontoMinutos: maior atraso entre a batida e a chegada dela ao G-RH (ver ConfrontoPontoOpcoes).
public record OpcoesConfrontoPonto(int ToleranciaMinutos = 10, bool CalcularDdsAntesDoPonto = false, int LatenciaPontoMinutos = 245)
{
    public static OpcoesConfrontoPonto Padrao { get; } = new();
}

// Dados do DDS do dia. FimDdsBrasilia = última assinatura de participante (nulo se ninguém assinou).
// Tipo: tipo do DDS semanal; quem chama usa Proprios quando o DDS diário não tem semanal (padrão da entidade).
// EncerradoEmBrasilia: fechamento do DDS; é a referência de "fim do DDS" para a atualização do ponto quando
// ninguém assinou.
public record DdsConfrontoPonto(DateTime? FimDdsBrasilia, TipoDdsSemanal Tipo, DateTime? EncerradoEmBrasilia = null)
{
    // Até quando o ponto precisa estar sincronizado (antes de somar a latência).
    public DateTime? ReferenciaDoPonto => FimDdsBrasilia ?? EncerradoEmBrasilia;
}

// Um trabalhador convocado (selecionado) ou candidato da obra. SelecionadoEmDdsNoDia / PresencaEmDdsNoDia valem
// para QUALQUER DDS da obra no dia. PresencaBrasilia = assinatura/biometria da presença, já em Brasília.
// CpfHash nulo = trabalhador sem CPF cadastrado (não há como cruzar com o ponto).
public record TrabalhadorConfrontoPonto(
    Guid TrabalhadorId,
    string Nome,
    string? Matricula,
    string? CpfHash,
    TipoVinculo Vinculo,
    bool SelecionadoEmDdsNoDia,
    bool PresencaEmDdsNoDia,
    DateTime? PresencaBrasilia,
    bool TecnicoResponsavel);

// Entrada do ponto já com o CPF trocado pelo CpfHash (mapeada a partir de EntradaPontoGrhDto).
public record EntradaPontoConfronto(
    string CpfHash,
    DateTime? PrimeiraEntradaBrasilia,
    bool EntradaEditada,
    SituacaoDiaPonto Situacao);

// Linhas das listas: só identificação. Sem horário da batida, sem motivo de ausência.
public record LinhaConfrontoPonto(string Nome, string? Matricula);

// ForaDaLista: a pessoa bateu ponto mas não foi selecionada em nenhum DDS da obra no dia.
public record LinhaPontoSemDds(string Nome, string? Matricula, bool ForaDaLista);

public record ConfrontoPontoResultado
{
    public IReadOnlyList<LinhaPontoSemDds> BateuPontoSemDds { get; init; } = Array.Empty<LinhaPontoSemDds>();
    public IReadOnlyList<LinhaConfrontoPonto> DdsSemPonto { get; init; } = Array.Empty<LinhaConfrontoPonto>();
    public IReadOnlyList<LinhaConfrontoPonto> ChegouAposDds { get; init; } = Array.Empty<LinhaConfrontoPonto>();

    // Só preenchida quando OpcoesConfrontoPonto.CalcularDdsAntesDoPonto = true.
    public IReadOnlyList<LinhaConfrontoPonto> DdsAntesDoPonto { get; init; } = Array.Empty<LinhaConfrontoPonto>();

    // Terceirizados e prestadores de serviço da obra: ficam fora das listas, só contados.
    public int TerceirosSemConfronto { get; init; }

    // Entradas com batida no dia cujo CpfHash não corresponde a nenhum Trabalhador cadastrado. É um número da
    // EMPRESA (o ponto não tem obra): fica no resultado e no log, nunca na imagem de uma obra.
    public int PontosSemCadastro { get; init; }

    // Próprios (CLT/estagiário) sem CPF no cadastro do SST: não há como cruzar com o ponto, então ficam fora das
    // listas (não viram "DDS sem ponto") e só são contados.
    public int SemCpfNoCadastro { get; init; }

    // Entradas editadas manualmente no G-RH entre as pessoas confrontadas (sinalizadas à parte).
    public int EntradasEditadas { get; init; }

    public bool Indisponivel { get; init; }
    public string? MotivoIndisponivel { get; init; }

    // "Ponto na posição de HH:mm": última sincronização do ponto vista no G-RH.
    public DateTime? PosicaoEmBrasilia { get; init; }
}

public static class ConfrontoPontoDds
{
    // Textos curtos e genéricos: nunca detalhe técnico (exceção, host, tabela) na legenda.
    public const string MotivoPontoForaDoAr = "Ponto indisponível no momento.";
    public const string MotivoSemBatidas = "Ponto do dia ainda sem batidas sincronizadas.";
    public const string MotivoPontoDesatualizado = "Ponto ainda não sincronizado até o fim do DDS.";
    // A montagem com o confronto falhou de forma persistente: a lista saiu sem ele (GerarListasDePresencaCommand).
    public const string MotivoFalhaNaMontagem = "Não foi possível montar o confronto com o ponto.";

    public static ConfrontoPontoResultado Indisponivel(string motivo) =>
        new() { Indisponivel = true, MotivoIndisponivel = motivo };

    // O ponto só serve para o confronto se a última sincronização já cobre o fim do DDS + a latência do G-RH.
    // Sem posição (nenhuma sincronização vista) = desatualizado. Sem referência de fim, não há o que exigir.
    public static bool PontoDesatualizado(DdsConfrontoPonto dds, DateTime? posicaoEmBrasilia, int latenciaMinutos)
    {
        if (posicaoEmBrasilia is not { } posicao) return true;
        return dds.ReferenciaDoPonto is { } fim && posicao < fim.AddMinutes(Math.Max(0, latenciaMinutos));
    }

    // Próprio = quem bate ponto no G-RH (Clt e Estagiario). Terceirizado, PrestadorServico e Autonomo não batem
    // ponto lá: ficam fora do confronto e só entram na contagem "sem confronto" (senão apareceriam sempre como
    // "DDS sem ponto" por engano).
    public static bool EhProprio(TipoVinculo vinculo) =>
        vinculo is TipoVinculo.Clt or TipoVinculo.Estagiario;

    // Situações em que o dia não era de trabalho (ou a ausência já está registrada): DDS sem ponto não é apontado.
    private static bool DiaSemObrigacaoDePonto(SituacaoDiaPonto s) =>
        s is SituacaoDiaPonto.Folga or SituacaoDiaPonto.Feriado or SituacaoDiaPonto.Ferias
            or SituacaoDiaPonto.Afastado or SituacaoDiaPonto.AusenciaJustificada or SituacaoDiaPonto.Falta;

    // trabalhadores: convocados/candidatos da OBRA. entradas: todas as entradas do dia (o ponto não tem obra).
    // cpfHashesCadastrados: CpfHash de todos os Trabalhadores do SST (de qualquer obra), para separar "batida de
    // alguém de outra obra" (ignorada) de "batida sem cadastro" (contada em PontosSemCadastro).
    public static ConfrontoPontoResultado Calcular(
        DdsConfrontoPonto dds,
        IReadOnlyCollection<TrabalhadorConfrontoPonto> trabalhadores,
        IReadOnlyCollection<EntradaPontoConfronto> entradas,
        IReadOnlySet<string> cpfHashesCadastrados,
        DateTime? posicaoEmBrasilia,
        OpcoesConfrontoPonto? opcoes = null)
    {
        opcoes ??= OpcoesConfrontoPonto.Padrao;

        // Nenhuma entrada no dia = ponto ainda não sincronizado; confrontar listaria todos os presentes como
        // "DDS sem ponto", o que seria falso. Sai como indisponível.
        if (entradas.Count == 0)
            return Indisponivel(MotivoSemBatidas) with { PosicaoEmBrasilia = posicaoEmBrasilia };

        // Ponto que ainda não chegou até o fim do DDS: quem fez o DDS e ainda não teve a batida sincronizada
        // apareceria como "DDS sem ponto" por engano.
        if (PontoDesatualizado(dds, posicaoEmBrasilia, opcoes.LatenciaPontoMinutos))
            return Indisponivel(MotivoPontoDesatualizado) with { PosicaoEmBrasilia = posicaoEmBrasilia };

        // Uma entrada por CpfHash: se vier repetida, vale a batida mais cedo; editada se qualquer uma foi editada.
        var porCpf = entradas
            .GroupBy(e => e.CpfHash, StringComparer.Ordinal)
            .ToDictionary(
                g => g.Key,
                g =>
                {
                    var primeira = g.OrderBy(e => e.PrimeiraEntradaBrasilia ?? DateTime.MaxValue).First();
                    return primeira with { EntradaEditada = g.Any(e => e.EntradaEditada) };
                },
                StringComparer.Ordinal);

        var hashesDaObra = trabalhadores.Where(t => t.CpfHash is not null).Select(t => t.CpfHash!).ToHashSet(StringComparer.Ordinal);
        var pontosSemCadastro = porCpf.Values.Count(e =>
            e.PrimeiraEntradaBrasilia is not null
            && !hashesDaObra.Contains(e.CpfHash)
            && !cpfHashesCadastrados.Contains(e.CpfHash));

        var avaliaSemDds = dds.Tipo is TipoDdsSemanal.Proprios or TipoDdsSemanal.ProprioseTerceirizados;
        var limiteChegada = dds.FimDdsBrasilia?.AddMinutes(opcoes.ToleranciaMinutos);

        var semDds = new List<(TrabalhadorConfrontoPonto T, bool ForaDaLista)>();
        var semPonto = new List<TrabalhadorConfrontoPonto>();
        var aposDds = new List<TrabalhadorConfrontoPonto>();
        var antesDoPonto = new List<TrabalhadorConfrontoPonto>();
        var terceiros = 0;
        var semCpf = 0;
        var editadas = 0;

        // Um trabalhador por Id (o chamador pode juntar convocados de mais de um DDS da obra no dia).
        foreach (var t in trabalhadores.GroupBy(t => t.TrabalhadorId).Select(g => g.First()))
        {
            if (t.TecnicoResponsavel) continue;
            if (!EhProprio(t.Vinculo))
            {
                terceiros++;
                continue;
            }

            // Sem CPF no cadastro do SST não há como achar a batida: contar à parte, nunca acusar "DDS sem ponto".
            if (t.CpfHash is null)
            {
                semCpf++;
                continue;
            }

            var entrada = porCpf.TryGetValue(t.CpfHash, out var e) ? e : null;
            var horaEntrada = entrada?.PrimeiraEntradaBrasilia;
            if (horaEntrada is not null && entrada!.EntradaEditada) editadas++;

            if (horaEntrada is { } hora)
            {
                if (!t.PresencaEmDdsNoDia)
                {
                    if (!avaliaSemDds) continue;
                    if (limiteChegada is { } limite && hora > limite) aposDds.Add(t);
                    else semDds.Add((t, !t.SelecionadoEmDdsNoDia));
                }
                else if (opcoes.CalcularDdsAntesDoPonto && t.PresencaBrasilia is { } presenca && presenca < hora)
                {
                    antesDoPonto.Add(t);
                }
                continue;
            }

            // Sem batida de entrada no dia.
            if (t.PresencaEmDdsNoDia && !DiaSemObrigacaoDePonto(entrada?.Situacao ?? SituacaoDiaPonto.Desconhecida))
                semPonto.Add(t);
        }

        return new ConfrontoPontoResultado
        {
            BateuPontoSemDds = Ordenar(semDds, x => x.T).Select(x => new LinhaPontoSemDds(x.T.Nome, x.T.Matricula, x.ForaDaLista)).ToList(),
            DdsSemPonto = Linhas(semPonto),
            ChegouAposDds = Linhas(aposDds),
            DdsAntesDoPonto = Linhas(antesDoPonto),
            TerceirosSemConfronto = terceiros,
            PontosSemCadastro = pontosSemCadastro,
            SemCpfNoCadastro = semCpf,
            EntradasEditadas = editadas,
            PosicaoEmBrasilia = posicaoEmBrasilia,
        };
    }

    private static IReadOnlyList<LinhaConfrontoPonto> Linhas(IEnumerable<TrabalhadorConfrontoPonto> itens) =>
        Ordenar(itens, t => t).Select(t => new LinhaConfrontoPonto(t.Nome, t.Matricula)).ToList();

    // Ordenação estável por nome sem acento e sem diferenciar maiúsculas; desempate pelo nome original, matrícula e
    // Id. Não usa comparador de cultura (pt-BR): ele depende de ICU e lança em servidor com globalização invariante.
    private static IEnumerable<T> Ordenar<T>(IEnumerable<T> itens, Func<T, TrabalhadorConfrontoPonto> trabalhador) =>
        itens.OrderBy(i => ChaveDeOrdenacao(trabalhador(i).Nome), StringComparer.OrdinalIgnoreCase)
            .ThenBy(i => trabalhador(i).Nome, StringComparer.Ordinal)
            .ThenBy(i => trabalhador(i).Matricula, StringComparer.Ordinal)
            .ThenBy(i => trabalhador(i).TrabalhadorId);

    // "Ângela" -> "Angela", "Conceição" -> "Conceicao". Tabela própria de letras acentuadas (português e vizinhos),
    // e não string.Normalize(FormD): sem ICU (DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1) a normalização não decompõe
    // os acentos. Marcas combinantes soltas (U+0300 a U+036F) também são descartadas.
    public static string ChaveDeOrdenacao(string nome)
    {
        var sb = new StringBuilder(nome.Length);
        foreach (var c in nome)
        {
            if (c is >= '̀' and <= 'ͯ') continue;
            var i = ComAcento.IndexOf(c);
            sb.Append(i >= 0 ? SemAcento[i] : c);
        }
        return sb.ToString();
    }

    private const string ComAcento = "ÁÀÂÃÄÅáàâãäåÉÈÊËéèêëÍÌÎÏíìîïÓÒÔÕÖóòôõöÚÙÛÜúùûüÇçÑñÝýÿ";
    private const string SemAcento = "AAAAAAaaaaaaEEEEeeeeIIIIiiiiOOOOOoooooUUUUuuuuCcNnYyy";
}
