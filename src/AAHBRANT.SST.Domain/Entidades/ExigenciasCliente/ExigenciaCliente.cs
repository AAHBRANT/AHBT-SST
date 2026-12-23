using AAHBRANT.SST.Domain.Common;
using AAHBRANT.SST.Domain.Enums;

namespace AAHBRANT.SST.Domain.Entidades;

// Exigências de SSMA da InterCement (contrato 0030846, Anexo I), 22/12/2026. Só valem para a obra com
// Obra.ExigenciasInterCementDesde preenchida (decisão do usuário: Caxitu primeiro); as demais não mudam.

// Documento exigido pela InterCement com validade e situação no BancoDoc (ART, LTCAT, PPR, laudos...).
public class DocumentoExigenciaCliente : AuditableEntity
{
    public Guid ObraId { get; set; }
    public Obra? Obra { get; set; }
    public TipoDocumentoExigencia Tipo { get; set; }
    public string Titulo { get; set; } = string.Empty;
    public string? Numero { get; set; }
    public string? ResponsavelTecnico { get; set; }
    public DateTime? DataEmissao { get; set; }
    public DateTime? DataValidade { get; set; }
    public SituacaoBancoDoc Situacao { get; set; } = SituacaoBancoDoc.NaoEnviado;
    public DateTime? DataEnvio { get; set; }
    public string? MotivoReprovacao { get; set; }
    public string? Observacoes { get; set; }
    public string? ArquivoNome { get; set; }
    public string? ArquivoContentType { get; set; }
    public byte[]? ArquivoConteudo { get; set; }
}

// Envio mensal da documentação ao BancoDoc (anexo de penalidades, item 4.4: do dia 5 ao dia 25). Mês sem
// linha gravada = ainda não enviado; a lista de meses é calculada (ver CompetenciasExigencia).
public class CompetenciaExigenciaCliente : AuditableEntity
{
    public Guid ObraId { get; set; }
    public Obra? Obra { get; set; }
    public int Ano { get; set; }
    public int Mes { get; set; }
    public SituacaoBancoDoc Situacao { get; set; } = SituacaoBancoDoc.NaoEnviado;
    public DateTime? DataEnvio { get; set; }
    public string? MotivoReprovacao { get; set; }
    public string? Observacoes { get; set; }
}

// Desvio de SSMA: notificado pela InterCement (com prazo de defesa) ou autodeclarado pela AAHBRANT (isento de
// multa quando corrigido e comunicado com evidência antes da constatação — item 4.5).
public class DesvioExigenciaCliente : AuditableEntity
{
    public Guid ObraId { get; set; }
    public Obra? Obra { get; set; }
    public OrigemDesvioCliente Origem { get; set; }
    public string Codigo { get; set; } = string.Empty;
    // Só no código NT-01 (não tipificado): o nível é o definido pelo Comitê. Nos demais vem do catálogo.
    public NivelDesvioCliente Nivel { get; set; }
    public DateTime DataConstatacao { get; set; }
    public string? Local { get; set; }
    public string Descricao { get; set; } = string.Empty;
    public string? MedidaImediata { get; set; }
    public DateTime? DataNotificacao { get; set; }
    public DateTime? DataDefesa { get; set; }
    public string? Defesa { get; set; }
    public ResultadoDesvioCliente Resultado { get; set; } = ResultadoDesvioCliente.EmAnalise;
    public DateTime? DataComunicacao { get; set; }
    public string? ComunicadoA { get; set; }
    public string? EvidenciaNome { get; set; }
    public string? EvidenciaContentType { get; set; }
    public byte[]? EvidenciaConteudo { get; set; }
}
