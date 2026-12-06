using QuestPDF.Fluent;
using QuestPDF.Infrastructure;

namespace AAHBRANT.SST.Infrastructure.Documentos;

// Layout padrão de cabeçalho aplicado à maioria dos documentos gerados/assinados (APR, PT, DDS,
// Ficha de EPI, CIPA, Relatório de Fiscalização, comprovante de assinatura, Ata de Treinamento).
//
// A ÚNICA logo permitida em qualquer documento é a cadastrada na própria Obra (pedido do usuário,
// 04/09: "a única logo a ser usada nos documentos deve ser a cadastrada na obra... remova a logo da
// AAHBRANT de todos documentos pois não tá cadastrado nessa obra do Cuiá") — revoga a decisão
// anterior (01/09) que fixava a logomarca da AAHBRANT sempre à esquerda. Sem logo cadastrada na
// Obra, o slot fica em branco (mesmo princípio já usado em InspecaoPdfService.CabecalhoInspecao,
// que não passa por este componente).
internal static class CabecalhoDocumentoPadrao
{
    private const string CorMarca = "#670000";

    // Largura do bloco lateral quando ele carrega metadados de verdade (nº do documento, data,
    // local...) — só a APR usa isso hoje. Documentos sem metadados usam LarguraLateralSemMetadados
    // (só a largura da logo) pra não roubar espaço do título à toa — reservar 200pt fixos dos dois
    // lados mesmo vazio deixava o título espremido num miolo de ~127pt e qualquer nome de obra
    // realista quebrava em 2-3 linhas (achado revisando os documentos, 10/09).
    private const float LarguraLateral = 200;
    private const float LarguraLateralDireitaCompacta = 140;
    private const float LarguraLateralSemMetadados = 84;

    // Desde 06/12/2026 desenha o cabeçalho institucional do SGI (PadraoSgi.Cabecalho): logo AAHBRANT
    // (aprovada pelo usuário, substitui a regra de 04/09 da logo da obra — logoConteudo fica ignorado),
    // título, Código, Data, "Página X de Y", Unidade, Área Responsável e Revisão. Metadados laterais
    // (APR/DDS) viram uma 5ª linha.
    public static void Desenhar(ColumnDescriptor coluna, string tituloDocumento, string? obraNome, byte[]? logoConteudo,
        IReadOnlyList<string>? linhasCabecalhoDireita = null, IReadOnlyList<string>? linhasCabecalhoEsquerda = null,
        string? codigo = null, DateTime? data = null, int? revisao = null, float espacoAbaixoCm = 1.25f)
    {
        var extras = (linhasCabecalhoEsquerda ?? Array.Empty<string>()).Concat(linhasCabecalhoDireita ?? Array.Empty<string>())
            .Where(l => !string.IsNullOrWhiteSpace(l)).ToList();
        var id = new PadraoSgi.Identificacao(
            tituloDocumento,
            obraNome,
            string.IsNullOrWhiteSpace(codigo) ? "Sem numeração" : codigo,
            data ?? HorarioBrasilia.Agora,
            obraNome ?? "não informada",
            "Segurança do Trabalho",
            (revisao ?? 0).ToString("00"));
        coluna.Item().Element(c => PadraoSgi.Cabecalho(c, id, extras, espacoAbaixoCm));
    }

    // Nomes de obra/contrato mais longos (ex.: "CONSÓRCIO PONTE RIO CUIÁ" ou razões sociais
    // completas) quebravam em várias linhas — reduz a fonte em vez de deixar quebrar. Limiares
    // escolhidos visualmente (renderizando e conferindo o PDF, não uma fórmula de largura de fonte).
    // A coluna estreita (com metadados dos dois lados, ver `colunaEstreita` acima) precisa de
    // limiares bem mais agressivos pro mesmo texto não estourar: até "CONSÓRCIO PONTE RIO CUIÁ" (24
    // caracteres) já quebrava e quase encostava no bloco da direita a 10pt — só ficou limpo a 8pt.
    internal static float FonteNomeObra(string nomeObra, bool colunaEstreita = false) => colunaEstreita
        ? nomeObra.Length switch
        {
            <= 15 => 11,
            _ => 8,
        }
        : nomeObra.Length switch
        {
            <= 35 => 16,
            <= 55 => 13,
            _ => 11,
        };
}
