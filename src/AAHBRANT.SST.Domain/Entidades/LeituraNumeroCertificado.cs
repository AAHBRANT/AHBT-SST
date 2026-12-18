using AAHBRANT.SST.Domain.Common;

namespace AAHBRANT.SST.Domain.Entidades;

// Releitura com IA dos certificados sem número (mockup aprovado em 18/12/2026,
// docs/mockups/certificados-releitura-ia-2026-12-18.html). A IA lê o arquivo anexado e SUGERE o número;
// o Treinamento só recebe o número quando o técnico confirma. Uma leitura por treinamento (a mais recente).
public class LeituraNumeroCertificado : AuditableEntity
{
    public Guid TreinamentoId { get; set; }
    public Treinamento? Treinamento { get; set; }

    public SituacaoLeituraNumeroCertificado Situacao { get; set; }

    // O que a IA leu no arquivo (nulo = não consta no documento).
    public string? NumeroLido { get; set; }
    public string? NomeLido { get; set; }
    public string? CursoLido { get; set; }
    public DateTime? DataLida { get; set; }

    // Conferência com o cadastro. Nulo = o arquivo não traz aquele dado, então não há o que comparar.
    public bool? NomeConfere { get; set; }
    public bool? CursoConfere { get; set; }
    public bool? DataConfere { get; set; }

    // Motivo de falha ou observação para o técnico (ex.: "o arquivo é uma lista sem numeração").
    public string? Mensagem { get; set; }

    public DateTime LidoEmUtc { get; set; }

    // Preenchidos quando o técnico confirma o número ou decide deixar sem número.
    public string? NumeroConfirmado { get; set; }
    public Guid? ConfirmadoPorUsuarioId { get; set; }
    public DateTime? ConfirmadoEmUtc { get; set; }
}

public enum SituacaoLeituraNumeroCertificado
{
    // A IA achou um número; falta o técnico conferir.
    Lido = 1,
    // A IA leu o arquivo e não há número impresso.
    SemNumero = 2,
    // Não foi possível ler (arquivo ilegível, falha da IA). Pode tentar de novo.
    Falhou = 3,
    // Técnico confirmou: o número foi gravado no treinamento.
    Confirmado = 4,
    // Técnico decidiu deixar o certificado sem número.
    DeixadoSemNumero = 5,
}

// Configuração única (Treinamentos > Certificados sem número). Sem linha no banco vale ligada.
public class ConfiguracaoReleituraCertificado : AuditableEntity
{
    // Liga: todo certificado anexado a um treinamento sem número é lido pela IA logo em seguida.
    public bool ReleituraAutomatica { get; set; } = true;
}
