# Recebimentos G-NESIS → Estoque de EPI/EPC/Uniforme — Plano de Implementação

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** O SST busca sozinho, na API do G-NESIS, os recebimentos de materiais e dá entrada automática nos estoques de EPI, EPC e uniforme, sem redigitação e sem depender de a equipe do G-SUPRI enviar webhook.

**Architecture:** Um `BackgroundService` no **Worker** consulta `GET /externo/qualidade/recebimentos` a cada 15 min (janela móvel de 30 dias), converte cada recebimento no `RecebimentoGsupriPayload` que já existe e entrega ao `IIntegracaoGsupriService.ReceberAsync` — que já cuida de idempotência, versões, vínculos de obra/produto, conversão de unidade, estorno e movimentação de estoque. Nada do motor de estoque é reescrito.

**Tech Stack:** .NET (Worker + Infrastructure), EF Core, `HttpClient` tipado, xUnit com EF InMemory (padrão de `tests/AAHBRANT.SST.Infrastructure.Tests/Gsupri/IntegracaoGsupriTests.cs`).

**Spec:** `docs/integracoes/g-supri.md` (contrato interno de recebimentos) + `Guia_Integracao_API_GNESIS_Qualidade_v1.1_2026-12-03.md` (guia da TI, seções 6, 7.7, 8.5, 8.6, 9, 10 — fica fora do repositório porque contém credencial).

## Global Constraints

- Somente `GET`. Nenhuma chamada grava no G-NESIS.
- Chave de API **nunca** em código, appsettings versionado, log, exceção, doc ou memória. Local: `dotnet user-secrets` do projeto Worker. Servidor: secret `GNesis__ApiKey` do container do **Worker** (o CI não sincroniza secrets do Api/Worker — configurar à mão).
- Limite do G-NESIS: 300 req/min, `por_pagina` de 1 a 200. Resposta 429 traz "Aguarde N segundo(s)".
- Não consultar `/pedidos/detalhe` nem guardar preço, valor de OC/NF ou links de NF (dados comerciais sigilosos, seção 13 do guia).
- Polling roda **somente no Worker** (`AddInfrastructure` é chamado também pela Api; registrar lá duplicaria a rodada).
- Segurança de estoque: `AplicarRecebimentosAPartirDe` é obrigatório (recebimentos anteriores já estão na contagem física) e `Simular` nasce `true`.
- Fonte única: com o polling ligado, o webhook `POST /api/integracoes/gsupri/v1/recebimentos` deve ficar sem uso (`IntegracaoGsupri__Habilitada=false`), senão a entrada duplica.
- Código, comentários e mensagens em português do Brasil, como o restante do projeto.
- Trabalhar em branch nova a partir de `master` (`feat/gnesis-recebimentos-estoque`), de preferência em worktree — a pasta tem alterações não commitadas de outras frentes.
- Nada de deploy, migration em ambiente ou push sem ordem expressa do usuário.
- Commits terminam com `Co-Authored-By: Claude Sonnet 5.5 <noreply@anthropic.com>`.

## Estrutura de arquivos

| Arquivo | Responsabilidade |
|---|---|
| Create `src/AAHBRANT.SST.Infrastructure/Integracao/GNesis/GNesisOptions.cs` | Configuração (seção `GNesis`) |
| Create `src/AAHBRANT.SST.Infrastructure/Integracao/GNesis/GNesisModelos.cs` | DTOs da resposta da API (só os campos usados) |
| Create `src/AAHBRANT.SST.Infrastructure/Integracao/GNesis/GNesisClient.cs` | HTTP: paginação, header, retentativa em 429, erros sem vazar chave |
| Create `src/AAHBRANT.SST.Infrastructure/Integracao/GNesis/GNesisRecebimentoMapper.cs` | Função pura: recebimento G-NESIS → `RecebimentoGsupriPayload` |
| Create `src/AAHBRANT.SST.Infrastructure/Integracao/GNesis/GNesisRecebimentosSyncService.cs` | Uma rodada: ler, filtrar, versionar, entregar ao serviço G-SUPRI |
| Create `src/AAHBRANT.SST.Infrastructure/Integracao/GNesis/GNesisPollingService.cs` | `BackgroundService` com timer |
| Create `src/AAHBRANT.SST.Infrastructure/Integracao/GNesis/GNesisRegistro.cs` | `AddGNesis(...)`: DI + registro condicional do polling |
| Modify `src/AAHBRANT.SST.Worker/Program.cs` | Chamar `AddGNesis` |
| Modify `src/AAHBRANT.SST.Worker/appsettings.json` | Seção `GNesis` com padrões seguros |
| Modify `docs/integracoes/g-supri.md` | Seção "Origem alternativa: API G-NESIS" |
| Create `tests/AAHBRANT.SST.Infrastructure.Tests/GNesis/GNesisFabrica.cs` | Builders de teste compartilhados |
| Create `tests/AAHBRANT.SST.Infrastructure.Tests/GNesis/GNesisClientTests.cs` | Testes do cliente |
| Create `tests/AAHBRANT.SST.Infrastructure.Tests/GNesis/GNesisRecebimentoMapperTests.cs` | Testes do mapeamento |
| Create `tests/AAHBRANT.SST.Infrastructure.Tests/GNesis/GNesisRecebimentosSyncServiceTests.cs` | Testes da rodada (estoque real em InMemory) |

## Mapeamento de campos (referência para todas as tasks)

| G-NESIS (`/externo/qualidade/recebimentos`) | `RecebimentoGsupriPayload` |
|---|---|
| `codigo` | `RecebimentoId` (trim + maiúsculas) |
| `pedido_codigo` | `PedidoId` (trim) |
| `codigo_cc` | `ObraCodigo` (trim + maiúsculas) → vínculo em `GsupriObra` |
| `fornecedor.cpf_cnpj` (só dígitos) | `FornecedorDocumento`; sem fornecedor → `"NAO-INFORMADO"` |
| `numero_nf` ou `nota_fiscal.numero` | `NumeroNota`; sem nenhum → `"S/N"` |
| `data_recebimento` | `RecebidoEm` |
| — (a API não tem flag de cancelamento no recebimento) | `Cancelado = false` sempre (pedido cancelado após entrega parcial pode ter material recebido; estorno o tiraria do estoque) |
| `itens[].id` | `ItemId` (texto) |
| `itens[].insumo_id` | `ProdutoCodigo` → vínculo em `GsupriProduto` |
| `itens[].descricao` / `unidade` | `Descricao` / `Unidade` |
| `itens[].quantidade_recebida` | `QuantidadeRecebida` |
| NC `ABERTA`/`EM_TRATATIVA` do item (ou sem item) | `TemNaoConformidade` |
| — (a API não tem "liberada") | `QuantidadeLiberada = null` → o serviço libera tudo, exceto item com não conformidade (regra já existente em `IntegracaoGsupriService.ProcessarAsync`) |
| — | `EventoId = "GNESIS-{recebimento}-V{versao}"`, `Versao` = última versão guardada + 1 |

---

### Task 1: Configuração, modelos e cliente HTTP

**Files:**
- Create: `src/AAHBRANT.SST.Infrastructure/Integracao/GNesis/GNesisOptions.cs`
- Create: `src/AAHBRANT.SST.Infrastructure/Integracao/GNesis/GNesisModelos.cs`
- Create: `src/AAHBRANT.SST.Infrastructure/Integracao/GNesis/GNesisClient.cs`
- Test: `tests/AAHBRANT.SST.Infrastructure.Tests/GNesis/GNesisClientTests.cs`

**Interfaces:**
- Produces:
  - `class GNesisOptions { bool Habilitada; bool Simular = true; string BaseUrl = "https://api.ahbtec.com.br"; string ApiKey; int IntervaloPollingMinutos = 15; int JanelaDias = 30; DateTimeOffset? AplicarRecebimentosAPartirDe; int PorPagina = 200; string[] PalavrasChaveDescoberta }`
  - `interface IGNesisClient { Task<IReadOnlyList<RecebimentoGNesis>> ListarRecebimentosAsync(DateTimeOffset desde, CancellationToken ct); }`
  - `class GNesisClient(HttpClient http, IOptions<GNesisOptions> opcoes) : IGNesisClient` com `public Func<TimeSpan, CancellationToken, Task> Esperar { get; init; }`
  - `class GNesisException(string mensagem) : Exception`
  - Records: `RecebimentoGNesis(Codigo, CodigoCc, PedidoCodigo, PedidoStatus, Fornecedor, DataRecebimento, NumeroNf, NotaFiscal, Itens, NaoConformidades)`, `FornecedorResumoGNesis(CpfCnpj, RazaoSocialNome)`, `NotaFiscalGNesis(Numero)`, `ItemRecebidoGNesis(Id, InsumoId, Descricao, Unidade, QuantidadeRecebida)`, `NaoConformidadeGNesis(Id, Status, ItemRecebimentoId)`, `PaginaGNesis<T>(Dados, Paginacao)`, `PaginacaoGNesis(Pagina, TotalPaginas, Total)`.

- [ ] **Step 1: Criar a branch**

```bash
git switch master && git pull --ff-only
git switch -c feat/gnesis-recebimentos-estoque
```

- [ ] **Step 2: Escrever os testes do cliente (falham: tipos não existem)**

`tests/AAHBRANT.SST.Infrastructure.Tests/GNesis/GNesisClientTests.cs`:

```csharp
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
        var fake = new Fake(uri => uri.Query.Contains("pagina=1") ? Json(Pagina(1, 2, "REC-1")) : Json(Pagina(2, 2, "REC-2")));
        var lista = await Criar(fake).ListarRecebimentosAsync(new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero), default);

        Assert.Equal(["REC-1", "REC-2"], lista.Select(r => r.Codigo));
        Assert.All(fake.Chamadas, c => Assert.Equal("CHAVE-TESTE", c.Chave));
        Assert.Contains("data_inicio=2026-12-01", fake.Chamadas[0].Uri.Query);
        Assert.Contains("/externo/qualidade/recebimentos", fake.Chamadas[0].Uri.AbsolutePath);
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
```

- [ ] **Step 3: Rodar e ver falhar**

Run: `dotnet test tests/AAHBRANT.SST.Infrastructure.Tests --filter "FullyQualifiedName~GNesisClientTests"`
Expected: erro de compilação (`GNesisClient`/`GNesisOptions` não existem).

- [ ] **Step 4: Implementar opções e modelos**

`GNesisOptions.cs`:

```csharp
namespace AAHBRANT.SST.Infrastructure.Integracao.GNesis;

// Seção "GNesis". ApiKey vem SEMPRE de user-secrets (local) ou secret do container do Worker (servidor).
public class GNesisOptions
{
    public bool Habilitada { get; set; }
    // Simular = true só registra em log o que seria aplicado; não toca no estoque.
    public bool Simular { get; set; } = true;
    public string BaseUrl { get; set; } = "https://api.ahbtec.com.br";
    public string ApiKey { get; set; } = "";
    public int IntervaloPollingMinutos { get; set; } = 15;
    public int JanelaDias { get; set; } = 30;
    // Obrigatório: recebimentos anteriores a esta data já estão na contagem física do estoque.
    public DateTimeOffset? AplicarRecebimentosAPartirDe { get; set; }
    public int PorPagina { get; set; } = 200;
    // Itens ainda sem vínculo só entram (como pendência para vincular) se a descrição contiver uma destas palavras.
    public string[] PalavrasChaveDescoberta { get; set; } =
    [
        "capacete", "luva", "bota", "botina", "óculos", "oculos", "protetor", "colete", "cinto de seguran",
        "máscara", "mascara", "respirador", "uniforme", "camisa", "calça", "calca"
    ];
}
```

`GNesisModelos.cs`:

```csharp
using System.Text.Json.Serialization;

namespace AAHBRANT.SST.Infrastructure.Integracao.GNesis;

// Somente os campos que o SST usa. Campos novos da API são ignorados (guia, seção 12).
public record PaginacaoGNesis(
    [property: JsonPropertyName("pagina")] int Pagina,
    [property: JsonPropertyName("total_paginas")] int TotalPaginas,
    [property: JsonPropertyName("total")] int Total);

public record PaginaGNesis<T>(
    [property: JsonPropertyName("dados")] List<T> Dados,
    [property: JsonPropertyName("paginacao")] PaginacaoGNesis Paginacao);

public record FornecedorResumoGNesis(
    [property: JsonPropertyName("cpf_cnpj")] string? CpfCnpj,
    [property: JsonPropertyName("razao_social_nome")] string? RazaoSocialNome);

public record NotaFiscalGNesis([property: JsonPropertyName("numero")] string? Numero);

public record ItemRecebidoGNesis(
    [property: JsonPropertyName("id")] long Id,
    [property: JsonPropertyName("insumo_id")] string? InsumoId,
    [property: JsonPropertyName("descricao")] string? Descricao,
    [property: JsonPropertyName("unidade")] string? Unidade,
    [property: JsonPropertyName("quantidade_recebida")] decimal? QuantidadeRecebida);

public record NaoConformidadeGNesis(
    [property: JsonPropertyName("id")] long Id,
    [property: JsonPropertyName("status")] string? Status,
    [property: JsonPropertyName("itemRecebimentoId")] long? ItemRecebimentoId);

public record RecebimentoGNesis(
    [property: JsonPropertyName("codigo")] string Codigo,
    [property: JsonPropertyName("codigo_cc")] string CodigoCc,
    [property: JsonPropertyName("pedido_codigo")] string PedidoCodigo,
    [property: JsonPropertyName("pedido_status")] string? PedidoStatus,
    [property: JsonPropertyName("fornecedor")] FornecedorResumoGNesis? Fornecedor,
    [property: JsonPropertyName("data_recebimento")] DateTimeOffset DataRecebimento,
    [property: JsonPropertyName("numero_nf")] string? NumeroNf,
    [property: JsonPropertyName("nota_fiscal")] NotaFiscalGNesis? NotaFiscal,
    [property: JsonPropertyName("itens")] List<ItemRecebidoGNesis>? Itens,
    [property: JsonPropertyName("nao_conformidades")] List<NaoConformidadeGNesis>? NaoConformidades);
```

- [ ] **Step 5: Implementar o cliente**

`GNesisClient.cs`:

```csharp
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
}

public partial class GNesisClient(HttpClient http, IOptions<GNesisOptions> opcoes) : IGNesisClient
{
    // Injetável para os testes não esperarem de verdade.
    public Func<TimeSpan, CancellationToken, Task> Esperar { get; init; } = Task.Delay;

    public async Task<IReadOnlyList<RecebimentoGNesis>> ListarRecebimentosAsync(DateTimeOffset desde, CancellationToken ct)
    {
        var porPagina = Math.Clamp(opcoes.Value.PorPagina, 1, 200);
        var inicio = desde.UtcDateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var todos = new List<RecebimentoGNesis>();
        int pagina = 1, totalPaginas;
        do
        {
            var url = $"/externo/qualidade/recebimentos?data_inicio={inicio}&ordem=asc&por_pagina={porPagina}&pagina={pagina}";
            var resposta = await GetAsync(url, ct);
            todos.AddRange(resposta.Dados ?? []);
            totalPaginas = resposta.Paginacao?.TotalPaginas ?? 0;
            pagina++;
        } while (pagina <= totalPaginas);
        return todos;
    }

    private async Task<PaginaGNesis<RecebimentoGNesis>> GetAsync(string url, CancellationToken ct)
    {
        for (var tentativa = 1; ; tentativa++)
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            req.Headers.Add("x-api-key", opcoes.Value.ApiKey);
            using var resp = await http.SendAsync(req, ct);
            if (resp.StatusCode == HttpStatusCode.TooManyRequests && tentativa < 4)
            {
                await Esperar(TimeSpan.FromSeconds(SegundosSugeridos(await resp.Content.ReadAsStringAsync(ct))), ct);
                continue;
            }
            // Mensagem só com status e rota (sem query): nunca inclui header nem chave.
            if (!resp.IsSuccessStatusCode)
                throw new GNesisException($"G-NESIS respondeu {(int)resp.StatusCode} em {url.Split('?')[0]}.");
            return await resp.Content.ReadFromJsonAsync<PaginaGNesis<RecebimentoGNesis>>(ct)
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
```

- [ ] **Step 6: Rodar e ver passar**

Run: `dotnet test tests/AAHBRANT.SST.Infrastructure.Tests --filter "FullyQualifiedName~GNesisClientTests"`
Expected: 3 testes PASS.

- [ ] **Step 7: Commit**

```bash
git add src/AAHBRANT.SST.Infrastructure/Integracao/GNesis tests/AAHBRANT.SST.Infrastructure.Tests/GNesis
git commit -m "feat(gnesis): cliente da API de recebimentos com paginacao e retentativa em 429

Co-Authored-By: Claude Sonnet 5.5 <noreply@anthropic.com>"
```

---

### Task 2: Mapeamento recebimento G-NESIS → payload G-SUPRI

**Files:**
- Create: `src/AAHBRANT.SST.Infrastructure/Integracao/GNesis/GNesisRecebimentoMapper.cs`
- Create: `tests/AAHBRANT.SST.Infrastructure.Tests/GNesis/GNesisFabrica.cs`
- Test: `tests/AAHBRANT.SST.Infrastructure.Tests/GNesis/GNesisRecebimentoMapperTests.cs`

**Interfaces:**
- Consumes: `RecebimentoGNesis` e demais records da Task 1; `RecebimentoGsupriPayload`, `ItemGsupriPayload` (`AAHBRANT.SST.Application.IntegracaoGsupri`).
- Produces:
  - `record FiltroGNesis(IReadOnlySet<(string Produto, string Unidade)> Vinculados, IReadOnlySet<(string Produto, string Unidade)> Ignorados, IReadOnlyList<string> PalavrasChave)`
  - `static class GNesisRecebimentoMapper { static RecebimentoGsupriPayload? Mapear(RecebimentoGNesis r, FiltroGNesis filtro); }` — devolve `null` quando nenhum item é relevante; `EventoId = ""` e `Versao = 0` (quem envia preenche).
  - `static class GNesisFabrica { static RecebimentoGNesis Recebimento(string codigo = "REC-1", decimal qtd = 120, string pedidoStatus = "RECEBIDO", string descricao = "Capacete branco", DateTimeOffset? data = null, List<NaoConformidadeGNesis>? ncs = null); }`

- [ ] **Step 1: Criar o builder de teste**

`GNesisFabrica.cs`:

```csharp
using AAHBRANT.SST.Infrastructure.Integracao.GNesis;

namespace AAHBRANT.SST.Infrastructure.Tests.GNesis;

public static class GNesisFabrica
{
    public static RecebimentoGNesis Recebimento(string codigo = "REC-1", decimal qtd = 120, string pedidoStatus = "RECEBIDO",
        string descricao = "Capacete branco", DateTimeOffset? data = null, List<NaoConformidadeGNesis>? ncs = null) =>
        new(codigo, "CC01", "PED-1", pedidoStatus,
            new FornecedorResumoGNesis("12.345.678/0001-90", "Fornecedor Exemplo"),
            data ?? new DateTimeOffset(2026, 12, 5, 14, 0, 0, TimeSpan.Zero),
            "12345", null,
            [new ItemRecebidoGNesis(101, "INS-001", descricao, "SC", qtd)],
            ncs ?? []);

    public static FiltroGNesis Filtro(bool vinculado = true, bool ignorado = false, params string[] palavras) =>
        new(vinculado ? new HashSet<(string, string)> { ("INS-001", "SC") } : new HashSet<(string, string)>(),
            ignorado ? new HashSet<(string, string)> { ("INS-001", "SC") } : new HashSet<(string, string)>(),
            palavras);
}
```

- [ ] **Step 2: Escrever os testes do mapeamento (falham)**

`GNesisRecebimentoMapperTests.cs`:

```csharp
using AAHBRANT.SST.Infrastructure.Integracao.GNesis;

namespace AAHBRANT.SST.Infrastructure.Tests.GNesis;

public class GNesisRecebimentoMapperTests
{
    [Fact]
    public void ItemVinculado_MapeiaCamposENormaliza()
    {
        var p = GNesisRecebimentoMapper.Mapear(GNesisFabrica.Recebimento(codigo: " rec-1 "), GNesisFabrica.Filtro())!;
        Assert.Equal("REC-1", p.RecebimentoId);
        Assert.Equal("PED-1", p.PedidoId);
        Assert.Equal("CC01", p.ObraCodigo);
        Assert.Equal("12345678000190", p.FornecedorDocumento);
        Assert.Equal("12345", p.NumeroNota);
        Assert.False(p.Cancelado);
        Assert.Equal("", p.EventoId);
        Assert.Equal(0, p.Versao);
        var i = Assert.Single(p.Itens);
        Assert.Equal(("101", "INS-001", "SC", 120m), (i.ItemId, i.ProdutoCodigo, i.Unidade, i.QuantidadeRecebida));
        Assert.Null(i.QuantidadeLiberada);
        Assert.False(i.TemNaoConformidade);
    }

    [Fact]
    public void NaoConformidadeAberta_MarcaItem_ResolvidaNao()
    {
        var aberta = GNesisFabrica.Recebimento(ncs: [new(9, "ABERTA", 101)]);
        var resolvida = GNesisFabrica.Recebimento(ncs: [new(9, "RESOLVIDA", 101)]);
        var doRecebimentoInteiro = GNesisFabrica.Recebimento(ncs: [new(9, "EM_TRATATIVA", null)]);
        Assert.True(GNesisRecebimentoMapper.Mapear(aberta, GNesisFabrica.Filtro())!.Itens[0].TemNaoConformidade);
        Assert.False(GNesisRecebimentoMapper.Mapear(resolvida, GNesisFabrica.Filtro())!.Itens[0].TemNaoConformidade);
        Assert.True(GNesisRecebimentoMapper.Mapear(doRecebimentoInteiro, GNesisFabrica.Filtro())!.Itens[0].TemNaoConformidade);
    }

    [Fact]
    public void ItemSemVinculoESemPalavraChave_EhOmitido_RecebimentoVirNull()
    {
        var r = GNesisFabrica.Recebimento(descricao: "Cimento CP II 50 kg");
        Assert.Null(GNesisRecebimentoMapper.Mapear(r, GNesisFabrica.Filtro(vinculado: false, palavras: "capacete")));
    }

    [Fact]
    public void ItemSemVinculoComPalavraChave_EntraParaDescoberta()
    {
        var p = GNesisRecebimentoMapper.Mapear(GNesisFabrica.Recebimento(descricao: "Capacete branco classe B"),
            GNesisFabrica.Filtro(vinculado: false, palavras: "capacete"));
        Assert.NotNull(p);
    }

    [Fact]
    public void ProdutoIgnorado_NuncaEntra()
    {
        var r = GNesisFabrica.Recebimento();
        Assert.Null(GNesisRecebimentoMapper.Mapear(r, GNesisFabrica.Filtro(vinculado: false, ignorado: true, palavras: "capacete")));
    }

    [Fact]
    public void PedidoCancelado_NaoCancelaORecebimento()
    {
        var p = GNesisRecebimentoMapper.Mapear(GNesisFabrica.Recebimento(pedidoStatus: "CANCELADO"), GNesisFabrica.Filtro())!;
        Assert.False(p.Cancelado);
    }

    [Fact]
    public void SemNotaEFornecedor_UsaValoresSentinela()
    {
        var r = GNesisFabrica.Recebimento() with { NumeroNf = null, NotaFiscal = null, Fornecedor = null };
        var p = GNesisRecebimentoMapper.Mapear(r, GNesisFabrica.Filtro())!;
        Assert.Equal("S/N", p.NumeroNota);
        Assert.Equal("NAO-INFORMADO", p.FornecedorDocumento);
    }
}
```

- [ ] **Step 3: Rodar e ver falhar**

Run: `dotnet test tests/AAHBRANT.SST.Infrastructure.Tests --filter "FullyQualifiedName~GNesisRecebimentoMapperTests"`
Expected: erro de compilação (`GNesisRecebimentoMapper`/`FiltroGNesis` não existem).

- [ ] **Step 4: Implementar o mapeador**

`GNesisRecebimentoMapper.cs`:

```csharp
using AAHBRANT.SST.Application.IntegracaoGsupri;

namespace AAHBRANT.SST.Infrastructure.Integracao.GNesis;

public record FiltroGNesis(
    IReadOnlySet<(string Produto, string Unidade)> Vinculados,
    IReadOnlySet<(string Produto, string Unidade)> Ignorados,
    IReadOnlyList<string> PalavrasChave);

// Função pura. Normaliza exatamente como IntegracaoGsupriService (trim + maiúsculas, itens ordenados por ItemId),
// para que o conteúdo guardado e o novo sejam comparáveis byte a byte e não gerem versão à toa.
public static class GNesisRecebimentoMapper
{
    private static string N(string? s) => (s ?? "").Trim().ToUpperInvariant();

    public static RecebimentoGsupriPayload? Mapear(RecebimentoGNesis r, FiltroGNesis filtro)
    {
        if (string.IsNullOrWhiteSpace(r.Codigo) || string.IsNullOrWhiteSpace(r.CodigoCc) || string.IsNullOrWhiteSpace(r.PedidoCodigo))
            return null;

        var itens = new List<ItemGsupriPayload>();
        foreach (var i in r.Itens ?? [])
        {
            if (string.IsNullOrWhiteSpace(i.InsumoId) || i.QuantidadeRecebida is not decimal qtd) continue;
            var produto = N(i.InsumoId); var unidade = N(i.Unidade);
            if (unidade.Length is 0 or > 10) continue;
            if (filtro.Ignorados.Contains((produto, unidade))) continue;
            var descricao = (i.Descricao ?? "").Trim();
            var relevante = filtro.Vinculados.Contains((produto, unidade)) ||
                filtro.PalavrasChave.Any(p => descricao.Contains(p, StringComparison.OrdinalIgnoreCase));
            if (!relevante) continue;

            var temNc = (r.NaoConformidades ?? []).Any(n =>
                (n.Status is "ABERTA" or "EM_TRATATIVA") && (n.ItemRecebimentoId is null || n.ItemRecebimentoId == i.Id));
            itens.Add(new ItemGsupriPayload(
                ItemId: N(i.Id.ToString()), ProdutoCodigo: produto,
                Descricao: descricao.Length == 0 ? produto : descricao[..Math.Min(500, descricao.Length)],
                Unidade: unidade, QuantidadeRecebida: Math.Round(Math.Max(0, qtd), 6),
                QuantidadeLiberada: null, TemNaoConformidade: temNc));
        }
        if (itens.Count == 0) return null;

        var documento = new string((r.Fornecedor?.CpfCnpj ?? "").Where(char.IsDigit).ToArray());
        var nota = (r.NumeroNf ?? r.NotaFiscal?.Numero ?? "").Trim();
        return new RecebimentoGsupriPayload(
            EventoId: "", RecebimentoId: N(r.Codigo), Versao: 0, PedidoId: r.PedidoCodigo.Trim(), ObraCodigo: N(r.CodigoCc),
            FornecedorDocumento: documento.Length == 0 ? "NAO-INFORMADO" : documento[..Math.Min(20, documento.Length)],
            NumeroNota: nota.Length == 0 ? "S/N" : nota[..Math.Min(50, nota.Length)],
            ChaveNfe: null, RecebidoEm: r.DataRecebimento,
            Cancelado: false, // ver comentário no código: cancelamento do pedido não estorna estoque
            Itens: itens.OrderBy(x => x.ItemId, StringComparer.Ordinal).ToList());
    }
}
```

- [ ] **Step 5: Rodar e ver passar**

Run: `dotnet test tests/AAHBRANT.SST.Infrastructure.Tests --filter "FullyQualifiedName~GNesisRecebimentoMapperTests"`
Expected: 7 testes PASS.

- [ ] **Step 6: Commit**

```bash
git add src/AAHBRANT.SST.Infrastructure/Integracao/GNesis/GNesisRecebimentoMapper.cs tests/AAHBRANT.SST.Infrastructure.Tests/GNesis
git commit -m "feat(gnesis): mapeia recebimento do G-NESIS para o payload de recebimento do estoque

Co-Authored-By: Claude Sonnet 5.5 <noreply@anthropic.com>"
```

---

### Task 3: Rodada de sincronização (versionamento, corte, simulação, reprocesso)

**Files:**
- Create: `src/AAHBRANT.SST.Infrastructure/Integracao/GNesis/GNesisRecebimentosSyncService.cs`
- Test: `tests/AAHBRANT.SST.Infrastructure.Tests/GNesis/GNesisRecebimentosSyncServiceTests.cs`

**Interfaces:**
- Consumes: `IGNesisClient`, `GNesisOptions`, `GNesisRecebimentoMapper.Mapear`, `FiltroGNesis` (Tasks 1–2); `IIntegracaoGsupriService.ReceberAsync(RecebimentoGsupriPayload, CancellationToken)` e `.ReprocessarAsync(Guid, CancellationToken)`; entidades `GsupriProduto`, `GsupriRecebimento` (`RecebimentoExternoId`, `Versao`, `DadosJson`, `Status`).
- Produces:
  - `record ResultadoGNesisSync(int Lidos, int Enviados, int SemMudanca, int Reprocessados, int Falhas, bool Simulado)`
  - `class GNesisRecebimentosSyncService(IGNesisClient client, IIntegracaoGsupriService gsupri, SstDbContext db, IOptions<GNesisOptions> opcoes, ILogger<GNesisRecebimentosSyncService> log)` com `Task<ResultadoGNesisSync> SincronizarAsync(DateTimeOffset agora, CancellationToken ct)`.

- [ ] **Step 1: Escrever os testes (falham)**

`GNesisRecebimentosSyncServiceTests.cs`:

```csharp
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Infrastructure.Integracao.GNesis;
using AAHBRANT.SST.Infrastructure.Integracao.Gsupri;
using AAHBRANT.SST.Infrastructure.Persistencia;
using AAHBRANT.SST.Infrastructure.Seguranca;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace AAHBRANT.SST.Infrastructure.Tests.GNesis;

public class GNesisRecebimentosSyncServiceTests
{
    private sealed class ClienteFake : IGNesisClient
    {
        public List<RecebimentoGNesis> Itens { get; } = [];
        public Task<IReadOnlyList<RecebimentoGNesis>> ListarRecebimentosAsync(DateTimeOffset desde, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<RecebimentoGNesis>>(Itens.ToList());
    }

    private static readonly DateTimeOffset Agora = new(2026, 12, 6, 12, 0, 0, TimeSpan.Zero);

    private static async Task<(SstDbContext Db, IntegracaoGsupriService Gsupri, ClienteFake Cliente, GNesisOptions Opcoes, GNesisRecebimentosSyncService Sync)>
        Criar(bool vincularObra = true, bool simular = false, DateTimeOffset? corte = null)
    {
        var db = new SstDbContext(new DbContextOptionsBuilder<SstDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options, new CurrentUserService());
        var gsupri = new IntegracaoGsupriService(db, new CurrentUserService(), new ConfigurationBuilder().Build());
        var obra = new Obra { Nome = "Obra de teste", Codigo = "CC01" };
        var epi = new CatalogoEpi { Nome = "Capacete" };
        db.AddRange(obra, epi); await db.SaveChangesAsync();
        if (vincularObra) await gsupri.VincularObraAsync(new("CC01", obra.Id), default);
        await gsupri.VincularProdutoAsync(new("INS-001", "SC", "EPI", epi.Id, null, 1), default);
        var cliente = new ClienteFake();
        var opcoes = new GNesisOptions { Simular = simular, AplicarRecebimentosAPartirDe = corte ?? new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero) };
        var sync = new GNesisRecebimentosSyncService(cliente, gsupri, db, Options.Create(opcoes), NullLogger<GNesisRecebimentosSyncService>.Instance);
        return (db, gsupri, cliente, opcoes, sync);
    }

    [Fact]
    public async Task PrimeiraRodada_AplicaEstoque()
    {
        var (db, _, cliente, _, sync) = await Criar();
        cliente.Itens.Add(GNesisFabrica.Recebimento());
        var r = await sync.SincronizarAsync(Agora, default);
        Assert.Equal(1, r.Enviados);
        Assert.Equal(120, (await db.EstoquesEpi.SingleAsync()).Saldo);
        Assert.Equal("Processado", (await db.Set<GsupriRecebimento>().SingleAsync()).Status);
    }

    [Fact]
    public async Task SegundaRodadaSemMudanca_NaoDuplica()
    {
        var (db, _, cliente, _, sync) = await Criar();
        cliente.Itens.Add(GNesisFabrica.Recebimento());
        await sync.SincronizarAsync(Agora, default);
        var r = await sync.SincronizarAsync(Agora.AddMinutes(15), default);
        Assert.Equal(1, r.SemMudanca);
        Assert.Equal(0, r.Enviados);
        Assert.Equal(120, (await db.EstoquesEpi.SingleAsync()).Saldo);
        Assert.Single(await db.MovimentacoesEstoqueEpi.ToListAsync());
        Assert.Single(await db.Set<GsupriEvento>().ToListAsync());
    }

    [Fact]
    public async Task QuantidadeAlterada_GeraNovaVersaoAplicandoSoADiferenca()
    {
        var (db, _, cliente, _, sync) = await Criar();
        cliente.Itens.Add(GNesisFabrica.Recebimento(qtd: 120));
        await sync.SincronizarAsync(Agora, default);
        cliente.Itens.Clear(); cliente.Itens.Add(GNesisFabrica.Recebimento(qtd: 150));
        await sync.SincronizarAsync(Agora.AddMinutes(15), default);
        Assert.Equal(150, (await db.EstoquesEpi.SingleAsync()).Saldo);
        Assert.Equal(new[] { 30, 120 }, await db.MovimentacoesEstoqueEpi.OrderBy(m => m.Quantidade).Select(m => m.Quantidade).ToArrayAsync());
        Assert.Equal(2, (await db.Set<GsupriRecebimento>().SingleAsync()).Versao);
    }

    [Fact]
    public async Task ModoSimular_NaoAlteraEstoque()
    {
        var (db, _, cliente, _, sync) = await Criar(simular: true);
        cliente.Itens.Add(GNesisFabrica.Recebimento());
        var r = await sync.SincronizarAsync(Agora, default);
        Assert.True(r.Simulado);
        Assert.Equal(1, r.Enviados);
        Assert.Empty(await db.EstoquesEpi.ToListAsync());
        Assert.Empty(await db.Set<GsupriRecebimento>().ToListAsync());
    }

    [Fact]
    public async Task AnteriorAoCorte_EhIgnorado()
    {
        var (db, _, cliente, _, sync) = await Criar(corte: new DateTimeOffset(2026, 12, 10, 0, 0, 0, TimeSpan.Zero));
        cliente.Itens.Add(GNesisFabrica.Recebimento());
        var r = await sync.SincronizarAsync(Agora, default);
        Assert.Equal(0, r.Lidos);
        Assert.Empty(await db.Set<GsupriRecebimento>().ToListAsync());
    }

    [Fact]
    public async Task SemCorteConfigurado_LancaExcecao()
    {
        var (_, _, _, opcoes, sync) = await Criar();
        opcoes.AplicarRecebimentosAPartirDe = null;
        await Assert.ThrowsAsync<InvalidOperationException>(() => sync.SincronizarAsync(Agora, default));
    }

    [Fact]
    public async Task ObraSemVinculo_FicaPendente_EAplicaDepoisDeVincular()
    {
        var (db, gsupri, cliente, _, sync) = await Criar(vincularObra: false);
        cliente.Itens.Add(GNesisFabrica.Recebimento());
        await sync.SincronizarAsync(Agora, default);
        Assert.Equal("Pendente", (await db.Set<GsupriRecebimento>().SingleAsync()).Status);
        Assert.Empty(await db.EstoquesEpi.ToListAsync());

        var obra = await db.Obras.SingleAsync();
        await gsupri.VincularObraAsync(new("CC01", obra.Id), default);
        var r = await sync.SincronizarAsync(Agora.AddMinutes(15), default);
        Assert.Equal(1, r.Reprocessados);
        Assert.Equal(120, (await db.EstoquesEpi.SingleAsync()).Saldo);
    }

    [Fact]
    public async Task NaoConformidadeAberta_NaoLiberaEstoque()
    {
        var (db, _, cliente, _, sync) = await Criar();
        cliente.Itens.Add(GNesisFabrica.Recebimento(ncs: [new(9, "ABERTA", 101)]));
        await sync.SincronizarAsync(Agora, default);
        Assert.True((await db.EstoquesEpi.SingleOrDefaultAsync())?.Saldo is null or 0);
        Assert.Equal("Pendente", (await db.Set<GsupriRecebimento>().SingleAsync()).Status);
    }
}
```

- [ ] **Step 2: Rodar e ver falhar**

Run: `dotnet test tests/AAHBRANT.SST.Infrastructure.Tests --filter "FullyQualifiedName~GNesisRecebimentosSyncServiceTests"`
Expected: erro de compilação (`GNesisRecebimentosSyncService` não existe).

- [ ] **Step 3: Implementar a rodada**

`GNesisRecebimentosSyncService.cs`:

```csharp
using System.Text.Json;
using AAHBRANT.SST.Application.IntegracaoGsupri;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Infrastructure.Persistencia;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AAHBRANT.SST.Infrastructure.Integracao.GNesis;

public record ResultadoGNesisSync(int Lidos, int Enviados, int SemMudanca, int Reprocessados, int Falhas, bool Simulado);

// Uma rodada de leitura do G-NESIS. Idempotente: relê a janela inteira e só gera nova versão quando o conteúdo mudou.
// Registra em log apenas códigos (nunca preços, valores de NF ou links).
public class GNesisRecebimentosSyncService(
    IGNesisClient client, IIntegracaoGsupriService gsupri, SstDbContext db,
    IOptions<GNesisOptions> opcoes, ILogger<GNesisRecebimentosSyncService> log)
{
    private static readonly string[] StatusPendentes = ["Pendente", "PendenteRegularizacao"];

    public async Task<ResultadoGNesisSync> SincronizarAsync(DateTimeOffset agora, CancellationToken ct)
    {
        var o = opcoes.Value;
        var corte = o.AplicarRecebimentosAPartirDe ?? throw new InvalidOperationException(
            "GNesis:AplicarRecebimentosAPartirDe é obrigatório: evita somar ao estoque entradas que já estão na contagem física.");
        var desde = agora.AddDays(-Math.Max(1, o.JanelaDias));
        if (desde < corte) desde = corte;

        var recebimentos = (await client.ListarRecebimentosAsync(desde, ct))
            .Where(r => r.DataRecebimento >= corte).OrderBy(r => r.DataRecebimento).ToList();

        var produtos = await db.Set<GsupriProduto>().AsNoTracking()
            .Select(p => new { p.CodigoExterno, p.Unidade, p.Categoria }).ToListAsync(ct);
        var filtro = new FiltroGNesis(
            produtos.Where(p => p.Categoria != "IGNORAR").Select(p => (p.CodigoExterno, p.Unidade)).ToHashSet(),
            produtos.Where(p => p.Categoria == "IGNORAR").Select(p => (p.CodigoExterno, p.Unidade)).ToHashSet(),
            o.PalavrasChaveDescoberta);

        int enviados = 0, semMudanca = 0, reprocessados = 0, falhas = 0;
        foreach (var r in recebimentos)
        {
            var novo = GNesisRecebimentoMapper.Mapear(r, filtro);
            if (novo == null) continue;
            try
            {
                var atual = await db.Set<GsupriRecebimento>().AsNoTracking()
                    .Where(x => x.RecebimentoExternoId == novo.RecebimentoId)
                    .Select(x => new { x.Id, x.Versao, x.DadosJson, x.Status }).SingleOrDefaultAsync(ct);

                if (atual != null && MesmoConteudo(novo, atual.DadosJson))
                {
                    // Vínculo de obra/produto feito depois não muda o conteúdo: reprocessa o que ficou pendente.
                    if (!o.Simular && StatusPendentes.Contains(atual.Status))
                    { await gsupri.ReprocessarAsync(atual.Id, ct); reprocessados++; }
                    else semMudanca++;
                    continue;
                }

                var versao = (atual?.Versao ?? 0) + 1;
                if (o.Simular)
                {
                    log.LogInformation("[Simulação G-NESIS] Recebimento {Recebimento} v{Versao}: {Itens} item(ns), obra {Obra}.",
                        novo.RecebimentoId, versao, novo.Itens.Count, novo.ObraCodigo);
                    enviados++;
                    continue;
                }
                await gsupri.ReceberAsync(novo with { EventoId = $"GNESIS-{novo.RecebimentoId}-V{versao}", Versao = versao }, ct);
                enviados++;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Um recebimento problemático não pode travar os demais.
                falhas++;
                log.LogWarning(ex, "G-NESIS: falha ao processar o recebimento {Recebimento}.", novo.RecebimentoId);
            }
            finally
            {
                // Evita arrastar entidades de uma tentativa que falhou para o próximo recebimento.
                db.ChangeTracker.Clear();
            }
        }
        return new ResultadoGNesisSync(recebimentos.Count, enviados, semMudanca, reprocessados, falhas, o.Simular);
    }

    private static string Chave(RecebimentoGsupriPayload p) => JsonSerializer.Serialize(p with { EventoId = "", Versao = 0 });

    private static bool MesmoConteudo(RecebimentoGsupriPayload novo, string jsonGuardado)
    {
        var guardado = JsonSerializer.Deserialize<RecebimentoGsupriPayload>(jsonGuardado);
        return guardado != null && Chave(guardado) == Chave(novo);
    }
}
```

- [ ] **Step 4: Rodar e ver passar**

Run: `dotnet test tests/AAHBRANT.SST.Infrastructure.Tests --filter "FullyQualifiedName~GNesis"`
Expected: todos os testes de GNesis (3 + 7 + 8) PASS. Se `ValidationException` aparecer sem uso, remover o `using FluentValidation;`.

- [ ] **Step 5: Rodar os testes de G-SUPRI existentes (regressão)**

Run: `dotnet test tests/AAHBRANT.SST.Infrastructure.Tests --filter "FullyQualifiedName~Gsupri"`
Expected: PASS (nenhum arquivo existente foi alterado nesta task).

- [ ] **Step 6: Commit**

```bash
git add src/AAHBRANT.SST.Infrastructure/Integracao/GNesis/GNesisRecebimentosSyncService.cs tests/AAHBRANT.SST.Infrastructure.Tests/GNesis
git commit -m "feat(gnesis): rodada de sincronizacao de recebimentos com corte, simulacao e versionamento

Co-Authored-By: Claude Sonnet 5.5 <noreply@anthropic.com>"
```

---

### Task 4: Polling no Worker, configuração e documentação

**Files:**
- Create: `src/AAHBRANT.SST.Infrastructure/Integracao/GNesis/GNesisPollingService.cs`
- Create: `src/AAHBRANT.SST.Infrastructure/Integracao/GNesis/GNesisRegistro.cs`
- Modify: `src/AAHBRANT.SST.Worker/Program.cs` (logo após `builder.Services.AddInfrastructure(builder.Configuration);`)
- Modify: `src/AAHBRANT.SST.Worker/appsettings.json` (nova seção `GNesis`)
- Modify: `docs/integracoes/g-supri.md` (nova seção ao final)

**Interfaces:**
- Consumes: `GNesisRecebimentosSyncService.SincronizarAsync`, `GNesisOptions`, `GNesisClient`.
- Produces: `static IServiceCollection AddGNesis(this IServiceCollection services, IConfiguration configuration)`; `class GNesisPollingService : BackgroundService`.

- [ ] **Step 1: Criar o serviço de polling**

`GNesisPollingService.cs`:

```csharp
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AAHBRANT.SST.Infrastructure.Integracao.GNesis;

// Roda só no Worker. Intervalo mínimo de 5 min para respeitar o limite de 300 req/min da API com folga.
public class GNesisPollingService(IServiceScopeFactory escopos, IOptions<GNesisOptions> opcoes, ILogger<GNesisPollingService> log)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var o = opcoes.Value;
        if (o.AplicarRecebimentosAPartirDe is null)
        {
            log.LogError("G-NESIS desligado: defina GNesis:AplicarRecebimentosAPartirDe (data da última contagem física do estoque).");
            return;
        }
        log.LogInformation("G-NESIS ligado. Simular={Simular}, intervalo={Min} min, corte={Corte:yyyy-MM-dd}.",
            o.Simular, o.IntervaloPollingMinutos, o.AplicarRecebimentosAPartirDe);
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(Math.Max(5, o.IntervaloPollingMinutos)));
        do { await RodadaAsync(stoppingToken); } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task RodadaAsync(CancellationToken ct)
    {
        try
        {
            using var escopo = escopos.CreateScope();
            var r = await escopo.ServiceProvider.GetRequiredService<GNesisRecebimentosSyncService>().SincronizarAsync(DateTimeOffset.UtcNow, ct);
            log.LogInformation("G-NESIS: {Lidos} lido(s), {Enviados} enviado(s), {SemMudanca} sem mudança, {Reprocessados} reprocessado(s), {Falhas} falha(s){Simulado}.",
                r.Lidos, r.Enviados, r.SemMudanca, r.Reprocessados, r.Falhas, r.Simulado ? " [SIMULAÇÃO]" : "");
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
        catch (GNesisException ex) { log.LogWarning("G-NESIS indisponível nesta rodada: {Mensagem}", ex.Message); }
        catch (Exception ex) { log.LogError(ex, "Falha na rodada do G-NESIS."); }
    }
}
```

- [ ] **Step 2: Criar o registro**

`GNesisRegistro.cs`:

```csharp
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace AAHBRANT.SST.Infrastructure.Integracao.GNesis;

public static class GNesisRegistro
{
    // Chamado somente pelo Worker. O polling só é registrado com Habilitada=true E ApiKey preenchida.
    public static IServiceCollection AddGNesis(this IServiceCollection services, IConfiguration configuration)
    {
        var secao = configuration.GetSection("GNesis");
        services.Configure<GNesisOptions>(secao);
        services.AddHttpClient<IGNesisClient, GNesisClient>((sp, http) =>
        {
            http.BaseAddress = new Uri(sp.GetRequiredService<IOptions<GNesisOptions>>().Value.BaseUrl);
            http.Timeout = TimeSpan.FromSeconds(30);
        });
        services.AddScoped<GNesisRecebimentosSyncService>();
        var o = secao.Get<GNesisOptions>();
        if (o is { Habilitada: true } && !string.IsNullOrWhiteSpace(o.ApiKey))
            services.AddHostedService<GNesisPollingService>();
        return services;
    }
}
```

- [ ] **Step 3: Ligar no Worker**

Em `src/AAHBRANT.SST.Worker/Program.cs`, adicionar o `using` `AAHBRANT.SST.Infrastructure.Integracao.GNesis;` no topo e, logo após `builder.Services.AddInfrastructure(builder.Configuration);`:

```csharp
builder.Services.AddGNesis(builder.Configuration);
```

- [ ] **Step 4: Configuração segura por padrão**

Em `src/AAHBRANT.SST.Worker/appsettings.json`, adicionar a seção (sem `ApiKey`; ela vem de secret):

```json
"GNesis": {
  "Habilitada": false,
  "Simular": true,
  "BaseUrl": "https://api.ahbtec.com.br",
  "IntervaloPollingMinutos": 15,
  "JanelaDias": 30
}
```

`AplicarRecebimentosAPartirDe` fica ausente de propósito: sem a data o polling se recusa a rodar.

- [ ] **Step 5: Documentar**

Acrescentar ao final de `docs/integracoes/g-supri.md` uma seção `## Origem alternativa: API G-NESIS (busca ativa)` com: o que é (Worker consulta `/externo/qualidade/recebimentos`), a tabela "Mapeamento de campos" deste plano, as chaves `GNesis__*`, as regras `Simular` / `AplicarRecebimentosAPartirDe`, o aviso de fonte única (desligar `IntegracaoGsupri__Habilitada` ao ligar o G-NESIS), o aviso de que a chave é compartilhada com o G-QUALI (vencimento, limite de 300 req/min e rotação afetam os dois) e a limitação conhecida: recebimento apagado no G-NESIS não é estornado automaticamente.

- [ ] **Step 6: Compilar tudo e rodar os testes**

Run: `dotnet build SST-APP.sln -c Debug --nologo -v q`
Expected: 0 erros.

Run: `dotnet test tests/AAHBRANT.SST.Infrastructure.Tests --filter "FullyQualifiedName~GNesis|FullyQualifiedName~Gsupri"`
Expected: PASS.

- [ ] **Step 7: Commit**

```bash
git add src/AAHBRANT.SST.Infrastructure/Integracao/GNesis src/AAHBRANT.SST.Worker docs/integracoes/g-supri.md
git commit -m "feat(gnesis): polling de recebimentos no Worker, configuracao segura e documentacao

Co-Authored-By: Claude Sonnet 5.5 <noreply@anthropic.com>"
```

---

### Task 5: Liberação gradual (passo a passo operacional — executar só com ordem do usuário)

Sem código novo. Cada etapa só avança com confirmação do usuário.

**Pré-requisitos (usuário/TI):**
- [ ] Confirmar por escrito com a TI que o SST pode consumir a chave da Qualidade (finalidade da seção 1 do guia) e combinar quem avisa o outro sistema antes de rotacionar a chave (vence em 2027-06-03).
- [ ] Definir `AplicarRecebimentosAPartirDe`: não pode ser anterior à última entrada manual de estoque dos produtos vinculados (senão a primeira rodada real soma de novo); na prática, a data do go-live ou recontagem no dia. Informar com offset, ex.: `2026-12-10T00:00:00-03:00` (sem offset vale o fuso do processo, UTC no Azure).
- [ ] Confirmar com TI/almoxarifado que pedido cancelado não estorna estoque (ajuste manual).
- [ ] Almoxarifado confirmar a regra: recebido sem não conformidade aberta = liberado para o estoque.

**Etapa A — local, sem efeito em estoque real:**
- [ ] `dotnet user-secrets set "GNesis:ApiKey" "<chave>" --project src/AAHBRANT.SST.Worker` (a chave nunca vai para arquivo versionado).
- [ ] Em user-secrets também: `GNesis:Habilitada=true`, `GNesis:Simular=true`, `GNesis:AplicarRecebimentosAPartirDe=<data>`.
- [ ] Subir o Worker contra o banco local e conferir no log as linhas `[Simulação G-NESIS]` e o resumo da rodada.
- [ ] Lembrar da janela de 30 dias: não conformidade resolvida, ou produto/obra vinculado, depois de `data_recebimento` sair de `JanelaDias` não é relido; usar "Reprocessar" no painel ou aumentar `JanelaDias` temporariamente.

**Etapa B — servidor em simulação (não altera estoque):**
- [ ] Mostrar o log da Etapa A ao usuário e pedir autorização de deploy.
- [ ] Configurar no container do **Worker**: `GNesis__Habilitada=true`, `GNesis__Simular=true`, `GNesis__AplicarRecebimentosAPartirDe`, secret `GNesis__ApiKey`.
- [ ] Em Administração → Integração G-SUPRI, vincular as obras (`codigo_cc` → obra do SST) e os produtos (`insumo_id` + unidade → catálogo EPI/EPC/uniforme, com fator de conversão); marcar `IGNORAR` no que não é do SST.

**Etapa C — valendo:**
- [ ] Confirmar com o usuário a troca para `GNesis__Simular=false` e `IntegracaoGsupri__Habilitada=false`.
- [ ] Conferir que a data de corte não é anterior à última entrada manual dos produtos vinculados e que `PalavrasChaveDescoberta` só acrescenta à lista padrão (falso positivo como "luva PVC soldável" se resolve vinculando o produto como `IGNORAR`).
- [ ] Acompanhar a primeira rodada: saldos dos EPIs, pendências no painel e movimentações do tipo "Integração G-SUPRI".
- [ ] Combinar com o almoxarifado parar a digitação manual de entradas dos produtos vinculados.
- [ ] No mesmo PR/deploy do go-live, acrescentar entrada no `NovidadesSeeder` (`src/AAHBRANT.SST.Infrastructure/Persistencia/Seed/NovidadesSeeder.cs`) com a próxima versão menor após a maior existente (`grep -o 'Versao: "5\.[0-9]*\.0"' ... | sort -V | tail -1`), categoria `CategoriaNovidade.Novo`: entradas de estoque de EPI/uniforme agora automáticas a partir do G-NESIS.

---

## Auto-revisão

- **Cobertura:** buscar recebimentos (T1), converter (T2), idempotência/versão/corte/simulação/pendências (T3), execução única no Worker e configuração segura (T4), liberação gradual e fonte única (T5). Pedidos, obras e fornecedores ficam **fora** deste plano, de propósito (planos próprios depois).
- **Placeholders:** nenhum; a seção da doc (T4 Step 5) lista o conteúdo exato a escrever.
- **Consistência de tipos:** `RecebimentoGNesis`, `FiltroGNesis`, `ResultadoGNesisSync`, `GNesisOptions.*` e as assinaturas de `ReceberAsync`/`ReprocessarAsync` são usados com os mesmos nomes em todas as tasks.
- **Riscos conhecidos e aceitos:** (1) recebimento apagado no G-NESIS não gera estorno; (2) recebimento antigo alterado fora da janela de 30 dias não é relido; (3) chave compartilhada entre Qualidade e SST; (4) itens sem vínculo que não contenham palavra-chave só aparecem se o admin ajustar `PalavrasChaveDescoberta`.
