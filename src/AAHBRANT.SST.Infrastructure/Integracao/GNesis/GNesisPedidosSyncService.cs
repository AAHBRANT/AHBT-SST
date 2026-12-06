using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AAHBRANT.SST.Infrastructure.Integracao.GNesis;

public record ResultadoPedidosGNesisSync(int PedidosLidos, int ItensEmAberto, int Fechados, int Removidos);

// "EPI a caminho": guarda os itens de pedidos em aberto do G-NESIS que interessam ao SST. Somente leitura no G-NESIS,
// não mexe em estoque. Mesmo filtro de relevância dos recebimentos (vinculado ou palavra-chave, nunca IGNORAR).
// Log só com contagens (sem fornecedor, sem valores).
public class GNesisPedidosSyncService(IGNesisClient client, SstDbContext db, IOptions<GNesisOptions> opcoes, ILogger<GNesisPedidosSyncService> log)
{
    // Linhas fechadas ficam este tempo para o pop-up de material recebido mostrar o prazo previsto.
    public const int DiasRetencaoFechados = 120;

    private static string N(string? s) => (s ?? "").Trim().ToUpperInvariant();

    private static string? Aparar(string? s, int max)
    {
        s = s?.Trim();
        if (string.IsNullOrEmpty(s)) return null;
        return s.Length > max ? s[..max] : s;
    }

    public async Task<ResultadoPedidosGNesisSync> SincronizarAsync(DateTime agoraUtc, CancellationToken ct)
    {
        var o = opcoes.Value;
        var pedidos = await client.ListarPedidosEmAbertoAsync(ct);

        var produtos = await db.Set<GsupriProduto>().AsNoTracking()
            .Select(p => new { p.CodigoExterno, p.Unidade, p.Categoria }).ToListAsync(ct);
        var filtro = new FiltroGNesis(
            produtos.Where(p => p.Categoria != "IGNORAR").Select(p => (p.CodigoExterno, p.Unidade)).ToHashSet(),
            produtos.Where(p => p.Categoria == "IGNORAR").Select(p => (p.CodigoExterno, p.Unidade)).ToHashSet(),
            o.PalavrasChaveDescoberta, o.PalavrasExcluidasDescoberta);
        var obras = await db.Set<GsupriObra>().AsNoTracking()
            .Select(v => new { v.CodigoExterno, v.ObraId }).ToDictionaryAsync(v => v.CodigoExterno, v => v.ObraId, ct);

        var existentes = await db.Set<PedidoGNesisItem>().ToDictionaryAsync(x => (x.PedidoCodigo, x.ItemExternoId), ct);
        var vistos = new HashSet<(string, string)>();

        foreach (var p in pedidos)
        {
            var codigoPedido = Aparar(p.Codigo, 100);
            var obraCodigo = N(p.CentroCusto?.Codigo);
            if (codigoPedido is null || obraCodigo.Length is 0 or > 100) continue;
            var status = N(p.Status);
            if (status is not ("EM_ENTREGA" or "ENTREGUE_PARCIALMENTE")) continue;

            foreach (var i in p.Itens ?? [])
            {
                var item = MapearItem(i, filtro);
                if (item is null) continue;
                var chave = (codigoPedido, i.Id.ToString());
                if (!vistos.Add(chave)) continue;
                if (!existentes.TryGetValue(chave, out var linha))
                {
                    linha = new PedidoGNesisItem { PedidoCodigo = codigoPedido, ItemExternoId = chave.Item2 };
                    db.Add(linha);
                    existentes[chave] = linha;
                }
                linha.ObraCodigo = obraCodigo;
                linha.ObraId = obras.TryGetValue(obraCodigo, out var obraId) ? obraId : null;
                linha.ProdutoCodigo = item.Value.Produto;
                linha.Unidade = item.Value.Unidade;
                linha.Descricao = item.Value.Descricao;
                linha.StatusPedido = status;
                linha.PrazoOriginal = p.DataPrazo;
                linha.PrazoEfetivo = p.PrazoEfetivo ?? p.NovasDatas?.LastOrDefault() ?? p.DataPrazo;
                linha.Adiamentos = p.NovasDatas?.Count ?? 0;
                linha.Atrasado = p.Atrasado ?? false;
                linha.FornecedorNome = Aparar(p.Fornecedor?.NomeFantasia, 200) ?? Aparar(p.Fornecedor?.RazaoSocialNome, 200);
                linha.QuantidadePedida = item.Value.Pedida;
                linha.QuantidadeRecebida = item.Value.Recebida;
                linha.QuantidadePendente = item.Value.Pendente;
                linha.EmAberto = true;
                linha.VistoEmUtc = agoraUtc;
            }
        }

        // O que não veio nesta leitura foi recebido por completo ou cancelado: fecha (não apaga já).
        int fechados = 0, removidos = 0;
        var limite = agoraUtc.AddDays(-DiasRetencaoFechados);
        foreach (var (chave, linha) in existentes)
        {
            if (vistos.Contains(chave)) continue;
            if (linha.EmAberto) { linha.EmAberto = false; fechados++; }
            // Cópia de leitura do G-NESIS (não é registro do SST): exclusão física, para a tabela não crescer sem fim.
            else if (linha.VistoEmUtc < limite) { db.MarcarExclusaoFisica(linha); removidos++; }
        }

        await db.SaveChangesAsync(ct);
        var resultado = new ResultadoPedidosGNesisSync(pedidos.Count, vistos.Count, fechados, removidos);
        log.LogInformation("G-NESIS pedidos: {Pedidos} pedido(s) em aberto lido(s), {Itens} item(ns) do SST a caminho, {Fechados} fechado(s), {Removidos} removido(s).",
            resultado.PedidosLidos, resultado.ItensEmAberto, resultado.Fechados, resultado.Removidos);
        return resultado;
    }

    // Mesma identificação de produto dos recebimentos: insumo_id, ou código estável pela descrição quando não houver.
    public static (string Produto, string Unidade, string Descricao, decimal Pedida, decimal Recebida, decimal Pendente)? MapearItem(
        ItemPedidoGNesis i, FiltroGNesis filtro)
    {
        var unidade = N(i.Unidade);
        if (unidade.Length is 0 or > 10) return null;
        var descricao = (i.Descricao ?? "").Trim();
        string produto;
        if (!string.IsNullOrWhiteSpace(i.InsumoId)) produto = N(i.InsumoId);
        else if (descricao.Length > 0) produto = ClassificadorGNesis.CodigoSemInsumo(descricao);
        else return null;
        if (produto.Length > 100) return null;
        if (filtro.Ignorados.Contains((produto, unidade))) return null;
        if (!filtro.Vinculados.Contains((produto, unidade)) &&
            !ClassificadorGNesis.Relevante(descricao, filtro.PalavrasChave, filtro.PalavrasExcluidas)) return null;

        var pedida = Math.Max(0, i.QuantidadePedida ?? 0);
        var recebida = Math.Max(0, i.QuantidadeRecebida ?? 0);
        var pendente = Math.Max(0, i.QuantidadePendente ?? (pedida - recebida));
        if (pendente <= 0) return null;
        var texto = descricao.Length == 0 ? produto : descricao[..Math.Min(500, descricao.Length)];
        return (produto, unidade, texto, Math.Round(pedida, 6), Math.Round(recebida, 6), Math.Round(pendente, 6));
    }
}
