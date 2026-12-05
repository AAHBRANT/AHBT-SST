using AAHBRANT.SST.Application.IntegracaoGsupri;

namespace AAHBRANT.SST.Infrastructure.Integracao.GNesis;

public record FiltroGNesis(
    IReadOnlySet<(string Produto, string Unidade)> Vinculados,
    IReadOnlySet<(string Produto, string Unidade)> Ignorados,
    IReadOnlyList<string> PalavrasChave,
    IReadOnlyList<string>? PalavrasExcluidas = null);

// Função pura. Normaliza exatamente como IntegracaoGsupriService (trim + maiúsculas, itens ordenados por ItemId),
// para que o conteúdo guardado e o novo sejam comparáveis byte a byte e não gerem versão à toa.
public static class GNesisRecebimentoMapper
{
    private static string N(string? s) => (s ?? "").Trim().ToUpperInvariant();

    public static RecebimentoGsupriPayload? Mapear(RecebimentoGNesis r, FiltroGNesis filtro)
    {
        if (string.IsNullOrWhiteSpace(r.Codigo) || string.IsNullOrWhiteSpace(r.CodigoCc) || string.IsNullOrWhiteSpace(r.PedidoCodigo))
            return null;

        // Sem data não há como aplicar a data de corte nem ordenar: o recebimento é descartado.
        if (r.DataRecebimento is not { } recebidoEm) return null;

        var itens = new List<ItemGsupriPayload>();
        foreach (var i in r.Itens ?? [])
        {
            if (i.QuantidadeRecebida is not decimal qtd) continue;
            var unidade = N(i.Unidade);
            if (unidade.Length is 0 or > 10) continue;
            var descricao = (i.Descricao ?? "").Trim();
            // Sem insumo_id (compra avulsa de texto livre): usa um código estável gerado da descrição.
            // Sem descrição também não há como identificar o produto: descarta.
            string produto;
            if (!string.IsNullOrWhiteSpace(i.InsumoId)) produto = N(i.InsumoId);
            else if (descricao.Length > 0) produto = ClassificadorGNesis.CodigoSemInsumo(descricao);
            else continue;
            if (filtro.Ignorados.Contains((produto, unidade))) continue;
            var relevante = filtro.Vinculados.Contains((produto, unidade)) ||
                ClassificadorGNesis.Relevante(descricao, filtro.PalavrasChave, filtro.PalavrasExcluidas);
            if (!relevante) continue;

            var temNc = (r.NaoConformidades ?? []).Any(n =>
                (n.Status is "ABERTA" or "EM_TRATATIVA") && (n.ItemRecebimentoId is null || n.ItemRecebimentoId == i.Id));
            var quantidade = Math.Round(Math.Max(0, qtd), 6);
            // Decisão do usuário (04/12/2026): o que foi recebido entra no estoque mesmo com não conformidade.
            // Por isso a quantidade liberada é sempre a recebida; o indicador de não conformidade segue no
            // payload só como registro.
            itens.Add(new ItemGsupriPayload(
                ItemId: N(i.Id.ToString()), ProdutoCodigo: produto,
                Descricao: descricao.Length == 0 ? produto : descricao[..Math.Min(500, descricao.Length)],
                Unidade: unidade, QuantidadeRecebida: quantidade,
                QuantidadeLiberada: quantidade, TemNaoConformidade: temNc));
        }
        if (itens.Count == 0) return null;

        var documento = new string((r.Fornecedor?.CpfCnpj ?? "").Where(char.IsDigit).ToArray());
        var nota = (r.NumeroNf ?? r.NotaFiscal?.Numero ?? "").Trim();
        return new RecebimentoGsupriPayload(
            EventoId: "", RecebimentoId: N(r.Codigo), Versao: 0, PedidoId: r.PedidoCodigo.Trim(), ObraCodigo: N(r.CodigoCc),
            FornecedorDocumento: documento.Length == 0 ? "NAO-INFORMADO" : documento[..Math.Min(20, documento.Length)],
            NumeroNota: nota.Length == 0 ? "S/N" : nota[..Math.Min(50, nota.Length)],
            ChaveNfe: null, RecebidoEm: recebidoEm,
            // Cancelado fica sempre falso: pedido cancelado depois de entrega parcial pode ter material fisicamente
            // recebido, e o estorno o tiraria do estoque. O recebimento não tem flag de cancelamento na API.
            Cancelado: false,
            Itens: itens.OrderBy(x => x.ItemId, StringComparer.Ordinal).ToList());
    }
}
