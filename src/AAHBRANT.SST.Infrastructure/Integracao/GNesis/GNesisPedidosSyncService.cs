using System.Text.Json;
using AAHBRANT.SST.Application.IntegracaoGsupri;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AAHBRANT.SST.Infrastructure.Integracao.GNesis;

public record ResultadoPedidosGNesisSync(int PedidosLidos, int ItensEmAberto, int Fechados, int Removidos, int ObrasComPrazoCalculado = 0);

// "EPI a caminho": guarda os itens de pedidos em aberto do G-NESIS que interessam ao SST. Somente leitura no G-NESIS,
// não mexe em estoque. Mesmo filtro de relevância dos recebimentos (vinculado ou palavra-chave, nunca IGNORAR).
// Log só com contagens (sem fornecedor, sem valores).
public class GNesisPedidosSyncService(IGNesisClient client, SstDbContext db, IOptions<GNesisOptions> opcoes, ILogger<GNesisPedidosSyncService> log)
{
    // Linhas fechadas ficam este tempo para o pop-up de material recebido mostrar o prazo previsto.
    public const int DiasRetencaoFechados = 120;
    // Prazo de reposição da obra = mediana (emissão da OC -> 1º recebimento) dos pedidos dos últimos 180 dias.
    public const int DiasHistoricoPrazo = 180;
    public const int MinimoAmostrasPrazo = 3;
    public const int PrazoMaximoDias = 120;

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
                linha.EmitidoEm = p.OrdemCompra?.DataEmissao ?? linha.EmitidoEm;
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

        await PreencherPrimeiroRecebimentoAsync(existentes.Values, agoraUtc, ct);
        var obrasComPrazo = await AtualizarPrazoDasObrasAsync(existentes.Values, agoraUtc, ct);

        await db.SaveChangesAsync(ct);
        var resultado = new ResultadoPedidosGNesisSync(pedidos.Count, vistos.Count, fechados, removidos, obrasComPrazo);
        log.LogInformation("G-NESIS pedidos: {Pedidos} pedido(s) em aberto lido(s), {Itens} item(ns) do SST a caminho, {Fechados} fechado(s), {Removidos} removido(s).",
            resultado.PedidosLidos, resultado.ItensEmAberto, resultado.Fechados, resultado.Removidos);
        return resultado;
    }

    // Data do 1º recebimento do pedido, lida dos recebimentos já importados (pedidoId do payload). Só para itens que já
    // receberam algo ou fecharam há pouco, para não varrer a tabela toda a cada rodada.
    private async Task PreencherPrimeiroRecebimentoAsync(IEnumerable<PedidoGNesisItem> linhas, DateTime agoraUtc, CancellationToken ct)
    {
        var desde = agoraUtc.AddDays(-15);
        var candidatos = linhas.Where(l => l.EmitidoEm != null && l.PrimeiroRecebimentoEm == null
            && (l.QuantidadeRecebida > 0 || !l.EmAberto) && l.VistoEmUtc >= desde).GroupBy(l => l.PedidoCodigo).ToList();
        foreach (var g in candidatos)
        {
            var codigo = g.Key;
            var jsons = await db.Set<GsupriRecebimento>().AsNoTracking()
                .Where(r => r.DadosJson.Contains(codigo)).Select(r => r.DadosJson).ToListAsync(ct);
            var datas = jsons.Select(LerPayload)
                .Where(x => x is { Cancelado: false } && string.Equals((x.PedidoId ?? "").Trim(), codigo, StringComparison.OrdinalIgnoreCase))
                .Select(x => x!.RecebidoEm).ToList();
            if (datas.Count == 0) continue;
            var primeira = datas.Min();
            foreach (var l in g) l.PrimeiroRecebimentoEm = primeira;
        }
    }

    private static RecebimentoGsupriPayload? LerPayload(string json)
    {
        try { return JsonSerializer.Deserialize<RecebimentoGsupriPayload>(json); }
        catch (JsonException) { return null; }
    }

    // Grava na obra o prazo medido. Com menos de 3 pedidos no período, mantém o que estava (padrão 15 ou o último calculado).
    private async Task<int> AtualizarPrazoDasObrasAsync(IEnumerable<PedidoGNesisItem> linhas, DateTime agoraUtc, CancellationToken ct)
    {
        var porObra = AmostrasPorObra(linhas, agoraUtc);
        var prazos = porObra.Select(kv => (Obra: kv.Key, Dias: PrazoMediano(kv.Value), Amostras: kv.Value.Count))
            .Where(x => x.Dias != null).ToList();
        if (prazos.Count == 0) return 0;
        var ids = prazos.Select(x => x.Obra).ToList();
        var obras = await db.Obras.Where(o => ids.Contains(o.Id)).ToDictionaryAsync(o => o.Id, ct);
        foreach (var (obraId, dias, amostras) in prazos)
        {
            if (!obras.TryGetValue(obraId, out var obra)) continue;
            obra.PrazoReposicaoEpiDias = dias!.Value;
            obra.PrazoReposicaoEpiAmostras = amostras;
            obra.PrazoReposicaoEpiCalculadoEmUtc = agoraUtc;
        }
        return prazos.Count;
    }

    // Uma amostra por (obra, pedido): dias entre a emissão da OC e o 1º recebimento.
    public static Dictionary<Guid, List<double>> AmostrasPorObra(IEnumerable<PedidoGNesisItem> linhas, DateTime agoraUtc)
    {
        var desde = agoraUtc.AddDays(-DiasHistoricoPrazo);
        return linhas
            .Where(l => l.ObraId != null && l.EmitidoEm != null && l.PrimeiroRecebimentoEm != null
                && l.PrimeiroRecebimentoEm.Value.UtcDateTime >= desde)
            .GroupBy(l => (Obra: l.ObraId!.Value, l.PedidoCodigo))
            .Select(g => (g.Key.Obra, Dias: (g.Min(x => x.PrimeiroRecebimentoEm!.Value) - g.Min(x => x.EmitidoEm!.Value)).TotalDays))
            .Where(x => x.Dias >= 0 && x.Dias <= 365)
            .GroupBy(x => x.Obra)
            .ToDictionary(g => g.Key, g => g.Select(x => x.Dias).ToList());
    }

    public static int? PrazoMediano(IReadOnlyList<double> dias)
    {
        if (dias.Count < MinimoAmostrasPrazo) return null;
        var ordenados = dias.OrderBy(d => d).ToList();
        var meio = ordenados.Count / 2;
        var mediana = ordenados.Count % 2 == 1 ? ordenados[meio] : (ordenados[meio - 1] + ordenados[meio]) / 2;
        return Math.Clamp((int)Math.Ceiling(mediana), 1, PrazoMaximoDias);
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
