using AAHBRANT.SST.Application.Common;
using System.Data;
using System.Globalization;
using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Application.Relatorios;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AAHBRANT.SST.Infrastructure.Integracao.Grh;

// Leitura direta do ponto (batida de ENTRADA) no banco do G-RH, para o confronto com a presença no DDS (Lista de
// Presença). Mesmo padrão de AsoGrhDbClient/AlojamentoGrhDbClient: somente SELECT, exceção clara se não configurado.
// Conexão: `GrhDb:PontoConnectionString` (usuário dedicado, GRANT só nas colunas lidas) quando preenchida; senão a
// `GrhDb:ConnectionString` compartilhada. NÃO entra no GrhDbPollingService: a consulta é feita na hora, por dia.
//
// Esquema confirmado no banco grh-hml (01/12/2026). Todas as colunas de data são nvarchar:
// - ponto_batidas: colaborador_id, cpf_solides, data ('yyyy-MM-dd'), data_entrada (ISO 8601 UTC), editada (bit),
//   sincronizado_em (ISO UTC). Saída, fotos, coordenadas, facial, NSR e nome NÃO são lidos.
// - ponto_resumo_diario: chega ao G-RH com atraso (dias); ausência da linha do dia = "sem informação", nunca erro.
// - ferias: só status APROVADA/AVISADA/CONCLUIDA com o dia entre gozo_inicio e gozo_fim.
// - afastamentos: só colaborador_id (para o CPF), inicio e fim. Nem o tipo é lido (minimização): qualquer afastamento
//   que cubra o dia vira "Afastado". Colunas de saúde (cid, médico, arquivo, observação) NUNCA são selecionadas.
//   fim nulo/vazio = afastamento em aberto.
// - ponto_batidas.data é a data de BRASÍLIA (confirmado no grh-hml em 01/12/2026); data_entrada é o instante UTC.
// Linha malformada é ignorada (com log de aviso só com contagens, sem CPF) para não derrubar o lote.
public class PontoGrhDbClient : IPontoGrhClient
{
    internal const int TimeoutComandoSegundos = 30;

    // Um único comando com vários result sets (uma ida ao banco). Todos os SELECTs de dado por colaborador são
    // filtrados pelo dia no SQL; só a posição da sincronização (MAX) não tem filtro de dia, por definição.
    // @dia é nvarchar(10) para casar com o tipo das colunas (sem conversão implícita).
    internal const string Sql = """
        SELECT c.cpf, b.cpf_solides, b.data_entrada, b.editada
        FROM ponto_batidas b
        LEFT JOIN colaboradores c ON c.id = b.colaborador_id
        WHERE b.data = @dia;

        SELECT c.cpf, f.gozo_inicio, f.gozo_fim, f.status
        FROM ferias f
        JOIN colaboradores c ON c.id = f.colaborador_id
        WHERE UPPER(LTRIM(RTRIM(f.status))) IN ('APROVADA', 'AVISADA', 'CONCLUIDA')
          AND LEFT(f.gozo_inicio, 10) <= @dia
          AND LEFT(f.gozo_fim, 10) >= @dia;

        SELECT c.cpf, a.inicio, a.fim
        FROM afastamentos a
        JOIN colaboradores c ON c.id = a.colaborador_id
        WHERE LEFT(a.inicio, 10) <= @dia
          AND (a.fim IS NULL OR LTRIM(RTRIM(a.fim)) = '' OR LEFT(a.fim, 10) >= @dia);

        SELECT c.cpf, r.minutos_previstos, r.falta, r.feriado
        FROM ponto_resumo_diario r
        JOIN colaboradores c ON c.id = r.colaborador_id
        WHERE r.data = @dia;

        SELECT MAX(sincronizado_em)
        FROM ponto_batidas
        WHERE sincronizado_em LIKE '[12][0-9][0-9][0-9]-[01][0-9]-[0-3][0-9]%';
        """;

    private static readonly HashSet<string> StatusFeriasValidos = new(StringComparer.OrdinalIgnoreCase)
    {
        "APROVADA", "AVISADA", "CONCLUIDA",
    };

    private readonly GrhDbOptions _opcoes;
    private readonly ILogger<PontoGrhDbClient> _logger;

    public PontoGrhDbClient(IOptions<GrhDbOptions> opcoes, ILogger<PontoGrhDbClient> logger)
    {
        _opcoes = opcoes.Value;
        _logger = logger;
    }

    public async Task<PontoDiaGrhResultado> ListarEntradasDoDiaAsync(DateOnly data, CancellationToken ct = default)
    {
        var connectionString = EscolherConnectionString(_opcoes);

        var batidas = new List<BatidaBruta>();
        var ferias = new List<FeriasBruta>();
        var afastamentos = new List<AfastamentoBruto>();
        var resumos = new List<ResumoBruto>();
        string? posicaoBruta = null;

        await using var conexao = new SqlConnection(connectionString);
        await conexao.OpenAsync(ct);

        await using var comando = new SqlCommand(Sql, conexao) { CommandTimeout = TimeoutComandoSegundos };
        comando.Parameters.Add(new SqlParameter("@dia", SqlDbType.NVarChar, 10)
        {
            Value = data.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        });

        await using (var leitor = await comando.ExecuteReaderAsync(ct))
        {
            while (await leitor.ReadAsync(ct))
                batidas.Add(new BatidaBruta(LerTexto(leitor, 0), LerTexto(leitor, 1), LerTexto(leitor, 2), LerBool(leitor, 3)));

            await leitor.NextResultAsync(ct);
            while (await leitor.ReadAsync(ct))
                ferias.Add(new FeriasBruta(LerTexto(leitor, 0), LerTexto(leitor, 1), LerTexto(leitor, 2), LerTexto(leitor, 3)));

            await leitor.NextResultAsync(ct);
            while (await leitor.ReadAsync(ct))
                afastamentos.Add(new AfastamentoBruto(LerTexto(leitor, 0), LerTexto(leitor, 1), LerTexto(leitor, 2)));

            await leitor.NextResultAsync(ct);
            while (await leitor.ReadAsync(ct))
                resumos.Add(new ResumoBruto(LerTexto(leitor, 0), LerInt(leitor, 1), LerBool(leitor, 2), LerBool(leitor, 3)));

            await leitor.NextResultAsync(ct);
            if (await leitor.ReadAsync(ct))
                posicaoBruta = LerTexto(leitor, 0);
        }

        var montagem = Montar(data, batidas, ferias, afastamentos, resumos);
        if (montagem.Ignoradas.Total > 0)
        {
            // Só contagens: nada de CPF, id de colaborador ou valor bruto no log.
            _logger.LogWarning(
                "Ponto G-RH {Dia}: linhas ignoradas por dado malformado — batidas {Batidas}, férias {Ferias}, afastamentos {Afastamentos}, resumos {Resumos}.",
                data.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                montagem.Ignoradas.Batidas, montagem.Ignoradas.Ferias,
                montagem.Ignoradas.Afastamentos, montagem.Ignoradas.Resumos);
        }

        var posicaoUtc = AnalisarInstanteUtc(posicaoBruta);
        return new PontoDiaGrhResultado(
            montagem.Entradas,
            posicaoUtc is { } p ? FusoBrasilia.ParaBrasilia(p) : null);
    }

    // ---------- Lógica pura (testável sem banco) ----------

    // GrhDb:PontoConnectionString quando preenchida; senão GrhDb:ConnectionString. A mensagem de erro cita só o nome
    // das chaves, nunca o valor.
    internal static string EscolherConnectionString(GrhDbOptions opcoes)
    {
        if (!string.IsNullOrWhiteSpace(opcoes.PontoConnectionString)) return opcoes.PontoConnectionString;
        if (!string.IsNullOrWhiteSpace(opcoes.ConnectionString)) return opcoes.ConnectionString;
        throw new InvalidOperationException(
            "GrhDb:PontoConnectionString e GrhDb:ConnectionString não configurados — leitura direta do ponto no banco do G-RH ainda não provisionada.");
    }

    internal record BatidaBruta(string? CpfColaborador, string? CpfSolides, string? DataEntrada, bool? Editada);

    internal record FeriasBruta(string? Cpf, string? GozoInicio, string? GozoFim, string? Status);

    internal record AfastamentoBruto(string? Cpf, string? Inicio, string? Fim);

    internal record ResumoBruto(string? Cpf, int? MinutosPrevistos, bool? Falta, bool? Feriado);

    internal record LinhasIgnoradas(int Batidas, int Ferias, int Afastamentos, int Resumos)
    {
        public int Total => Batidas + Ferias + Afastamentos + Resumos;
    }

    internal record Montagem(IReadOnlyList<EntradaPontoGrhDto> Entradas, LinhasIgnoradas Ignoradas);

    private sealed class AcumuladoCpf
    {
        public DateTime? PrimeiraEntradaUtc;
        public bool EntradaEditada;
        public bool EmFerias;
        public bool Afastado;
        public SituacaoDiaPonto? SituacaoResumo;
    }

    // Monta as linhas do dia, uma por CPF: com entrada (menor data_entrada do dia) e/ou com situação que explica a
    // ausência (férias, afastamento, feriado, folga, falta). CPF sem entrada e sem situação não entra no resultado.
    internal static Montagem Montar(
        DateOnly dia,
        IEnumerable<BatidaBruta> batidas,
        IEnumerable<FeriasBruta> ferias,
        IEnumerable<AfastamentoBruto> afastamentos,
        IEnumerable<ResumoBruto> resumos)
    {
        var porCpf = new Dictionary<string, AcumuladoCpf>(StringComparer.Ordinal);
        AcumuladoCpf Obter(string cpf) =>
            porCpf.TryGetValue(cpf, out var a) ? a : porCpf[cpf] = new AcumuladoCpf();

        int ignBatidas = 0, ignFerias = 0, ignAfast = 0, ignResumos = 0;

        foreach (var b in batidas)
        {
            var cpf = NormalizarCpf(b.CpfColaborador) ?? NormalizarCpf(b.CpfSolides);
            var entradaUtc = AnalisarInstanteUtc(b.DataEntrada);
            if (cpf is null || entradaUtc is null) { ignBatidas++; continue; }

            var acc = Obter(cpf);
            var editada = b.Editada == true;
            if (acc.PrimeiraEntradaUtc is null || entradaUtc < acc.PrimeiraEntradaUtc)
            {
                acc.PrimeiraEntradaUtc = entradaUtc;
                acc.EntradaEditada = editada;
            }
            else if (entradaUtc == acc.PrimeiraEntradaUtc)
            {
                acc.EntradaEditada |= editada;
            }
        }

        foreach (var f in ferias)
        {
            var cpf = NormalizarCpf(f.Cpf);
            var inicio = GrhSqlDateParser.AnalisarDia(f.GozoInicio);
            var fim = GrhSqlDateParser.AnalisarDia(f.GozoFim);
            if (cpf is null || inicio is null || fim is null) { ignFerias++; continue; }
            if (!StatusFeriasValidos.Contains(f.Status?.Trim() ?? string.Empty)) continue;
            if (dia < inicio || dia > fim) continue;
            Obter(cpf).EmFerias = true;
        }

        foreach (var a in afastamentos)
        {
            var cpf = NormalizarCpf(a.Cpf);
            var inicio = GrhSqlDateParser.AnalisarDia(a.Inicio);
            var emAberto = string.IsNullOrWhiteSpace(a.Fim);
            var fim = emAberto ? null : GrhSqlDateParser.AnalisarDia(a.Fim);
            if (cpf is null || inicio is null || (!emAberto && fim is null)) { ignAfast++; continue; }
            if (dia < inicio || (fim is { } f && dia > f)) continue;

            // Sem o tipo (não é lido): qualquer afastamento que cubra o dia é só "Afastado".
            Obter(cpf).Afastado = true;
        }

        foreach (var r in resumos)
        {
            var cpf = NormalizarCpf(r.Cpf);
            if (cpf is null) { ignResumos++; continue; }
            var situacao = SituacaoDoResumo(r);
            if (situacao is null) continue;
            var acc = Obter(cpf);
            acc.SituacaoResumo ??= situacao; // linha duplicada no resumo: vale a primeira
        }

        var entradas = new List<EntradaPontoGrhDto>(porCpf.Count);
        foreach (var (cpf, acc) in porCpf.OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            var situacao = DefinirSituacao(acc.EmFerias, acc.Afastado, acc.SituacaoResumo, acc.PrimeiraEntradaUtc is not null);
            if (acc.PrimeiraEntradaUtc is null && situacao == SituacaoDiaPonto.Desconhecida) continue;

            entradas.Add(new EntradaPontoGrhDto(
                Cpf: cpf,
                Data: dia,
                PrimeiraEntradaBrasilia: acc.PrimeiraEntradaUtc is { } utc ? FusoBrasilia.ParaBrasilia(utc) : null,
                EntradaEditada: acc.PrimeiraEntradaUtc is not null && acc.EntradaEditada,
                Situacao: situacao));
        }

        return new Montagem(entradas, new LinhasIgnoradas(ignBatidas, ignFerias, ignAfast, ignResumos));
    }

    // Precedência: Férias > Afastado > Feriado/Falta/Folga (resumo) > Trabalhado > Desconhecida.
    // SituacaoDiaPonto.AusenciaJustificada não é mais produzida (o tipo do afastamento não é lido).
    internal static SituacaoDiaPonto DefinirSituacao(
        bool emFerias, bool afastado, SituacaoDiaPonto? situacaoResumo, bool temEntrada)
    {
        if (emFerias) return SituacaoDiaPonto.Ferias;
        if (afastado) return SituacaoDiaPonto.Afastado;
        if (situacaoResumo is { } s) return s;
        return temEntrada ? SituacaoDiaPonto.Trabalhado : SituacaoDiaPonto.Desconhecida;
    }

    // feriado=1 -> Feriado; falta=1 -> Falta; minutos_previstos=0 -> Folga; senão, o resumo não define a situação.
    internal static SituacaoDiaPonto? SituacaoDoResumo(ResumoBruto r)
    {
        if (r.Feriado == true) return SituacaoDiaPonto.Feriado;
        if (r.Falta == true) return SituacaoDiaPonto.Falta;
        if (r.MinutosPrevistos == 0) return SituacaoDiaPonto.Folga;
        return null;
    }

    // CPF só com dígitos; aceita formatado ("123.456.789-01"). Nulo se não sobrar exatamente 11 dígitos.
    internal static string? NormalizarCpf(string? bruto)
    {
        if (string.IsNullOrWhiteSpace(bruto)) return null;
        var digitos = new string(bruto.Where(char.IsAsciiDigit).ToArray());
        return digitos.Length == 11 ? digitos : null;
    }

    // Instante ISO 8601 do G-RH (ex. "2026-12-01T11:00:00.000Z") como DateTime UTC. Sem fuso explícito, assume UTC
    // (é como o G-RH grava). Nunca usa o fuso da máquina. Nulo (sem lançar) se ilegível.
    // Não reutiliza GrhSqlDateParser.Analisar de propósito: ele usa DateTimeStyles.None, que converte "...Z" para o
    // fuso da máquina e trata texto sem fuso como hora local; aqui o resultado precisa ser sempre UTC. Os campos de
    // DIA civil (gozo, início/fim de afastamento) usam GrhSqlDateParser.AnalisarDia.
    internal static DateTime? AnalisarInstanteUtc(string? bruto)
    {
        if (string.IsNullOrWhiteSpace(bruto)) return null;
        return DateTime.TryParse(bruto.Trim(), CultureInfo.InvariantCulture,
            DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var utc)
            ? DateTime.SpecifyKind(utc, DateTimeKind.Utc)
            : null;
    }

    // Leitura crua e tolerante ao tipo físico da coluna (hoje nvarchar; se virar date/datetime/bit/int, não quebra).
    // A interpretação como dia ou instante fica com GrhSqlDateParser.AnalisarDia / AnalisarInstanteUtc.
    private static string? LerTexto(SqlDataReader leitor, int indice)
    {
        if (leitor.IsDBNull(indice)) return null;
        return leitor.GetValue(indice) switch
        {
            string s => s,
            DateTime dt => DateTime.SpecifyKind(dt, DateTimeKind.Utc).ToString("o", CultureInfo.InvariantCulture),
            DateTimeOffset dto => dto.UtcDateTime.ToString("o", CultureInfo.InvariantCulture),
            var v => Convert.ToString(v, CultureInfo.InvariantCulture),
        };
    }

    private static bool? LerBool(SqlDataReader leitor, int indice)
    {
        if (leitor.IsDBNull(indice)) return null;
        return leitor.GetValue(indice) switch
        {
            bool b => b,
            byte n => n != 0,
            short n => n != 0,
            int n => n != 0,
            long n => n != 0,
            string s => s.Trim() is "1" || s.Trim().Equals("true", StringComparison.OrdinalIgnoreCase),
            _ => null,
        };
    }

    private static int? LerInt(SqlDataReader leitor, int indice)
    {
        if (leitor.IsDBNull(indice)) return null;
        return leitor.GetValue(indice) switch
        {
            int n => n,
            short n => n,
            byte n => n,
            long n when n is >= int.MinValue and <= int.MaxValue => (int)n,
            decimal d when d is >= int.MinValue and <= int.MaxValue => (int)d,
            string s when int.TryParse(s.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) => n,
            _ => null,
        };
    }
}
