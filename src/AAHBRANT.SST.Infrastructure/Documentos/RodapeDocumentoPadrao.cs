using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace AAHBRANT.SST.Infrastructure.Documentos;

// Rodapé padrão de rastreabilidade/validação digital aplicado a todo documento gerado — protocolo,
// hash+QR de validação pública (Motor de Assinatura Eletrônica, via IRegistradorRastreabilidadeService,
// que nunca depende de o documento estar Finalizado), nota de assinatura digital (só quando há
// signatário real) e paginação. Ver docs/superpowers/specs/2026-09-04-rodape-validacao-documentos-design.md.
internal static class RodapeDocumentoPadrao
{
    public static void Desenhar(
        ColumnDescriptor coluna,
        string tituloDocumento,
        string? protocolo,
        int? revisao,
        string conteudoHash,
        string urlValidacaoPublica,
        byte[] qrCodePng,
        bool temAssinatura)
    {
        // Desde 06/12/2026: rodapé institucional do SGI + validação pública. Protocolo, revisão e
        // paginação passaram para o cabeçalho SGI (tituloDocumento/protocolo/revisao ficam sem uso aqui).
        PadraoSgi.Rodape(coluna, conteudoHash, urlValidacaoPublica, qrCodePng, temAssinatura);
    }
}
