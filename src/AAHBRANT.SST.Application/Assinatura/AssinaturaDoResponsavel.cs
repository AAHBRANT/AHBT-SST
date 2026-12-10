using AAHBRANT.SST.Domain.Enums;

namespace AAHBRANT.SST.Application.Assinatura;

// Quem assinou como responsável (técnico/engenheiro), e não como o trabalhador dono do documento. Até 10/12/2026 era
// a sessão logada; desde então é a facial/digital com papel ResponsavelSst. As duas formas continuam valendo.
public static class AssinaturaDoResponsavel
{
    public static bool Eh(MetodoAutenticacaoAssinatura metodo, PapelAssinatura? papel) =>
        metodo == MetodoAutenticacaoAssinatura.SessaoLogada || papel == PapelAssinatura.ResponsavelSst;

    // Documentos em que ainda se assina por login (pedido do usuário, 10/12/2026: só o PGR, por enquanto; o pedido
    // de reposição de EPI só registra quem pediu).
    public static readonly HashSet<string> TiposComLoginPermitido = new(StringComparer.Ordinal)
    {
        GeracaoPgr.AssinaturaGeracaoPgr.EntidadeTipo,
        "SolicitacaoReposicaoEpi",
    };

    public const string MensagemLoginDesativado =
        "A assinatura por login foi desativada: assine por reconhecimento facial (ou digital).";

    // Onde o técnico/engenheiro assina por facial com o papel ResponsavelSst (sem ser o dono do documento).
    public static readonly HashSet<string> TiposComResponsavelSst = new(StringComparer.Ordinal)
    {
        "EntregaEpi", "DevolucaoEpi", "EntregaUniforme",
    };
}
