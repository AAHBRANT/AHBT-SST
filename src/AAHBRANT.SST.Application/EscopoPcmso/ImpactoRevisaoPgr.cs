using System.Text.Json;
using AAHBRANT.SST.Application.Common;
using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.EscopoPcmso;

// Revisão do PGR x PCMSO (30/11/2026). A cada troca de estrutura do PGR o sistema compara o que entra no PCMSO antes e
// depois. A comparação é por FUNÇÃO, porque o quadro de exames do PCMSO é por função: os riscos de uma função são os dos
// GHE em que ela está, e a renumeração de GHE entre revisões não conta como mudança. Entram só três coisas, as que mudam
// exame ou aptidão: função que entrou ou saiu, risco novo/retirado/com nível diferente e atividade crítica (altura,
// espaço confinado, eletricidade, movimentação de carga). Medidas, EPIs, plano de ação e textos não entram.

public record RetratoRiscoPcmso(string Perigo, string? Tipo, NivelRisco Nivel);

public record RetratoFuncaoPcmso(string Funcao, List<int> Ghes, List<RetratoRiscoPcmso> Riscos, List<string> Criticas);

public record RetratoPcmso(List<RetratoFuncaoPcmso> Funcoes);

public enum TipoMudancaFuncaoPcmso
{
    Entrou = 1,
    Saiu = 2,
}

public enum TipoMudancaRiscoPcmso
{
    Novo = 1,
    Retirado = 2,
    Nivel = 3,
}

public enum TipoMudancaCriticaPcmso
{
    Nova = 1,
    Retirada = 2,
}

// Função que entrou ou saiu leva junto os riscos e as atividades críticas dela, em vez de repetir cada um nas outras
// listas: para o PCMSO, função nova pede o quadro de exames inteiro.
public record MudancaFuncaoPcmso(TipoMudancaFuncaoPcmso Tipo, string Funcao, List<int> Ghes, List<string> Riscos, List<string> Criticas);

public record MudancaRiscoPcmso(
    TipoMudancaRiscoPcmso Tipo, string Perigo, string? TipoAgente, NivelRisco? NivelAntes, NivelRisco? NivelDepois, List<string> Funcoes, List<int> Ghes);

public record MudancaCriticaPcmso(TipoMudancaCriticaPcmso Tipo, string Atividade, List<string> Funcoes);

public record MudancasPcmso(List<MudancaFuncaoPcmso> Funcoes, List<MudancaRiscoPcmso> Riscos, List<MudancaCriticaPcmso> Criticas)
{
    public int Total => Funcoes.Count + Riscos.Count + Criticas.Count;

    public static MudancasPcmso Vazio => new(new(), new(), new());
}

public static class ImpactoRevisaoPgr
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static string Gravar<T>(T valor) => JsonSerializer.Serialize(valor, Json);

    public static RetratoPcmso LerRetrato(string? json) =>
        string.IsNullOrWhiteSpace(json) ? new RetratoPcmso(new()) : JsonSerializer.Deserialize<RetratoPcmso>(json, Json) ?? new RetratoPcmso(new());

    public static MudancasPcmso LerMudancas(string? json) =>
        string.IsNullOrWhiteSpace(json) ? MudancasPcmso.Vazio : JsonSerializer.Deserialize<MudancasPcmso>(json, Json) ?? MudancasPcmso.Vazio;

    private static string Chave(string s) => FuncaoSstClassifier.Normalizar(s);

    // Foto do que entra no PCMSO hoje, montada pelo mesmo escopo que vai para o médico (PGR vigente da obra).
    public static async Task<RetratoPcmso> CapturarAsync(IAppDbContext db, Guid obraId, CancellationToken ct)
    {
        var escopo = await new ObterEscopoPcmsoQueryHandler(db).Handle(new ObterEscopoPcmsoQuery(obraId), ct);
        return escopo is null ? new RetratoPcmso(new()) : Montar(escopo);
    }

    public static RetratoPcmso Montar(EscopoPcmsoDto escopo)
    {
        var funcoes = new List<RetratoFuncaoPcmso>();
        foreach (var grupo in escopo.Funcoes.GroupBy(f => Chave(f.Funcao)))
        {
            var nome = grupo.First().Funcao;
            var ghes = grupo.Select(f => f.GheNumero).Distinct().OrderBy(n => n).ToList();
            var riscos = escopo.Riscos.Where(r => ghes.Contains(r.GheNumero))
                .GroupBy(r => Chave(r.Perigo))
                .Select(g => g.OrderByDescending(r => r.Nivel).First())
                .Select(r => new RetratoRiscoPcmso(r.Perigo, r.Tipo, r.Nivel))
                .OrderBy(r => r.Perigo, StringComparer.CurrentCultureIgnoreCase).ToList();
            var criticas = escopo.AtividadesCriticas
                .Where(c => c.Funcoes.Any(f => Chave(f) == grupo.Key))
                .Select(c => c.Descricao).Distinct().OrderBy(d => d).ToList();
            funcoes.Add(new RetratoFuncaoPcmso(nome, ghes, riscos, criticas));
        }
        return new RetratoPcmso(funcoes.OrderBy(f => f.Funcao, StringComparer.CurrentCultureIgnoreCase).ToList());
    }

    public static MudancasPcmso Comparar(RetratoPcmso antes, RetratoPcmso depois)
    {
        var a = antes.Funcoes.GroupBy(f => Chave(f.Funcao)).ToDictionary(g => g.Key, g => g.First());
        var d = depois.Funcoes.GroupBy(f => Chave(f.Funcao)).ToDictionary(g => g.Key, g => g.First());

        var funcoes = new List<MudancaFuncaoPcmso>();
        foreach (var (k, f) in d.Where(x => !a.ContainsKey(x.Key)))
            funcoes.Add(new MudancaFuncaoPcmso(TipoMudancaFuncaoPcmso.Entrou, f.Funcao, f.Ghes,
                f.Riscos.OrderByDescending(r => r.Nivel).Select(r => r.Perigo).ToList(), f.Criticas));
        foreach (var (k, f) in a.Where(x => !d.ContainsKey(x.Key)))
            funcoes.Add(new MudancaFuncaoPcmso(TipoMudancaFuncaoPcmso.Saiu, f.Funcao, f.Ghes,
                f.Riscos.OrderByDescending(r => r.Nivel).Select(r => r.Perigo).ToList(), f.Criticas));

        // Riscos e atividades críticas só das funções que estão nas duas revisões.
        var riscos = new List<(TipoMudancaRiscoPcmso Tipo, string Chave, RetratoRiscoPcmso Risco, NivelRisco? Antes, NivelRisco? Depois, RetratoFuncaoPcmso Funcao)>();
        var criticas = new List<(TipoMudancaCriticaPcmso Tipo, string Atividade, string Funcao)>();
        foreach (var (k, novo) in d.Where(x => a.ContainsKey(x.Key)))
        {
            var velho = a[k];
            var ra = velho.Riscos.GroupBy(r => Chave(r.Perigo)).ToDictionary(g => g.Key, g => g.First());
            var rd = novo.Riscos.GroupBy(r => Chave(r.Perigo)).ToDictionary(g => g.Key, g => g.First());
            foreach (var (rk, r) in rd)
            {
                if (!ra.TryGetValue(rk, out var anterior)) riscos.Add((TipoMudancaRiscoPcmso.Novo, rk, r, null, r.Nivel, novo));
                else if (anterior.Nivel != r.Nivel) riscos.Add((TipoMudancaRiscoPcmso.Nivel, rk, r, anterior.Nivel, r.Nivel, novo));
            }
            foreach (var (rk, r) in ra.Where(x => !rd.ContainsKey(x.Key)))
                riscos.Add((TipoMudancaRiscoPcmso.Retirado, rk, r, r.Nivel, null, velho));

            foreach (var c in novo.Criticas.Except(velho.Criticas)) criticas.Add((TipoMudancaCriticaPcmso.Nova, c, novo.Funcao));
            foreach (var c in velho.Criticas.Except(novo.Criticas)) criticas.Add((TipoMudancaCriticaPcmso.Retirada, c, novo.Funcao));
        }

        var listaRiscos = riscos
            .GroupBy(r => (r.Tipo, r.Chave, r.Antes, r.Depois))
            .Select(g => new MudancaRiscoPcmso(g.Key.Tipo, g.First().Risco.Perigo, g.First().Risco.Tipo, g.Key.Antes, g.Key.Depois,
                g.Select(x => x.Funcao.Funcao).Distinct().OrderBy(n => n).ToList(),
                g.SelectMany(x => x.Funcao.Ghes).Distinct().OrderBy(n => n).ToList()))
            .OrderBy(r => r.Tipo).ThenByDescending(r => r.NivelDepois ?? r.NivelAntes).ThenBy(r => r.Perigo)
            .ToList();
        var listaCriticas = criticas
            .GroupBy(c => (c.Tipo, c.Atividade))
            .Select(g => new MudancaCriticaPcmso(g.Key.Tipo, g.Key.Atividade, g.Select(x => x.Funcao).Distinct().OrderBy(n => n).ToList()))
            .OrderBy(c => c.Tipo).ThenBy(c => c.Atividade).ToList();

        return new MudancasPcmso(
            funcoes.OrderBy(f => f.Tipo).ThenBy(f => f.Funcao, StringComparer.CurrentCultureIgnoreCase).ToList(), listaRiscos, listaCriticas);
    }

    // Grava o impacto de uma revisão do PGR que acabou de trocar a estrutura (chamar DEPOIS do SaveChanges da revisão).
    // "antes" é a foto tirada antes da troca. Se uma revisão anterior do PGR ainda está pendente no PCMSO, a comparação
    // parte da foto de antes dela: o PCMSO continua sem ver nenhuma das duas, e as mudanças se somam.
    // Primeira estrutura da obra (foto de antes vazia) não é revisão: nada é gravado.
    public static async Task<ImpactoPcmsoRevisaoPgr?> RegistrarAsync(
        IAppDbContext db, Guid obraId, Guid pgrId, RetratoPcmso antes, string? revisadoPor, CancellationToken ct)
    {
        var pendentes = await db.ImpactosPcmsoRevisaoPgr
            .Where(i => i.ObraId == obraId && i.Situacao == SituacaoImpactoPcmso.Pendente)
            .OrderBy(i => i.DataRevisaoPgrUtc).ToListAsync(ct);
        var baseComparacao = pendentes.Count > 0 ? LerRetrato(pendentes[0].RetratoAnteriorJson) : antes;
        if (baseComparacao.Funcoes.Count == 0) return null;

        var depois = await CapturarAsync(db, obraId, ct);
        var mudancas = Comparar(baseComparacao, depois);
        var agora = DateTime.UtcNow;
        foreach (var p in pendentes)
        {
            p.Situacao = SituacaoImpactoPcmso.Substituida;
            p.ResolvidoEmUtc = agora;
        }

        var numero = await db.PgrRevisoes.Where(r => r.PgrId == pgrId).Select(r => (int?)r.NumeroRevisao).MaxAsync(ct);
        var impacto = new ImpactoPcmsoRevisaoPgr
        {
            ObraId = obraId,
            PgrId = pgrId,
            NumeroRevisaoPgr = numero,
            DataRevisaoPgrUtc = agora,
            RevisadoPorNome = revisadoPor,
            RetratoAnteriorJson = Gravar(baseComparacao),
            RetratoNovoJson = Gravar(depois),
            MudancasJson = Gravar(mudancas),
            QuantidadeMudancas = mudancas.Total,
            Situacao = mudancas.Total > 0 ? SituacaoImpactoPcmso.Pendente : SituacaoImpactoPcmso.SemMudanca,
        };
        db.ImpactosPcmsoRevisaoPgr.Add(impacto);
        await db.SaveChangesAsync(ct);
        return impacto;
    }

    // Nova revisão do PCMSO (ou PCMSO novo) da obra: fecha as pendências de revisões do PGR feitas até a data dela.
    // Não grava: quem chama faz o SaveChanges.
    public static async Task ResolverPorRevisaoPcmsoAsync(IAppDbContext db, Guid? obraId, DateTime dataRevisaoPcmso, Guid? pcmsoRevisaoId, CancellationToken ct)
    {
        if (obraId is null) return;
        var limite = dataRevisaoPcmso.Date.AddDays(1);
        var pendentes = await db.ImpactosPcmsoRevisaoPgr
            .Where(i => i.ObraId == obraId && i.Situacao == SituacaoImpactoPcmso.Pendente && i.DataRevisaoPgrUtc < limite)
            .ToListAsync(ct);
        foreach (var p in pendentes)
        {
            p.Situacao = SituacaoImpactoPcmso.PcmsoRevisado;
            p.PcmsoRevisaoId = pcmsoRevisaoId;
            p.ResolvidoEmUtc = DateTime.UtcNow;
        }
    }
}

// Fila do parecer da IA: quem registra o impacto enfileira e o serviço em segundo plano da Api gera o parecer, para a
// aprovação do PGR não esperar a IA.
public interface IFilaParecerImpactoPcmso
{
    ValueTask EnfileirarAsync(Guid impactoId, CancellationToken ct = default);
}
