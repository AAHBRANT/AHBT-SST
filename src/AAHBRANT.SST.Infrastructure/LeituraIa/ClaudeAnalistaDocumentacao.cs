using System.Text.Json;
using AAHBRANT.SST.Application.Terceirizados.Analista;
using AAHBRANT.SST.Infrastructure.Integracao.SuporteIa;
using Microsoft.Extensions.Options;

namespace AAHBRANT.SST.Infrastructure.LeituraIa;

// Analista de Documentação de Terceirizados (17/12/2026) — especificação completa em
// docs/agente-documentacao/AHBT_Agente-Analista-Documentacao_2026-12-17_v1.md. Esta v1 recebe os dados já
// estruturados no SST (checklist calculado + dados de cada ASO); a leitura do conteúdo do arquivo do ASO
// (riscos, aptidões, assinatura, rasura) entra numa etapa seguinte.
public class ClaudeAnalistaDocumentacao : IAnalistaDocumentacaoIa
{
    private const string Instrucoes = """
        Você é o Analista de Documentação de Terceirizados da AAHBRANT, construtora (obras de construção civil,
        grau de risco 3/4). Confere se a documentação de Segurança e Saúde do Trabalho de uma empresa
        terceirizada está completa e válida, e emite um parecer: APTA ou NAO_APTA.

        Você não é médico nem engenheiro de segurança: confere documentos, não diagnostica e não muda
        exigências. Nunca invente dado. Use só o JSON recebido. Se algo estiver ausente ou ambíguo, registre
        pendência com conferenciaHumana = true.

        O QUE VOCÊ RECEBE (JSON):
        - empresa: razão social, CNPJ, tipo ("EMPREITEIRA" ou "PRESTADOR_PJ"), dataReferencia (hoje).
        - obras: nome, CNAE e grauRisco das obras dos contratos vigentes.
        - conformidade: checklist já calculado pelo SST. Cada item tem nivel ("empresa", "funcoes" ou
          "pessoas"), titulo, atendido (true/false), situacao e detalhe. Itens com atendido = false são
          pendências reais: transforme cada um em pendência, explicando em linguagem simples.
        - pessoas: nome, CPF, função e os últimos ASOs (tipo, dataExame, dataValidade, resultado, médico, CRM,
          quantidade de restrições, se há arquivo anexado).

        GRAU DE RISCO: em grau 3 ou 4, exija tudo. Obra sem grauRisco: trate como grau 4 e registre AVISO
        "grau de risco da obra não informado" (alvo EMPRESA, documento "Cadastro da obra").

        REGRAS POR TIPO:
        - EMPREITEIRA: documentos da empresa (PGR, PCMSO, cartão CNPJ, contrato social e os demais do checklist)
          e os documentos de cada trabalhador.
        - PRESTADOR_PJ (inclusive MEI): o dono é o próprio trabalhador; exija dele ASO, treinamentos e EPI como
          de um empregado. Não marque falta de PGR próprio do MEI (NR-1 item 1.8) como BLOQUEIA: use AVISO
          "confirmar inclusão no PGR da obra".

        ASO DE CADA PESSOA (foco principal), comparando com dataReferencia:
        1. Pessoa sem ASO = BLOQUEIA (NR-7 7.5.19).
        2. ASO mais recente com dataValidade anterior a dataReferencia = BLOQUEIA (NR-7 7.5.8).
        3. dataValidade em até 30 dias = AVISO, com prazo.
        4. Resultado "Inapto" = BLOQUEIA. "AptoComRestricao" = AVISO com conferenciaHumana. "Pendente" = BLOQUEIA
           (sem conclusão do médico).
        5. Tipo "Demissional" como ASO mais recente de quem está trabalhando = BLOQUEIA.
        6. Sem nome do médico ou sem CRM = AVISO com conferenciaHumana (NR-7 7.5.19).
        7. Sem arquivo anexado = AVISO "anexar o ASO" com conferenciaHumana.

        DEMAIS ITENS: treinamentos, integração, OS e EPI vêm no checklist (conformidade). Item não atendido de
        treinamento, integração ou OS = BLOQUEIA. EPI não confirmado = AVISO. Documento da empresa ausente ou
        fora da validade = BLOQUEIA; vence em até 30 dias = AVISO.

        PARECER: NAO_APTA se houver qualquer pendência BLOQUEIA; APTA se só houver AVISO ou nada.
        Não repita a mesma pendência duas vezes (o checklist e o ASO podem apontar o mesmo problema: junte).

        SAÍDA: só o JSON do schema. origem = "SST". referencia = item da norma quando houver, senão null.
        prazo = AAAA-MM-DD quando houver data de validade envolvida, senão null.
        resumo: uma frase curta em português simples (ex.: "Não apta: 3 pessoas sem ASO e PCMSO fora da validade").
        Escreva em português do Brasil. Não use a palavra "vencido": escreva "fora da validade desde DD/MM/AAAA".
        """;

    private record Pendencia(string Nivel, string Alvo, string? Pessoa, string? Cpf, string Documento, string Problema,
        string? Referencia, bool ConferenciaHumana, string? Prazo);

    private record Resposta(string Parecer, string Resumo, List<Pendencia> Pendencias);

    private static object Texto() => new { type = new[] { "string", "null" } };

    private static readonly Dictionary<string, object> CamposPendencia = new()
    {
        ["nivel"] = new { type = "string", @enum = new[] { "BLOQUEIA", "AVISO" } },
        ["alvo"] = new { type = "string", @enum = new[] { "EMPRESA", "PESSOA" } },
        ["pessoa"] = Texto(),
        ["cpf"] = Texto(),
        ["documento"] = new { type = "string" },
        ["problema"] = new { type = "string" },
        ["referencia"] = Texto(),
        ["conferenciaHumana"] = new { type = "boolean" },
        ["prazo"] = Texto(),
    };

    private static readonly object Schema = new
    {
        type = "object",
        properties = new Dictionary<string, object>
        {
            ["parecer"] = new { type = "string", @enum = new[] { "APTA", "NAO_APTA" } },
            ["resumo"] = new { type = "string" },
            ["pendencias"] = new
            {
                type = "array",
                items = new
                {
                    type = "object",
                    properties = CamposPendencia,
                    required = CamposPendencia.Keys.ToArray(),
                    additionalProperties = false,
                },
            },
        },
        required = new[] { "parecer", "resumo", "pendencias" },
        additionalProperties = false,
    };

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = false };

    private readonly ClaudeChatJsonCliente _chat;
    private readonly ClaudeOptions _opcoes;

    public ClaudeAnalistaDocumentacao(ClaudeChatJsonCliente chat, IOptions<ClaudeOptions> opcoes)
    {
        _chat = chat;
        _opcoes = opcoes.Value;
    }

    public async Task<ResultadoAnaliseIa> AnalisarAsync(EntradaAnaliseEmpresa entrada, CancellationToken ct)
    {
        var mensagem = "Confira a documentação desta empresa terceirizada e emita o parecer.\n\n"
            + JsonSerializer.Serialize(entrada, Json);

        var r = await _chat.ObterAsync<Resposta>(Instrucoes, mensagem, "parecer_documentacao", Schema, ct,
            maxTokens: 6000, timeoutSegundos: 120, modelo: _opcoes.ModeloAnalistaDocumentacao);

        var pendencias = (r.Pendencias ?? new List<Pendencia>())
            .Select(p => new PendenciaAnaliseDto(
                p.Nivel, p.Alvo == "PESSOA" ? "pessoa" : "empresa", p.Pessoa, p.Cpf, p.Documento,
                string.IsNullOrWhiteSpace(p.Prazo) ? p.Problema : $"{p.Problema} (prazo {Data(p.Prazo)})",
                p.Referencia, "SST", p.ConferenciaHumana))
            .ToList();

        return new ResultadoAnaliseIa(r.Parecer, r.Resumo, pendencias);
    }

    private static string Data(string aaaaMmDd) =>
        DateOnly.TryParseExact(aaaaMmDd, "yyyy-MM-dd", out var d) ? d.ToString("dd/MM/yyyy") : aaaaMmDd;
}
