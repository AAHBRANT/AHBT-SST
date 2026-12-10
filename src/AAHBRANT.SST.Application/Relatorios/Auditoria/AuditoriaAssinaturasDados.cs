namespace AAHBRANT.SST.Application.Relatorios.Auditoria;

// Relatório de Auditoria (09/12/2026): todo documento assinável que ainda falta assinatura, por obra e por
// responsável. Vai só para o número do administrador, todo dia às 8h, e só quando houver pendência.
public record PendenciaAssinatura(
    string Documento,       // "Entrega de EPI", "Turma de treinamento"...
    string FaltaDe,         // "Técnico", "Instrutor", "Trabalhador", "Responsável"
    string Obra,
    string? Responsavel,    // quem deve assinar; null quando o sistema não sabe
    int Quantidade,
    DateTime MaisAntiga,
    Guid? ObraId = null);   // para mandar a cada técnico só as obras dele

public record AuditoriaAssinaturasDados(DateTime DataReferencia, IReadOnlyList<PendenciaAssinatura> Pendencias, DateTime GeradoEm)
{
    public int Total => Pendencias.Sum(p => p.Quantidade);
    public int Obras => Pendencias.Select(p => p.Obra).Distinct().Count();
    public int Responsaveis => Pendencias.Where(p => p.Responsavel != null).Select(p => p.Responsavel).Distinct().Count();
    public DateTime? MaisAntiga => Pendencias.Count == 0 ? null : Pendencias.Min(p => p.MaisAntiga);
}

public interface IImagemAuditoriaAssinaturasService
{
    byte[] Gerar(AuditoriaAssinaturasDados dados);
}
