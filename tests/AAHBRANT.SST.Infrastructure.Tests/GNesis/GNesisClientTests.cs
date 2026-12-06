using System.Net;
using System.Text;
using AAHBRANT.SST.Infrastructure.Integracao.GNesis;
using Microsoft.Extensions.Options;

namespace AAHBRANT.SST.Infrastructure.Tests.GNesis;

public class GNesisClientTests
{
    private sealed class Fake(Func<Uri, HttpResponseMessage> responder) : HttpMessageHandler
    {
        public List<(Uri Uri, string? Chave)> Chamadas { get; } = [];
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage req, CancellationToken ct)
        {
            Chamadas.Add((req.RequestUri!, req.Headers.TryGetValues("x-api-key", out var v) ? v.Single() : null));
            return Task.FromResult(responder(req.RequestUri!));
        }
    }

    private static HttpResponseMessage Json(string json, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    private static string Pagina(int pagina, int totalPaginas, string codigo) =>
        "{\"dados\":[{\"codigo\":\"" + codigo + "\",\"codigo_cc\":\"CC01\",\"pedido_codigo\":\"PED-1\"," +
        "\"pedido_status\":\"RECEBIDO\",\"data_recebimento\":\"2026-12-05T14:00:00.000Z\",\"itens\":[],\"nao_conformidades\":[]}]," +
        "\"paginacao\":{\"pagina\":" + pagina + ",\"por_pagina\":1,\"total\":2,\"total_paginas\":" + totalPaginas + "}}";

    private static GNesisClient Criar(Fake fake) =>
        new(new HttpClient(fake) { BaseAddress = new Uri("https://api.teste") },
            Options.Create(new GNesisOptions { ApiKey = "CHAVE-TESTE", PorPagina = 1 }))
        { Esperar = (_, _) => Task.CompletedTask };

    [Fact]
    public async Task PercorreTodasAsPaginas_EnviaChaveNoHeader()
    {
        // EndsWith: "por_pagina=1" também contém "pagina=1".
        var fake = new Fake(uri => uri.Query.EndsWith("pagina=1") ? Json(Pagina(1, 2, "REC-1")) : Json(Pagina(2, 2, "REC-2")));
        var lista = await Criar(fake).ListarRecebimentosAsync(new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero), default);

        Assert.Equal(new[] { "REC-1", "REC-2" }, lista.Select(r => r.Codigo).ToArray());
        Assert.All(fake.Chamadas, c => Assert.Equal("CHAVE-TESTE", c.Chave));
        Assert.Contains("data_inicio=2026-12-01", fake.Chamadas[0].Uri.Query);
        Assert.Contains("/externo/qualidade/recebimentos", fake.Chamadas[0].Uri.AbsolutePath);
    }

    [Fact]
    public async Task ListarObras_PercorrePaginas_LeEnderecoNuloOuPreenchido()
    {
        string Obra(string codigo, string endereco) => "{\"codigo\":\"" + codigo + "\",\"nome\":\"Obra " + codigo + "\",\"nome_completo\":\"Completo\",\"status\":\"ATIVO\",\"endereco\":" + endereco + "}";
        string Pag(int p, string dado) => "{\"dados\":[" + dado + "],\"paginacao\":{\"pagina\":" + p + ",\"por_pagina\":1,\"total\":2,\"total_paginas\":2}}";
        var fake = new Fake(uri => uri.Query.EndsWith("pagina=1")
            ? Json(Pag(1, Obra("034", "null")))
            : Json(Pag(2, Obra("056", "{\"cep\":\"58000000\",\"logradouro\":\"Rua A\",\"numero\":\"10\",\"complemento\":null,\"bairro\":\"Centro\",\"cidade\":\"João Pessoa\",\"uf\":\"PB\",\"pais\":\"Brasil\"}"))));
        var lista = await Criar(fake).ListarObrasAsync(default);

        Assert.Equal(new[] { "034", "056" }, lista.Select(o => o.Codigo).ToArray());
        Assert.Null(lista[0].Endereco);
        Assert.Equal("PB", lista[1].Endereco!.Uf);
        Assert.Contains("/externo/qualidade/obras", fake.Chamadas[0].Uri.AbsolutePath);
        Assert.All(fake.Chamadas, c => Assert.Equal("CHAVE-TESTE", c.Chave));
    }

    [Fact]
    public async Task ListarPedidos_PedeSoEmAberto_ENuncaODetalheComPrecos()
    {
        const string corpo = "{\"dados\":[{\"codigo\":\"PED-1\",\"centro_custo\":{\"codigo\":\"CC01\"},\"status\":\"EM_ENTREGA\"," +
            "\"data_prazo\":\"2026-12-10T00:00:00.000Z\",\"novas_datas\":[],\"prazo_efetivo\":\"2026-12-10T00:00:00.000Z\",\"atrasado\":false," +
            "\"ordem_compra\":{\"codigo\":\"OC-1\",\"valor_total\":15000},\"fornecedor\":{\"cpf_cnpj\":\"1\",\"razao_social_nome\":\"F\",\"nome_fantasia\":null}," +
            "\"itens\":[{\"id\":101,\"insumo_id\":\"INS-001\",\"descricao\":\"Luva\",\"unidade\":\"PAR\",\"quantidade_pedida\":100,\"quantidade_recebida\":40,\"quantidade_pendente\":60}]}]," +
            "\"paginacao\":{\"pagina\":1,\"por_pagina\":200,\"total\":1,\"total_paginas\":1}}";
        var fake = new Fake(_ => Json(corpo));
        var lista = await Criar(fake).ListarPedidosEmAbertoAsync(default);

        Assert.Equal(60, Assert.Single(Assert.Single(lista).Itens!).QuantidadePendente);
        Assert.Equal("/externo/qualidade/pedidos", fake.Chamadas[0].Uri.AbsolutePath);
        Assert.Contains("status=EM_ENTREGA,ENTREGUE_PARCIALMENTE", Uri.UnescapeDataString(fake.Chamadas[0].Uri.Query));
    }

    [Fact]
    public async Task DataRecebimentoNula_Deserializa()
    {
        var json = Pagina(1, 1, "REC-1").Replace("\"2026-12-05T14:00:00.000Z\"", "null");
        var lista = await Criar(new Fake(_ => Json(json))).ListarRecebimentosAsync(DateTimeOffset.UtcNow, default);
        Assert.Null(Assert.Single(lista).DataRecebimento);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task ChaveVazia_LancaExcecaoSemChamarAApi(string chave)
    {
        var fake = new Fake(_ => Json(Pagina(1, 1, "REC-1")));
        var cliente = new GNesisClient(new HttpClient(fake) { BaseAddress = new Uri("https://api.teste") },
            Options.Create(new GNesisOptions { ApiKey = chave }));
        var ex = await Assert.ThrowsAsync<GNesisException>(() => cliente.ListarRecebimentosAsync(DateTimeOffset.UtcNow, default));
        Assert.Equal("Chave de API do G-NESIS não configurada.", ex.Message);
        Assert.Empty(fake.Chamadas);
    }

    [Fact]
    public async Task Resposta429_AguardaETentaDeNovo()
    {
        var chamadas = 0;
        var fake = new Fake(_ => ++chamadas == 1
            ? Json("{\"errors\":{\"default\":\"Muitas requisições em pouco tempo. Aguarde 2 segundo(s) e tente novamente.\"}}", HttpStatusCode.TooManyRequests)
            : Json(Pagina(1, 1, "REC-1")));
        var lista = await Criar(fake).ListarRecebimentosAsync(DateTimeOffset.UtcNow, default);
        Assert.Single(lista);
        Assert.Equal(2, fake.Chamadas.Count);
    }

    [Fact]
    public async Task Erro401_LancaExcecaoSemVazarAChave()
    {
        var fake = new Fake(_ => Json("{\"errors\":{\"default\":\"Chave de API inválida, revogada ou expirada.\"}}", HttpStatusCode.Unauthorized));
        var ex = await Assert.ThrowsAsync<GNesisException>(() => Criar(fake).ListarRecebimentosAsync(DateTimeOffset.UtcNow, default));
        Assert.Contains("401", ex.Message);
        Assert.DoesNotContain("CHAVE-TESTE", ex.Message);
    }
}
