using AAHBRANT.SST.Domain.Common;
using AAHBRANT.SST.Domain.Enums;

namespace AAHBRANT.SST.Domain.Entidades;

// Seção 27 da Base de Conhecimento (linhas 666-696) — registro de acidente/incidente/quase
// acidente/condição insegura/ato inseguro/doença ocupacional, com dados de trabalhador, obra,
// local, data/hora, atividade, descrição, lesão, consequência, atendimento, afastamento e CAT.
// Investigação (§28) modelada como metodologia + causas neste mesmo registro; ações do plano
// reutilizam a entidade genérica AcaoPlano (OrigemTipo = nameof(Acidente)).
public class Acidente : AuditableEntity
{
    public TipoOcorrencia Tipo { get; set; }

    public Guid ObraId { get; set; }
    public Obra? Obra { get; set; }

    public Guid? TrabalhadorId { get; set; }
    public Trabalhador? Trabalhador { get; set; }

    public Guid? AtividadeId { get; set; }
    public Atividade? Atividade { get; set; }

    public string Local { get; set; } = string.Empty;
    public DateTime Data { get; set; }
    public TimeSpan? Hora { get; set; }

    public string Descricao { get; set; } = string.Empty;
    public string? Lesao { get; set; }
    // Partes do corpo atingidas, marcadas no mapa corporal: códigos do mapaCorporal.json (ex.:
    // "F:mao-esq") separados por ";". Ler/gravar só por RegioesCorpoAcidente.
    public string? RegioesCorpo { get; set; }
    public string? Consequencia { get; set; }
    public string? Atendimento { get; set; }

    public bool HouveAfastamento { get; set; }
    public int? DiasAfastamento { get; set; }

    // Gravidade e DiasDebitados alimentam a Taxa de Gravidade (NBR 14280) exibida no Painel
    // Inicial — ver TabelaDiasDebitados. DiasDebitados é sempre o valor final calculado/gravado
    // pelo handler (nunca aceito diretamente do cliente): fixo em 6.000 para Óbito/Incapacidade
    // Permanente Total, ou o valor informado manualmente para Incapacidade Permanente Parcial
    // (tabela detalhada do Quadro III não reproduzida no sistema).
    public GravidadeAcidente Gravidade { get; set; } = GravidadeAcidente.SemAfastamento;
    public int DiasDebitados { get; set; }

    // Número/protocolo da Comunicação de Acidente de Trabalho (CAT), quando emitida.
    public string? NumeroCat { get; set; }

    // Registro da CAT emitida (prazo da CAT, 09/12/2026 — ver PrazoCatAcidente). O comprovante em PDF fica em
    // AcidenteCatComprovante (tabela própria, para não carregar bytes junto de cada leitura da ocorrência).
    public DateTime? DataEmissaoCat { get; set; }
    public TipoCat? TipoCat { get; set; }
    public string? MotivoAtrasoCat { get; set; }
    public Guid? CatRegistradaPorUsuarioId { get; set; }

    public MetodologiaInvestigacao? MetodologiaInvestigacao { get; set; }
    public string? Causas { get; set; }

    public StatusAcidente Status { get; set; } = StatusAcidente.Registrado;
    public DateTime? DataConclusaoInvestigacao { get; set; }

    // Justificativa da conclusão; obrigatória quando a investigação termina sem ação do plano vinculada.
    public string? ConclusaoInvestigacao { get; set; }

    // Pausa "Aguardando laudo": observação e data em que a investigação foi pausada.
    public string? LaudoObservacao { get; set; }
    public DateTime? AguardandoLaudoDesde { get; set; }

    // Checklist de providências em caso de óbito (JSON genérico, sem prazos legais; ver
    // ProvidenciasObitoAcidente). Ler/gravar só por essa classe.
    public string? ProvidenciasObitoJson { get; set; }
}
