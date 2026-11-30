using AAHBRANT.SST.Domain.Common;
using AAHBRANT.SST.Domain.Enums;

namespace AAHBRANT.SST.Domain.Entidades;

// Impacto de uma revisão do PGR no PCMSO da obra (30/11/2026, pedido do usuário: "se alterou algo no PGR precisa de uma
// revisão nova do PCMSO"). Cada vez que a estrutura do PGR é trocada (aprovação pela EAP ou cadastro da leitura com IA),
// o sistema guarda a foto do que entra no PCMSO antes e depois (funções por GHE, riscos e atividades críticas) e a lista
// do que mudou. Se mudou algo, fica Pendente até uma nova revisão do PCMSO ser anexada ou o Engenheiro de Segurança
// confirmar "sem impacto" com justificativa. O parecer da IA é só sugestão: nunca fecha a pendência sozinho.
public class ImpactoPcmsoRevisaoPgr : AuditableEntity
{
    public Guid ObraId { get; set; }
    public Obra? Obra { get; set; }
    public Guid PgrId { get; set; }
    public Pgr? Pgr { get; set; }

    public int? NumeroRevisaoPgr { get; set; }
    public DateTime DataRevisaoPgrUtc { get; set; }
    public string? RevisadoPorNome { get; set; }

    // Fotos (JSON) do que entra no PCMSO, para a comparação poder ser refeita e auditada.
    public string RetratoAnteriorJson { get; set; } = string.Empty;
    public string RetratoNovoJson { get; set; } = string.Empty;
    public string MudancasJson { get; set; } = string.Empty;
    public int QuantidadeMudancas { get; set; }

    public SituacaoImpactoPcmso Situacao { get; set; } = SituacaoImpactoPcmso.Pendente;

    // Parecer da IA (Claude): sugestão com o motivo e, quando sugere "sem impacto", a justificativa já redigida.
    public ParecerIaImpactoPcmso? ParecerIa { get; set; }
    public string? ParecerIaTexto { get; set; }
    public string? ParecerIaJustificativa { get; set; }
    public DateTime? ParecerIaGeradoEmUtc { get; set; }
    public int TentativasParecerIa { get; set; }

    // Fechamento: confirmação "sem impacto" (engenheiro) ou nova revisão do PCMSO.
    public Guid? ConfirmadoPorUsuarioId { get; set; }
    public string? ConfirmadoPorNome { get; set; }
    public DateTime? ConfirmadoEmUtc { get; set; }
    public string? Justificativa { get; set; }
    // Parecer da IA no momento da confirmação, para a trilha mostrar o que o engenheiro tinha na tela.
    public string? ParecerIaNaConfirmacao { get; set; }
    public Guid? PcmsoRevisaoId { get; set; }
    public DateTime? ResolvidoEmUtc { get; set; }
}
