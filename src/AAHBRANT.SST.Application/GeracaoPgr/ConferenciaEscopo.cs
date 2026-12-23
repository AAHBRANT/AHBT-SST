using System.Text;
using AAHBRANT.SST.Application.Common;
using AAHBRANT.SST.Application.Common.Interfaces;
using FluentValidation;
using MediatR;

namespace AAHBRANT.SST.Application.GeracaoPgr;

// Conferência de escopo do passo 2 (22/12/2026). A EAP costuma vir do cronograma, que não cita apoio, equipamentos,
// terceiros nem serviços agrupados num nome só; o PGR saía sem eles e sem aviso. Duas fontes de perguntas:
// - Padrao: apoio que quase toda obra tem e a EAP não traz (regra fixa, sem IA);
// - Documento: o que a IA achou na proposta, contrato ou memorial e não achou na EAP, sempre com o trecho de origem.
// Nada entra sozinho: o técnico responde "Incluir" ou "Não se aplica", e pergunta aberta impede o envio para aprovação.
public class LacunaEscopo
{
    public const string Padrao = "Padrao";
    public const string DeDocumento = "Documento";
    public const string Pendente = "Pendente";
    public const string Incluida = "Incluida";
    public const string NaoSeAplica = "NaoSeAplica";

    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..12];
    public string Origem { get; set; } = Padrao;
    // Serviço, Equipe, Equipamento ou Terceiro.
    public string Tipo { get; set; } = "Serviço";
    public string Nome { get; set; } = string.Empty;
    public string? Motivo { get; set; }
    public string? Documento { get; set; }
    public string? Trecho { get; set; }
    // O servidor achou o trecho no texto do documento. Falso = a tela pede para conferir no original.
    public bool TrechoConfirmado { get; set; }
    public List<string> Funcoes { get; set; } = new();
    public string Decisao { get; set; } = Pendente;
    // Item criado na estrutura quando a resposta é "Incluir".
    public string? CodigoItem { get; set; }
}

// O documento diz que está fora do contrato: só informa, para ninguém incluir por engano.
public class ForaDoEscopo
{
    public string Nome { get; set; } = string.Empty;
    public string? Documento { get; set; }
    public string? Trecho { get; set; }
    public bool TrechoConfirmado { get; set; }
}

public static class ConferenciaEscopo
{
    public const string PrefixoCodigo = "CE.";

    private record PerguntaPadrao(string Tipo, string Nome, string Motivo, string[] Termos, string[] Funcoes);

    // Termos já sem acento e em minúsculas: se um item usado da EAP contém algum, a pergunta não é feita.
    private static readonly PerguntaPadrao[] Perguntas =
    {
        new("Equipe", "Supervisão e apoio de campo", "Supervisores, segurança do trabalho, enfermagem, meio ambiente e qualidade circulam pelas frentes de obra.",
            new[] { "supervis", "ssma", "apoio de campo" }, new[] { "Supervisor de Obras", "Técnico de Segurança do Trabalho" }),
        new("Equipe", "Topografia de apoio à obra", "A equipe de topografia acompanha todas as frentes, não só a terraplenagem.",
            new[] { "topograf" }, new[] { "Topógrafo", "Auxiliar de Topógrafo" }),
        new("Equipe", "Controle tecnológico e ensaios", "Ensaios de solo e concreto expõem a equipe às frentes de obra.",
            new[] { "controle tecnologico", "ensaios" }, new[] { "Laboratorista" }),
        new("Equipamento", "Instalações elétricas provisórias e gerador", "Energia provisória e gerador trazem risco elétrico, ruído e combustível.",
            new[] { "gerador", "eletricas provisorias", "energia provisoria", "instalacoes provisorias" }, new[] { "Eletricista" }),
        new("Equipamento", "Abastecimento e lubrificação de máquinas", "Caminhão comboio e estoque de combustível trazem risco de incêndio e produto químico.",
            new[] { "comboio", "abastecimento de maquina", "abastecimento de combust", "lubrificacao" }, new[] { "Motorista de Caminhão Comboio" }),
        new("Equipamento", "Içamento de cargas (munck ou guindaste)", "Carga suspensa é risco grave e raramente aparece no cronograma.",
            new[] { "icamento", "munck", "guindaste", "grua" }, new[] { "Operador de Munck" }),
        new("Equipamento", "Montagem de andaimes e escoramentos", "Quem monta fica exposto à queda antes de a proteção existir.",
            new[] { "andaime", "escorament", "cimbrament" }, new[] { "Montador de Andaimes" }),
        new("Terceiro", "Concretagem com concreteira e bomba", "Caminhão betoneira e bomba-lança são de terceiros e circulam na obra.",
            new[] { "bombeamento", "concreteira", "concreto bombeado" }, Array.Empty<string>()),
        new("Terceiro", "Transporte de trabalhadores", "Ônibus e vans trazem risco de trajeto e de atropelamento no canteiro.",
            new[] { "transporte de pessoal", "transporte de trabalhador", "transporte coletivo" }, new[] { "Motorista" }),
        new("Terceiro", "Trabalho simultâneo com outras empresas", "Outra contratada na mesma área gera risco que não vem do serviço da AAHBRANT.",
            new[] { "simultane", "outras empresas" }, Array.Empty<string>()),
    };

    public static void GarantirPerguntasPadrao(EstruturaGeracaoPgr e)
    {
        var usados = e.Itens.Where(i => i.Usar).Select(i => FuncaoSstClassifier.Normalizar($"{i.Nome} {i.Detalhe}")).ToList();
        foreach (var p in Perguntas)
        {
            if (e.Lacunas.Any(l => l.Origem == LacunaEscopo.Padrao && l.Nome == p.Nome)) continue;
            if (usados.Any(n => p.Termos.Any(n.Contains))) continue;
            e.Lacunas.Add(new LacunaEscopo { Tipo = p.Tipo, Nome = p.Nome, Motivo = p.Motivo, Funcoes = p.Funcoes.ToList() });
        }
    }

    // Deixa a estrutura igual às respostas: "Incluir" cria o item; mudar para "Não se aplica" o retira. Item que já está
    // num GHE não some por aqui (levaria riscos revisados junto): a resposta volta a "Incluir" até sair do GHE.
    public static void AplicarDecisoes(EstruturaGeracaoPgr e)
    {
        var noGhe = e.Ghes.SelectMany(g => g.Atividades.Select(a => a.CodigoEap)).ToHashSet();
        foreach (var l in e.Lacunas)
        {
            var item = l.CodigoItem is null ? null : e.Itens.FirstOrDefault(i => i.Codigo == l.CodigoItem);
            if (l.Decisao != LacunaEscopo.Incluida)
            {
                if (item is null) { l.CodigoItem = null; continue; }
                if (!noGhe.Contains(item.Codigo))
                {
                    e.Itens.Remove(item);
                    l.CodigoItem = null;
                    continue;
                }
                l.Decisao = LacunaEscopo.Incluida;
            }
            if (item is null)
            {
                item = new ItemEapGerado { Codigo = ProximoCodigo(e), Nivel = 2, Manual = true };
                e.Itens.Add(item);
                l.CodigoItem = item.Codigo;
                item.Nome = l.Nome;
            }
            item.Usar = true;
            item.FuncoesPrevistas = l.Funcoes.Count == 0 ? null : l.Funcoes.ToList();
        }
    }

    private static string ProximoCodigo(EstruturaGeracaoPgr e)
    {
        var usados = e.Itens.Select(i => i.Codigo).Concat(e.Lacunas.Select(l => l.CodigoItem ?? "")).ToHashSet();
        var n = 1;
        while (usados.Contains($"{PrefixoCodigo}{n}")) n++;
        return $"{PrefixoCodigo}{n}";
    }

    public static string? Pendencia(EstruturaGeracaoPgr e)
    {
        var n = e.Lacunas.Count(l => l.Decisao == LacunaEscopo.Pendente);
        return n == 0 ? null : $"Conferência de escopo com {n} pergunta(s) sem resposta (passo 2).";
    }

    // Funções previstas nos itens incluídos que não estão no GHE deles. É aviso, não trava: a IA pode ter usado uma
    // função equivalente do cadastro.
    public static List<string> FuncoesPrevistasSemGhe(EstruturaGeracaoPgr e)
    {
        var faltam = new List<string>();
        foreach (var i in e.Itens.Where(i => i.Usar && i.FuncoesPrevistas is { Count: > 0 }))
        {
            var ghe = e.Ghes.FirstOrDefault(g => g.Atividades.Any(a => a.CodigoEap == i.Codigo));
            if (ghe is null) continue;
            var tem = ghe.Funcoes.Select(f => FuncaoSstClassifier.NormalizarCargo(f.Nome)).ToHashSet();
            foreach (var f in i.FuncoesPrevistas!.Where(f => !tem.Contains(FuncaoSstClassifier.NormalizarCargo(f))))
                faltam.Add($"{f} (GHE {ghe.Numero:00}, {i.Nome})");
        }
        return faltam.Distinct().ToList();
    }

    // Só letras e números, sem acento: pontuação e quebra de linha não atrapalham a procura do trecho.
    public static string Chave(string? texto)
    {
        var sb = new StringBuilder();
        foreach (var c in FuncaoSstClassifier.Normalizar(texto ?? string.Empty))
            if (char.IsLetterOrDigit(c)) sb.Append(c);
        return sb.ToString();
    }

    // Junta o resultado da IA à estrutura. Só entra o que aponta para um fato lido do documento; código de item que não
    // existe é ignorado e nome já perguntado (ou já na EAP) não se repete.
    public static int Juntar(EstruturaGeracaoPgr e, string documento, string textoDocumento, IReadOnlyList<FatoEscopoIa> fatos, ComparacaoEscopoIa r)
    {
        var chaveDocumento = Chave(textoDocumento);
        bool Confirmado(string? trecho) => Chave(trecho) is { Length: >= 8 } c && chaveDocumento.Contains(c);
        FatoEscopoIa? Fato(IReadOnlyList<int>? ids) =>
            (ids ?? Array.Empty<int>()).Where(i => i >= 0 && i < fatos.Count).Select(i => fatos[i])
                .OrderByDescending(f => Confirmado(f.Trecho)).FirstOrDefault();

        var nomes = e.Lacunas.Select(l => Chave(l.Nome)).Concat(e.Itens.Select(i => Chave(i.Nome))).ToHashSet();
        var novas = 0;
        foreach (var l in r.Lacunas)
        {
            if (Fato(l.Fatos) is not { } fato || string.IsNullOrWhiteSpace(l.Nome)) continue;
            var funcoes = l.Funcoes.Where(f => !string.IsNullOrWhiteSpace(f)).Select(f => f.Trim()).Distinct().ToList();

            // Prova de que uma pergunta padrão vale nesta obra: completa a pergunta em vez de abrir outra.
            var pergunta = e.Lacunas.FirstOrDefault(x => x.Id == l.Pergunta);
            if (pergunta is not null)
            {
                if (pergunta.Decisao != LacunaEscopo.Pendente || pergunta.Documento is not null) continue;
                pergunta.Documento = documento;
                pergunta.Trecho = fato.Trecho;
                pergunta.TrechoConfirmado = Confirmado(fato.Trecho);
                if (funcoes.Count > 0) pergunta.Funcoes = pergunta.Funcoes.Union(funcoes).ToList();
                continue;
            }
            if (!nomes.Add(Chave(l.Nome))) continue;
            e.Lacunas.Add(new LacunaEscopo
            {
                Origem = LacunaEscopo.DeDocumento, Tipo = l.Tipo, Nome = l.Nome.Trim(), Motivo = l.Motivo?.Trim(),
                Documento = documento, Trecho = fato.Trecho, TrechoConfirmado = Confirmado(fato.Trecho), Funcoes = funcoes,
            });
            novas++;
        }

        foreach (var d in r.Detalhes)
        {
            // Detalhe muda o que a IA avalia como risco: só entra com trecho que está mesmo no documento.
            if (Fato(d.Fatos) is not { } fato || !Confirmado(fato.Trecho) || string.IsNullOrWhiteSpace(d.Texto)) continue;
            foreach (var item in e.Itens.Where(i => d.Codigos.Contains(i.Codigo)))
            {
                var texto = d.Texto.Trim();
                if (item.Detalhe is not null && Chave(item.Detalhe).Contains(Chave(texto))) continue;
                var junto = string.IsNullOrWhiteSpace(item.Detalhe) ? texto : $"{item.Detalhe}; {texto}";
                if (junto.Length <= 600) item.Detalhe = junto;
            }
        }

        foreach (var x in r.ForaDoEscopo)
        {
            if (Fato(x.Fatos) is not { } fato || string.IsNullOrWhiteSpace(x.Nome)) continue;
            if (e.ForaDoEscopo.Any(y => Chave(y.Nome) == Chave(x.Nome))) continue;
            e.ForaDoEscopo.Add(new ForaDoEscopo { Nome = x.Nome.Trim(), Documento = documento, Trecho = fato.Trecho, TrechoConfirmado = Confirmado(fato.Trecho) });
        }

        if (!e.DocumentosConferidos.Contains(documento)) e.DocumentosConferidos.Add(documento);
        return novas;
    }
}

// Texto enxuto do documento de escopo: sem preços, sem linhas repetidas e sem abas ocultas.
public interface IExtratorTextoEscopo
{
    // Lança InvalidOperationException com mensagem para o usuário quando o formato não é suportado ou o texto é grande demais.
    string Extrair(byte[] conteudo, string nomeArquivo);
}

public interface IConferenciaEscopoIa
{
    // Serviços, equipes, equipamentos, terceiros e exclusões citados no documento, cada um com o trecho de onde saiu.
    Task<List<FatoEscopoIa>> ExtrairFatosAsync(string textoDocumento, CancellationToken ct);

    Task<ComparacaoEscopoIa> CompararAsync(IReadOnlyList<ItemEapGerado> itens, IReadOnlyList<LacunaEscopo> perguntas, IReadOnlyList<FatoEscopoIa> fatos, CancellationToken ct);
}

public record FatoEscopoIa(string Tipo, string Nome, string Trecho);
// Fatos são as posições na lista enviada. Pergunta é o Id de uma pergunta já aberta que o fato comprova.
public record LacunaIa(IReadOnlyList<int> Fatos, string Tipo, string Nome, string? Motivo, IReadOnlyList<string> Funcoes, string? Pergunta);
public record DetalheIa(IReadOnlyList<int> Fatos, IReadOnlyList<string> Codigos, string Texto);
public record ForaDoEscopoIa(IReadOnlyList<int> Fatos, string Nome);
public record ComparacaoEscopoIa(IReadOnlyList<LacunaIa> Lacunas, IReadOnlyList<DetalheIa> Detalhes, IReadOnlyList<ForaDoEscopoIa> ForaDoEscopo);

public record ConferirEscopoGeracaoPgrCommand(Guid Id, string NomeArquivo, byte[] Conteudo) : IRequest<ResultadoConferenciaEscopo>;

public record ResultadoConferenciaEscopo(int Novas, int Pendentes);

public class ConferirEscopoGeracaoPgrCommandValidator : AbstractValidator<ConferirEscopoGeracaoPgrCommand>
{
    public ConferirEscopoGeracaoPgrCommandValidator()
    {
        RuleFor(x => x.NomeArquivo).NotEmpty().MaximumLength(260);
        RuleFor(x => x.Conteudo).NotEmpty().WithMessage("Envie o documento de escopo.")
            .Must(c => c.Length <= 20 * 1024 * 1024).WithMessage("O arquivo deve ter no máximo 20 MB.");
    }
}

public class ConferirEscopoGeracaoPgrCommandHandler : IRequestHandler<ConferirEscopoGeracaoPgrCommand, ResultadoConferenciaEscopo>
{
    private readonly IAppDbContext _db;
    private readonly IExtratorTextoEscopo _extrator;
    private readonly IConferenciaEscopoIa _ia;

    public ConferirEscopoGeracaoPgrCommandHandler(IAppDbContext db, IExtratorTextoEscopo extrator, IConferenciaEscopoIa ia)
    {
        _db = db;
        _extrator = extrator;
        _ia = ia;
    }

    public async Task<ResultadoConferenciaEscopo> Handle(ConferirEscopoGeracaoPgrCommand request, CancellationToken ct)
    {
        var g = await SerializacaoGeracao.CarregarAsync(_db, request.Id, ct);
        SerializacaoGeracao.GarantirEditavel(g);
        var e = SerializacaoGeracao.Ler(g.EstruturaJson);
        if (e.Revisao is { Tipo: RevisaoGeracaoPgr.Periodica })
            throw new InvalidOperationException("A revisão periódica não muda o inventário. Para incluir serviços, abra uma revisão por mudança na obra.");

        var texto = _extrator.Extrair(request.Conteudo, request.NomeArquivo);
        if (string.IsNullOrWhiteSpace(texto))
            throw new InvalidOperationException("Não foi possível ler texto neste arquivo. Se for um PDF digitalizado (imagem), envie a versão com texto ou a planilha.");

        ConferenciaEscopo.GarantirPerguntasPadrao(e);
        List<FatoEscopoIa> fatos;
        ComparacaoEscopoIa r;
        try
        {
            fatos = await _ia.ExtrairFatosAsync(texto, ct);
            // Mesma lista que entra no PGR: o que está desmarcado não conta como coberto.
            r = fatos.Count == 0 ? new ComparacaoEscopoIa(Array.Empty<LacunaIa>(), Array.Empty<DetalheIa>(), Array.Empty<ForaDoEscopoIa>())
                : await _ia.CompararAsync(PendenciasGeracaoPgr.AtividadesDaEap(e), e.Lacunas.Where(l => l.Decisao == LacunaEscopo.Pendente).ToList(), fatos, ct);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new InvalidOperationException("A IA demorou demais para comparar este documento. Tente de novo ou divida o arquivo.");
        }
        if (fatos.Count == 0)
            throw new InvalidOperationException("A IA não encontrou serviços, equipes ou equipamentos neste arquivo. Envie a proposta, o contrato ou o memorial descritivo.");
        var novas = ConferenciaEscopo.Juntar(e, request.NomeArquivo, texto, fatos, r);

        g.EstruturaJson = SerializacaoGeracao.Gravar(e);
        await _db.SaveChangesAsync(ct);
        return new ResultadoConferenciaEscopo(novas, e.Lacunas.Count(l => l.Decisao == LacunaEscopo.Pendente));
    }
}
