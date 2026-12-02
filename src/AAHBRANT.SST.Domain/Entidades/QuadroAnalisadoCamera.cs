using AAHBRANT.SST.Domain.Common;
using AAHBRANT.SST.Domain.Enums;

namespace AAHBRANT.SST.Domain.Entidades;

// Quadro do agente de câmeras já recebido, pela chave (câmera, horário de captura). O agente desiste da resposta em 90 s e
// reenvia o MESMO quadro (mesmo CapturadaEm): esta linha impede que o reenvio seja analisado (e cobrado) de novo.
// EmAndamento = alguma réplica está analisando; Concluido = ResultadoJson guarda a resposta devolvida ao agente.
// Registro curto: apagado após 48 h (LimparQuadrosAnalisadosCameraCommand). Sem navegação para Camera/Obra de propósito,
// como SessaoAoVivoCamera: a rota anônima do agente consulta esta tabela sem JOIN.
public class QuadroAnalisadoCamera : AuditableEntity
{
    public Guid ObraId { get; set; }
    public Guid CameraId { get; set; }

    // Horário real da captura informado pelo agente (parte da chave única).
    public DateTime CapturadaEmUtc { get; set; }

    public EstadoQuadroAnalisadoCamera Estado { get; set; }

    // Quando a análise começou (relógio da API). Base da retomada (análise presa há mais de 3 min) e da limpeza de 48 h.
    public DateTime IniciadoEmUtc { get; set; }

    public DateTime? ConcluidoEmUtc { get; set; }

    // Resposta devolvida ao agente, SEM nome de trabalhador (mínimo de dado pessoal): situação, ids, contagens e flags.
    public string? ResultadoJson { get; set; }
}
