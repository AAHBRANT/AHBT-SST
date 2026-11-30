using System.Text;
using AAHBRANT.SST.Application.EscopoPcmso;

namespace AAHBRANT.SST.Infrastructure.Integracao.SuporteIa;

/// <summary>
/// Parecer da IA (Claude) sobre a revisão do PGR x PCMSO (30/11/2026): diz se as mudanças da revisão estão cobertas pelo
/// quadro de exames atual do PCMSO. Não define exame nem periodicidade (decisão do médico, NR-07) e nunca fecha a
/// pendência: quem fecha é a nova revisão do PCMSO ou o Engenheiro de Segurança.
/// </summary>
public class ClaudeParecerImpactoPcmso : IParecerImpactoPcmsoIa
{
    private readonly ClaudeChatJsonCliente _chat;

    public ClaudeParecerImpactoPcmso(ClaudeChatJsonCliente chat) => _chat = chat;

    private const string Instrucoes = """
        Você apoia o SESMT de uma construtora (AAHBRANT Engenharia) a decidir se uma revisão do PGR obriga a revisar o PCMSO
        da obra (NR-07). Recebe as mudanças da revisão do PGR (funções que entraram ou saíram, riscos novos, retirados ou com
        nível diferente, atividades críticas como altura e espaço confinado) e o quadro de exames atual do PCMSO por função.

        Decida se o quadro de exames atual COBRE as mudanças:
        - precisaRevisar = true quando alguma mudança não está coberta: função nova sem exames no quadro; agente novo
          (químico, físico, biológico) sem exame correspondente para a função; atividade crítica nova sem avaliação
          de aptidão prevista; nível de risco que subiu a ponto de a médica precisar reavaliar periodicidade.
        - precisaRevisar = false só quando todas as mudanças estão claramente cobertas pelo quadro atual (ex.: função
          nova num GHE cujos riscos já têm exames para ela; risco retirado; nível que baixou).
        Na dúvida, precisaRevisar = true.

        Regras:
        - NÃO sugira exames, periodicidades nem condutas médicas. Diga apenas o que está ou não coberto e por quê.
        - Cite as funções e os riscos pelo nome, como vieram. Não invente dados que não estão na mensagem.
        - texto: em português do Brasil, frases curtas, no máximo 6 itens começando com "- ". Primeiro o que não está
          coberto, depois o que está.
        - justificativa: só quando precisaRevisar = false. Texto corrido, formal, de 1 a 3 frases, que o Engenheiro de
          Segurança vai assinar como justificativa de que a revisão do PGR não afeta o PCMSO. Quando precisaRevisar = true,
          justificativa = null.
        Responda só com o JSON.
        """;

    private static readonly object Schema = new
    {
        type = "object",
        additionalProperties = false,
        required = new[] { "precisaRevisar", "texto", "justificativa" },
        properties = new
        {
            precisaRevisar = new { type = "boolean" },
            texto = new { type = "string" },
            justificativa = new { type = new[] { "string", "null" } },
        },
    };

    public async Task<ParecerImpactoPcmsoIa> GerarAsync(ContextoParecerImpactoPcmso c, CancellationToken ct)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"Obra: {c.Obra}");
        sb.AppendLine();
        sb.AppendLine("MUDANÇAS DA REVISÃO DO PGR");
        foreach (var f in c.Mudancas.Funcoes)
            sb.AppendLine($"- Função {(f.Tipo == TipoMudancaFuncaoPcmso.Entrou ? "ENTROU" : "SAIU")}: {f.Funcao} (GHE {string.Join(", ", f.Ghes)}). " +
                          $"Riscos: {Lista(f.Riscos)}. Atividades críticas: {Lista(f.Criticas)}.");
        foreach (var r in c.Mudancas.Riscos)
        {
            var o = r.Tipo switch
            {
                TipoMudancaRiscoPcmso.Novo => $"RISCO NOVO, nível {r.NivelDepois}",
                TipoMudancaRiscoPcmso.Retirado => $"RISCO RETIRADO (era {r.NivelAntes})",
                _ => $"NÍVEL MUDOU de {r.NivelAntes} para {r.NivelDepois}",
            };
            sb.AppendLine($"- {o}: {r.Perigo}{(r.TipoAgente is null ? "" : $" ({r.TipoAgente})")} — funções: {Lista(r.Funcoes)}.");
        }
        foreach (var cr in c.Mudancas.Criticas)
            sb.AppendLine($"- ATIVIDADE CRÍTICA {(cr.Tipo == TipoMudancaCriticaPcmso.Nova ? "NOVA" : "RETIRADA")}: {cr.Atividade} — funções: {Lista(cr.Funcoes)}.");

        sb.AppendLine();
        sb.AppendLine("QUADRO DE EXAMES ATUAL DO PCMSO (por função)");
        if (c.ExamesHoje.Count == 0) sb.AppendLine("(o PCMSO não tem quadro de exames cadastrado no sistema)");
        foreach (var g in c.ExamesHoje.GroupBy(e => e.Funcao).OrderBy(g => g.Key))
            sb.AppendLine($"- {g.Key}: {string.Join("; ", g.Select(e => e.PeriodicidadeMeses is { } m ? $"{e.Exame} ({m} meses)" : e.Exame))}");

        sb.AppendLine();
        sb.AppendLine("RISCOS DE CADA FUNÇÃO NO PGR REVISADO");
        foreach (var f in c.FuncoesHoje)
            sb.AppendLine($"- {f.Funcao} (GHE {string.Join(", ", f.Ghes)}): {string.Join("; ", f.Riscos.Select(r => $"{r.Perigo} [{r.Nivel}]"))}");

        var r2 = await _chat.ObterAsync<Resposta>(Instrucoes, sb.ToString(), "parecer_impacto_pcmso", Schema, ct, maxTokens: 2000, timeoutSegundos: 90);
        return new ParecerImpactoPcmsoIa(r2.PrecisaRevisar, r2.Texto ?? string.Empty, r2.Justificativa);
    }

    private static string Lista(IEnumerable<string> itens)
    {
        var l = itens.ToList();
        return l.Count == 0 ? "nenhum" : string.Join(", ", l);
    }

    private sealed record Resposta(bool PrecisaRevisar, string? Texto, string? Justificativa);
}
