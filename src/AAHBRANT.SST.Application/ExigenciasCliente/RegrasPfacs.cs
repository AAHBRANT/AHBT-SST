using System.Text.Json;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Domain.Enums;

namespace AAHBRANT.SST.Application.ExigenciasCliente;

// Conteúdo dos 14 itens do formulário BR-ST-RE-058 V.8. As listas de ferramentas, EPI, EPC e normas são texto
// com um item por linha, como no papel.
public class ConteudoPfacs
{
    public string EmpresaContratada { get; set; } = "AAHBRANT";
    public List<string> AtividadesCriticas { get; set; } = new();
    public List<PessoaPfacs> Participantes { get; set; } = new();
    public string Escopo { get; set; } = string.Empty;
    public string Turnos { get; set; } = string.Empty;
    public List<RecursoHumanoPfacs> RecursosHumanos { get; set; } = new();
    public List<ResponsavelPfacs> Responsaveis { get; set; } = new();
    public bool SemTerceiros { get; set; }
    public List<TerceiroPfacs> Terceiros { get; set; } = new();
    public string Premissas { get; set; } = string.Empty;
    public List<RiscoPfacs> RiscosPremissas { get; set; } = new();
    public List<EtapaPfacs> Etapas { get; set; } = new();
    public string FerramentasManuais { get; set; } = string.Empty;
    public string FerramentasEletricas { get; set; } = string.Empty;
    public string EquipamentosEspeciais { get; set; } = string.Empty;
    public string EquipamentosResgate { get; set; } = string.Empty;
    public string Epcs { get; set; } = string.Empty;
    public string Epis { get; set; } = string.Empty;
    public string Normas { get; set; } = string.Empty;
    public string PlanoEmergencia { get; set; } = string.Empty;
    public List<LiderancaPfacs> Liderancas { get; set; } = new();
    public string Comentarios { get; set; } = string.Empty;
    public AssinantePfacs Elaborador { get; set; } = new();
    public AssinantePfacs Aprovador { get; set; } = new();
    public AssinantePfacs AprovadorSst { get; set; } = new();
    public AssinantePfacs CienciaArea { get; set; } = new();
    public AssinantePfacs CienciaSst { get; set; } = new();
    public List<ExecutantePfacs> Executantes { get; set; } = new();
}

public class PessoaPfacs { public string Nome { get; set; } = ""; public string Empresa { get; set; } = ""; }
public class RecursoHumanoPfacs { public string Cargo { get; set; } = ""; public int Quantidade { get; set; } = 1; public string Empresa { get; set; } = ""; public string Horario { get; set; } = ""; }
public class ResponsavelPfacs { public string Nome { get; set; } = ""; public string Cargo { get; set; } = ""; public string Empresa { get; set; } = ""; public string Turno { get; set; } = ""; }
public class TerceiroPfacs { public string Nome { get; set; } = ""; public string Especialidade { get; set; } = ""; public string Comprovacao { get; set; } = ""; }
public class RiscoPfacs { public string Perigo { get; set; } = ""; public string Medidas { get; set; } = ""; }
public class EtapaPfacs { public string Titulo { get; set; } = ""; public string Passos { get; set; } = ""; public string Nota { get; set; } = ""; public List<RiscoPfacs> Riscos { get; set; } = new(); }
public class LiderancaPfacs { public string Momento { get; set; } = ""; public string Nomes { get; set; } = ""; public string Frequencia { get; set; } = ""; }
public class AssinantePfacs { public string Nome { get; set; } = ""; public string Cargo { get; set; } = ""; }
public class ExecutantePfacs { public Guid? TrabalhadorId { get; set; } public string Nome { get; set; } = ""; public string AreaEmpresa { get; set; } = ""; }

public record AtividadeCriticaPfacs(string Codigo, string Texto, TipoAnexoPfacs[] Anexos, string[] Normas);

// Passo = etapa do roteiro da tela (1 a 6), para o aviso levar direto ao lugar certo.
public record PendenciaPfacs(int Passo, string Texto);

public static class RegrasPfacs
{
    private const string NrAltura = "NR-35 – Trabalho em altura";
    private const string NrConstrucao = "NR-18 – Segurança e saúde no trabalho na indústria da construção";
    private const string PrAltura = "BR-ST-PR-011 – Trabalho em Altura";

    // Textos e ordem do formulário (p. 1 e 2). As normas são as citadas nos procedimentos do Anexo I.
    public static readonly IReadOnlyList<AtividadeCriticaPfacs> Atividades = new AtividadeCriticaPfacs[]
    {
        new("ANDAIME", "Trabalhos em altura com montagem, desmontagem e uso de andaimes.", [TipoAnexoPfacs.ProjetoAndaimeArt],
            [NrConstrucao, NrAltura, PrAltura, "BR-ST-NO-021 – Montagem, Desmontagem e Uso de Andaimes e Cadeira Suspensa"]),
        new("ESPACO_CONFINADO", "Espaços confinados apenas quando as atividades forem em silos de cimento, tremonhas, moinhos ou resfriador. Rotineira: moinhos (atividades de inspeção / limpeza de grelha / medição de carga).", [],
            ["NR-33 – Segurança e saúde nos trabalhos em espaços confinados"]),
        new("CORREIA", "Trabalho com correias transportadoras em atividades que necessitam da correia em movimento com retirada da proteção (alinhamento de correias, limpeza de correias nas quais tenham riscos de agarramento por proximidade).", [],
            ["NR-12 – Segurança no trabalho em máquinas e equipamentos", "BR-ST-PR-021 – Bloqueio Elétrico"]),
        new("ICAMENTO", "Içamento e movimentação de cargas com uso de equipamento de guindar (guindaste) com necessidade de plano de rigging, próximos a rede elétrica e/ou içamento de pessoas com uso de cestos suspensos (gaiola).", [TipoAnexoPfacs.PlanoRigging],
            ["NR-11 – Transporte, movimentação, armazenagem e manuseio de materiais", NrConstrucao, "BR-ST-PR-014 – Içamento e Movimentação de Carga"]),
        new("ESCAVACAO", "Escavação/remoção de materiais, quando ocorre diferença de nível maior que 1,20 m.", [],
            [NrConstrucao, "BR-ST-PR-016 – Atividades e Cuidados em Escavações"]),
        new("DEMOLICAO", "Demolição relacionada a toda obra civil (ex.: refratamento, torre de ciclone, ar terciário, paredes, muros, silos etc.).", [TipoAnexoPfacs.PlanoDemolicaoArt], [NrConstrucao]),
        new("CICLONE", "Desobstrução de torre de ciclone (inclui limpeza de ar terciário).", [], []),
        new("VALVULA_SILO", "Desobstrução das válvulas de extração dos silos (é sempre significativa, mesmo que tenha recursos para obstrução da saída incidental de material).", [], []),
        new("LIMPEZA_CICLONE", "Rotineira: limpeza de torre de ciclone.", [], []),
        new("RAPEL", "Atividades com acesso por rapel: atividade vertical praticada com uso de cordas e equipamentos adequados para as descidas de paredões e vãos livres.", [TipoAnexoPfacs.AncoragemArt, TipoAnexoPfacs.ControleCordas], [NrAltura, PrAltura]),
        new("TELHADO", "Atividades sobre telhados: trabalho em telhado que envolve atividades como inspeção, manutenção, limpeza e reparos.", [], [NrConstrucao, NrAltura, PrAltura]),
    };

    public static readonly string[] NormasComuns =
    {
        "NR-01 – Disposições gerais e gerenciamento de riscos ocupacionais",
        "NR-06 – Equipamento de Proteção Individual",
        "BR-ST-PR-002 – Autorização para Trabalhos",
        "BR-ST-PR-029 – Direito de Recusa",
        "BR-ST-NO-010 – PAE – Preparação e Atendimento a Emergências",
        "BR-ST-NO-012 – Atividades críticas significativas",
    };

    public static string RotuloAnexo(TipoAnexoPfacs t) => t switch
    {
        TipoAnexoPfacs.AncoragemArt => "Dimensionamento dos pontos de ancoragem com ART no CREA",
        TipoAnexoPfacs.ControleCordas => "Controle de cordas e acessórios de trabalho",
        TipoAnexoPfacs.PlanoRigging => "Plano de rigging ou plano de içamento",
        TipoAnexoPfacs.ProjetoAndaimeArt => "Projeto do andaime e pau de carga com ART no CREA",
        TipoAnexoPfacs.PlanoDemolicaoArt => "Plano de demolição NR-18 com ART no CREA",
        _ => "Outro anexo",
    };

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    public static ConteudoPfacs Ler(string? json) => string.IsNullOrWhiteSpace(json) ? new() : JsonSerializer.Deserialize<ConteudoPfacs>(json, Json) ?? new();
    public static string Gravar(ConteudoPfacs c) => JsonSerializer.Serialize(c, Json);

    // Um PFACS novo já abre com o que o formulário traz escrito: premissas do item 5 e os cinco momentos do item 10.
    public static ConteudoPfacs Inicial() => new()
    {
        Premissas = string.Join('\n',
            "Elaborar Plano de Atendimento a Emergência específico",
            "Realizar check-lists diários e inspeções de plataformas elevatórias, ferramentas manuais, ferramentas e extensões elétricas, caminhão guindauto, guindastes, cesto suspenso e seus acessórios, conforme aplicável",
            "Garantir inspeção elétrica e liberação identificada",
            "Elaborar PGRS – Plano de Gerenciamento de Resíduos Sólidos e seus Aspectos e Impactos Ambientais aplicáveis em toda a atividade"),
        Liderancas =
        {
            new() { Momento = "Liberação das documentações", Frequencia = "Diária" },
            new() { Momento = "Execução das atividades (Andamento)", Frequencia = "Integral" },
            new() { Momento = "Diagnoses de risco", Frequencia = "Diária" },
            new() { Momento = "OCS", Frequencia = "Diária" },
            new() { Momento = "ART", Frequencia = "Na Emissão" },
        },
    };

    public static IEnumerable<TipoAnexoPfacs> AnexosExigidos(ConteudoPfacs c) =>
        Atividades.Where(a => c.AtividadesCriticas.Contains(a.Codigo)).SelectMany(a => a.Anexos).Distinct();

    public static List<string> NormasSugeridas(IEnumerable<string> codigos)
    {
        var marcadas = codigos.ToHashSet();
        return Atividades.Where(a => marcadas.Contains(a.Codigo)).SelectMany(a => a.Normas).Concat(NormasComuns)
            .Distinct().OrderBy(n => n, StringComparer.Ordinal).ToList();
    }

    // O que ainda falta para o formulário sair completo. Não impede salvar nem imprimir: o PDF sai marcado como rascunho.
    public static List<PendenciaPfacs> Pendencias(Pfacs p, ConteudoPfacs c, IReadOnlyCollection<TipoAnexoPfacs> anexos)
    {
        var l = new List<PendenciaPfacs>();
        void Se(bool falta, int passo, string texto) { if (falta) l.Add(new(passo, texto)); }
        static bool V(string? t) => string.IsNullOrWhiteSpace(t);
        static bool Incompletos(IEnumerable<RiscoPfacs> r) => r.Any(x => V(x.Perigo) || V(x.Medidas));

        Se(V(p.Area), 1, "Informe a UGB / área.");
        Se(p.DataVencimento is null, 1, "Informe a data de vencimento.");
        Se(c.AtividadesCriticas.Count == 0, 1, "Marque ao menos uma atividade crítica.");
        foreach (var a in AnexosExigidos(c).Where(a => !anexos.Contains(a))) l.Add(new(1, $"Anexe: {RotuloAnexo(a)}."));

        Se(!c.Participantes.Any(x => !V(x.Nome)), 2, "Informe quem participou do planejamento.");
        Se(V(c.Escopo), 2, "Item 1: descreva o escopo da atividade.");
        Se(V(c.Turnos), 2, "Item 2: descreva os turnos de trabalho.");
        Se(c.RecursosHumanos.Count == 0 || c.RecursosHumanos.Any(x => V(x.Cargo) || x.Quantidade < 1 || V(x.Horario)), 2, "Item 2: complete função, quantidade e horário.");
        Se(c.Responsaveis.Count == 0 || c.Responsaveis.Any(x => V(x.Nome) || V(x.Cargo) || V(x.Turno)), 2, "Item 3: complete nome, cargo e turno dos responsáveis.");
        Se(!c.SemTerceiros && c.Terceiros.Count == 0, 2, "Item 4: informe os terceiros ou marque que não haverá.");
        Se(!c.SemTerceiros && c.Terceiros.Any(x => V(x.Nome) || V(x.Especialidade) || V(x.Comprovacao)), 2, "Item 4: complete a especialidade e a comprovação dos terceiros.");
        Se(!c.Executantes.Any(x => !V(x.Nome)), 2, "Item 14: escolha quem vai executar a atividade.");

        Se(V(c.Premissas), 3, "Item 5: informe as premissas básicas.");
        Se(c.RiscosPremissas.Count == 0 || Incompletos(c.RiscosPremissas), 3, "Item 5: complete os riscos e as medidas das premissas.");
        Se(c.Etapas.Count == 0, 3, "Item 5: cadastre as etapas da atividade.");
        for (var i = 0; i < c.Etapas.Count; i++)
        {
            var e = c.Etapas[i];
            Se(V(e.Titulo) || V(e.Passos), 3, $"Item 5: descreva a etapa {i + 1}.");
            Se(e.Riscos.Count == 0 || Incompletos(e.Riscos), 3, $"Item 5: complete os riscos e as medidas da etapa {i + 1}.");
        }

        Se(V(c.FerramentasManuais), 4, "Item 6: liste as ferramentas manuais ou escreva \"Não se aplica\".");
        Se(V(c.FerramentasEletricas), 4, "Item 6: liste as ferramentas elétricas ou escreva \"Não se aplica\".");
        Se(V(c.EquipamentosEspeciais), 4, "Item 6: liste os equipamentos especiais e móveis ou escreva \"Não se aplica\".");
        Se(V(c.EquipamentosResgate), 4, "Item 7: liste os equipamentos de resgate.");
        Se(V(c.Epcs), 4, "Item 7: liste os EPCs.");
        Se(V(c.Epis), 4, "Item 7: liste os EPIs.");
        Se(V(c.Normas), 4, "Item 8: relacione as normas e os procedimentos.");
        Se(V(c.PlanoEmergencia), 4, "Item 9: descreva o plano de emergência específico.");

        Se(c.Liderancas.Count == 0 || c.Liderancas.Any(x => V(x.Momento) || V(x.Nomes) || V(x.Frequencia)), 5, "Item 10: informe as lideranças de cada momento.");

        Se(V(c.Elaborador.Nome) || V(c.Elaborador.Cargo), 6, "Item 12: informe nome e cargo de quem elabora.");
        Se(V(c.Aprovador.Nome) || V(c.Aprovador.Cargo), 6, "Item 12: informe nome e cargo de quem aprova.");
        Se(V(c.AprovadorSst.Nome) || V(c.AprovadorSst.Cargo), 6, "Item 12: informe nome e cargo de quem aprova por SST.");
        return l;
    }
}
