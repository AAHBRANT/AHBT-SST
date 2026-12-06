using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;

namespace AAHBRANT.SST.Infrastructure.Integracao.GNesis;

public class GNesisException(string mensagem) : Exception(mensagem);

public interface IGNesisClient
{
    Task<IReadOnlyList<RecebimentoGNesis>> ListarRecebimentosAsync(DateTimeOffset desde, CancellationToken ct);
    Task<IReadOnlyList<CentroCustoGNesis>> ListarObrasAsync(CancellationToken ct);
    Task<IReadOnlyList<PedidoGNesis>> ListarPedidosEmAbertoAsync(CancellationToken ct);
}

public partial class GNesisClient(HttpClient http, IOptions<GNesisOptions> opcoes) : IGNesisClient
{
    // Injetável para os testes não esperarem de verdade.
    public Func<TimeSpan, CancellationToken, Task> Esperar { get; init; } = Task.Delay;

    public async Task<IReadOnlyList<RecebimentoGNesis>> ListarRecebimentosAsync(DateTimeOffset desde, CancellationToken ct)
    {
        var porPagina = Math.Clamp(opcoes.Value.PorPagina, 1, 200);
        var inicio = desde.UtcDateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        return await ListarPaginadoAsync<RecebimentoGNesis>(
            pagina => $"/externo/qualidade/recebimentos?data_inicio={inicio}&ordem=asc&por_pagina={porPagina}&pagina={pagina}", ct);
    }

    // Centros de custo do G-NESIS (as "obras"). Somente leitura.
    public async Task<IReadOnlyList<CentroCustoGNesis>> ListarObrasAsync(CancellationToken ct)
    {
        var porPagina = Math.Clamp(opcoes.Value.PorPagina, 1, 200);
        return await ListarPaginadoAsync<CentroCustoGNesis>(
            pagina => $"/externo/qualidade/obras?por_pagina={porPagina}&pagina={pagina}", ct);
    }

    // Pedidos ainda com material a chegar. Somente a lista (sem /pedidos/detalhe, que traz preços).
    public async Task<IReadOnlyList<PedidoGNesis>> ListarPedidosEmAbertoAsync(CancellationToken ct)
    {
        var porPagina = Math.Clamp(opcoes.Value.PorPagina, 1, 200);
        return await ListarPaginadoAsync<PedidoGNesis>(
            pagina => $"/externo/qualidade/pedidos?status=EM_ENTREGA,ENTREGUE_PARCIALMENTE&incluir_itens=true&ordenar_por=data_prazo&ordem=asc&por_pagina={porPagina}&pagina={pagina}", ct);
    }

    private async Task<List<T>> ListarPaginadoAsync<T>(Func<int, string> rota, CancellationToken ct)
    {
        var todos = new List<T>();
        int pagina = 1, totalPaginas;
        do
        {
            var resposta = await GetAsync<T>(rota(pagina), ct);
            todos.AddRange(resposta.Dados ?? []);
            totalPaginas = resposta.Paginacao?.TotalPaginas ?? 0;
            pagina++;
        } while (pagina <= totalPaginas);
        return todos;
    }

    private async Task<PaginaGNesis<T>> GetAsync<T>(string url, CancellationToken ct)
    {
        for (var tentativa = 1; ; tentativa++)
        {
            var chave = (opcoes.Value.ApiKey ?? "").Trim();
            if (chave.Length == 0) throw new GNesisException("Chave de API do G-NESIS não configurada.");
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            req.Headers.Add("x-api-key", chave);
            using var resp = await http.SendAsync(req, ct);
            if (resp.StatusCode == HttpStatusCode.TooManyRequests && tentativa < 4)
            {
                await Esperar(TimeSpan.FromSeconds(SegundosSugeridos(await resp.Content.ReadAsStringAsync(ct))), ct);
                continue;
            }
            // Mensagem só com status e rota (sem query): nunca inclui header nem chave.
            if (!resp.IsSuccessStatusCode)
                throw new GNesisException($"G-NESIS respondeu {(int)resp.StatusCode} em {url.Split('?')[0]}.");
            return await resp.Content.ReadFromJsonAsync<PaginaGNesis<T>>(ct)
                ?? throw new GNesisException("Resposta vazia do G-NESIS.");
        }
    }

    private static int SegundosSugeridos(string corpo)
    {
        var m = SegundosRegex().Match(corpo);
        return m.Success && int.TryParse(m.Groups[1].Value, out var s) ? Math.Clamp(s, 1, 60) : 5;
    }

    [GeneratedRegex(@"(\d+)\s*segundo", RegexOptions.IgnoreCase)]
    private static partial Regex SegundosRegex();
}
