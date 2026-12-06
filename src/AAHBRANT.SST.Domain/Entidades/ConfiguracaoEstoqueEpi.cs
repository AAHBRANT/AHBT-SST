using AAHBRANT.SST.Domain.Common;

namespace AAHBRANT.SST.Domain.Entidades;

// Configuração única do estoque de EPI (Administração > Integrações > Prazo de reposição).
// Sem linha no banco vale o padrão de 15 dias. O prazo padrão só é usado pelas obras que ainda não
// têm prazo calculado pelos pedidos do G-NESIS (ver Obra.PrazoReposicaoEpiCalculadoEmUtc).
public class ConfiguracaoEstoqueEpi : AuditableEntity
{
    public const int PrazoPadraoInicialDias = 15;
    public int PrazoReposicaoPadraoDias { get; set; } = PrazoPadraoInicialDias;
}
