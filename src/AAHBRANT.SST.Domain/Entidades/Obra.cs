using AAHBRANT.SST.Domain.Common;
using AAHBRANT.SST.Domain.Enums;

namespace AAHBRANT.SST.Domain.Entidades;

public class Obra : AuditableEntity
{
    public string Codigo { get; set; } = string.Empty;
    public string Nome { get; set; } = string.Empty;

    // Prazo de reposição de EPI desta obra, em dias (especificação 21/10/2026, Módulo 2) — entra na
    // sugestão de estoque mínimo. Configurável por obra; 15 até existir pedido integrado ao GSUPRI.
    public int PrazoReposicaoEpiDias { get; set; } = 15;
    // Quando o Worker calculou o prazo pelos pedidos do G-NESIS (emissão da OC até o 1º recebimento). Nulo = padrão.
    public DateTime? PrazoReposicaoEpiCalculadoEmUtc { get; set; }
    public int PrazoReposicaoEpiAmostras { get; set; }
    public string? Cliente { get; set; }
    public StatusObra Status { get; set; } = StatusObra.Planejada;

    public DateTime? DataInicio { get; set; }
    public DateTime? DataPrevisaoTermino { get; set; }
    public DateTime? DataTerminoReal { get; set; }

    public string? Endereco { get; set; }
    public string? Cidade { get; set; }
    public string? Uf { get; set; }
    public string? Cep { get; set; }

    // Enquadramento da obra (NR-01 / NR-04 / NR-05): centralizado no cadastro da obra para alimentar PGR, OS,
    // Escopo do PCMSO e pré-preenchimento do dimensionamento da CIPA sem redigitar em cada documento.
    public string? Cnae { get; set; }
    public int? GrauRisco { get; set; }
    // CNO (Cadastro Nacional de Obras, Receita Federal), só dígitos ou com máscara 00.000.00000/00. Aparece no PGR.
    public string? Cno { get; set; }

    // Ficha de EPI reformulada (docs/superpowers/specs/2026-08-27-ficha-epi-reformulada-design.md) —
    // CNPJ e logo da obra aparecem no cabeçalho da ficha consolidada; logo é opcional, com fallback
    // em texto (nome da obra) quando ausente.
    public string? Cnpj { get; set; }

    // Exigências de SSMA da InterCement (22/12/2026): nulo = obra não segue; preenchida = desde quando valem.
    // É também o primeiro mês do envio mensal ao BancoDoc.
    public DateTime? ExigenciasInterCementDesde { get; set; }
    public byte[]? LogoConteudo { get; set; }
    public string? LogoContentType { get; set; }

    // Motor de Assinatura Eletrônica (docs/Motor-Assinatura-Eletronica.md §2/§3) — cada obra decide
    // quais métodos aceita (Biometria via Futronic, ReconhecimentoFacial via Azure Face API).
    // CrachaPin/QrCodePin/WebAuthnCelular foram removidos do sistema em 31/08. Padrão (decisão do
    // usuário, 29/09/2026): toda obra aceita digital e facial; dá para restringir por obra em
    // Administração > Obras > Editar (PUT /api/obras/{id}/metodos-assinatura).
    public MetodoAutenticacaoObra MetodosAutenticacaoHabilitados { get; set; } =
        MetodoAutenticacaoObra.Biometria | MetodoAutenticacaoObra.ReconhecimentoFacial;

    // Id do PersonGroup no Azure Face API para esta obra — um grupo por obra (reduz o universo de
    // candidatos do Identify e evita falso positivo entre trabalhadores de obras diferentes).
    // Criado sob demanda no primeiro cadastro facial de um trabalhador desta obra.
    public string? AzureFacePersonGroupId { get; set; }

    public ICollection<Setor> Setores { get; set; } = new List<Setor>();
    public ICollection<Trabalhador> Trabalhadores { get; set; } = new List<Trabalhador>();
    public ICollection<Atividade> Atividades { get; set; } = new List<Atividade>();
}
