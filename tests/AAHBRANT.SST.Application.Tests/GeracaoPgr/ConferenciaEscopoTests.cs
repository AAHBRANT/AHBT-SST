using AAHBRANT.SST.Application.GeracaoPgr;
using AAHBRANT.SST.Application.Tests.TestSupport;
using AAHBRANT.SST.Domain.Entidades;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.Tests.GeracaoPgr;

public class ConferenciaEscopoTests
{
    private const string Texto = "Recuperação Talude Platô 18 | Compactação de aterro\nRolo compactador | Operada\nImpermeabilização da laje\nIluminação não cotada";

    private static ItemEapGerado Item(string codigo, string nome, int nivel = 2) => new() { Codigo = codigo, Nome = nome, Nivel = nivel };

    private static ComparacaoEscopoIa Resposta(LacunaIa[]? l = null, DetalheIa[]? d = null, ForaDoEscopoIa[]? f = null) =>
        new(l ?? Array.Empty<LacunaIa>(), d ?? Array.Empty<DetalheIa>(), f ?? Array.Empty<ForaDoEscopoIa>());

    private static readonly FatoEscopoIa[] Fatos =
    {
        new("Servico", "Talude 18", "recuperacao talude  platô 18"),
        new("Equipamento", "Rolo", "trecho que a IA inventou"),
        new("Servico", "Impermeabilização", "Impermeabilização da laje"),
        new("ForaDoEscopo", "Iluminação", "Iluminação não cotada"),
    };

    [Fact]
    public void AtividadesDaEap_TituloComSubitemMarcado_NaoEntra()
    {
        var e = new EstruturaGeracaoPgr { Itens = new() { Item("7", "Prédios", 1), Item("7.1", "Portaria"), Item("7.1.1", "Fundação", 3), Item("7.10", "Refeitório"), Item("7.2", "Vestiário"), Item("7.2.1", "Projeto", 3) } };
        e.Itens[5].Usar = false;

        // 7.10 não é subitem de 7.1; 7.2 fica porque o único subitem está desmarcado.
        Assert.Equal(new[] { "7.1.1", "7.10", "7.2" }, PendenciasGeracaoPgr.AtividadesDaEap(e).Select(i => i.Codigo));
    }

    [Fact]
    public void PerguntasPadrao_SoOQueAEapNaoTraz_SemRepetir()
    {
        var e = new EstruturaGeracaoPgr { Itens = new() { Item("1", "Topografia da obra"), Item("2", "Içamento de vigas") } };
        e.Itens[1].Usar = false;
        ConferenciaEscopo.GarantirPerguntasPadrao(e);
        var n = e.Lacunas.Count;
        ConferenciaEscopo.GarantirPerguntasPadrao(e);

        Assert.Equal(n, e.Lacunas.Count);
        Assert.DoesNotContain(e.Lacunas, l => l.Nome.StartsWith("Topografia"));
        Assert.Contains(e.Lacunas, l => l.Nome.StartsWith("Içamento")); // desmarcado não conta como coberto
        Assert.NotNull(ConferenciaEscopo.Pendencia(e));
    }

    [Fact]
    public void Decisoes_IncluirCriaItem_NaoSeAplicaRetira_MasNaoDoGhe()
    {
        var l = new LacunaEscopo { Nome = "Operação de rolo", Funcoes = new() { "Operador de Rolo" }, Decisao = LacunaEscopo.Incluida };
        var e = new EstruturaGeracaoPgr { Itens = new() { Item("1.1", "Aterro") }, Lacunas = new() { l } };
        ConferenciaEscopo.AplicarDecisoes(e);
        ConferenciaEscopo.AplicarDecisoes(e);

        var item = Assert.Single(e.Itens, i => i.Codigo == "CE.1");
        Assert.True(item.Manual && item.Usar);

        l.Decisao = LacunaEscopo.NaoSeAplica;
        e.Ghes.Add(new GheGerado { Numero = 1, Atividades = new() { new AtividadeGerada { CodigoEap = "CE.1" } } });
        ConferenciaEscopo.AplicarDecisoes(e);
        Assert.Equal(LacunaEscopo.Incluida, l.Decisao);
        Assert.Contains("Operador de Rolo", Assert.Single(ConferenciaEscopo.FuncoesPrevistasSemGhe(e)));

        e.Ghes.Clear();
        l.Decisao = LacunaEscopo.NaoSeAplica;
        ConferenciaEscopo.AplicarDecisoes(e);
        Assert.Single(e.Itens);
        Assert.Null(l.CodigoItem);
    }

    [Fact]
    public void ItemIncluidoForaDoGhe_NaoSaiCalado()
    {
        var l = new LacunaEscopo { Nome = "Talude 18", Decisao = LacunaEscopo.Incluida };
        var e = new EstruturaGeracaoPgr { Itens = new() { Item("1.1", "Aterro") }, Lacunas = new() { l } };
        e.Ghes.Add(new GheGerado { Numero = 1, Atividades = new() { new AtividadeGerada { CodigoEap = "1.1" } } });
        ConferenciaEscopo.AplicarDecisoes(e);

        Assert.False(PendenciasGeracaoPgr.DesmarcarAtividadesSemGhe(e));
        Assert.Contains(PendenciasGeracaoPgr.Calcular(e, 5, 5), p => p.Contains("sem GHE: CE.1"));
    }

    [Fact]
    public void Juntar_ConfereTrecho_DescartaSemFato_ECompletaPergunta()
    {
        var pergunta = new LacunaEscopo { Nome = "Içamento" };
        var e = new EstruturaGeracaoPgr { Itens = new() { Item("1.1", "Acabamentos") }, Lacunas = new() { pergunta } };
        var vazio = Array.Empty<string>();
        var r = Resposta(new[]
        {
            new LacunaIa(new[] { 0 }, "Serviço", "Recuperação do talude do Platô 18", "x", vazio, ""),
            new LacunaIa(new[] { 1 }, "Equipamento", "Operação de rolo", "x", new[] { "Operador" }, null),
            new LacunaIa(new[] { 99 }, "Serviço", "Inventado", "x", vazio, ""),
            new LacunaIa(new[] { 0 }, "Serviço", "acabamentos", "x", vazio, ""),
            new LacunaIa(new[] { 0 }, "Equipamento", "Munck", "x", vazio, pergunta.Id),
        }, new[] { new DetalheIa(new[] { 2 }, new[] { "1.1", "9.9" }, "impermeabilização"), new DetalheIa(new[] { 1 }, new[] { "1.1" }, "sem prova") },
            new[] { new ForaDoEscopoIa(new[] { 3 }, "Iluminação") });

        Assert.Equal(2, ConferenciaEscopo.Juntar(e, "proposta.xlsx", Texto, Fatos, r));
        Assert.True(e.Lacunas.Single(l => l.Nome.Contains("Platô 18")).TrechoConfirmado);
        Assert.False(e.Lacunas.Single(l => l.Nome.Contains("rolo")).TrechoConfirmado);
        Assert.Equal("proposta.xlsx", pergunta.Documento);
        Assert.Equal("impermeabilização", e.Itens[0].Detalhe);
        Assert.True(Assert.Single(e.ForaDoEscopo).TrechoConfirmado);

        // O mesmo documento de novo não repete nada.
        Assert.Equal(0, ConferenciaEscopo.Juntar(e, "proposta.xlsx", Texto, Fatos, r));
        Assert.Equal(3, e.Lacunas.Count);
        Assert.Equal("impermeabilização", e.Itens[0].Detalhe);
    }

    private sealed class Extrator : IExtratorTextoEscopo { public string Extrair(byte[] c, string n) => Texto; }

    private sealed class Ia : IConferenciaEscopoIa
    {
        public List<string> Enviados { get; } = new();
        public bool Demora { get; set; }
        public Task<List<FatoEscopoIa>> ExtrairFatosAsync(string t, CancellationToken ct) => Demora ? throw new TaskCanceledException() : Task.FromResult(Fatos.ToList());
        public Task<ComparacaoEscopoIa> CompararAsync(IReadOnlyList<ItemEapGerado> itens, IReadOnlyList<LacunaEscopo> p, IReadOnlyList<FatoEscopoIa> f, CancellationToken ct)
        {
            Enviados.AddRange(itens.Select(i => i.Codigo));
            return Task.FromResult(Resposta(new[] { new LacunaIa(new[] { 0 }, "Serviço", "Talude do Platô 18", null, Array.Empty<string>(), "") }));
        }
    }

    [Fact]
    public async Task Conferir_GravaPerguntas_ESalvarCriaOItem()
    {
        var db = DbContextFactory.Criar();
        var obra = new Obra { Codigo = "OB-01", Nome = "Obra" };
        var g = new GeracaoPgrEap { Obra = obra, Nome = "PGR", NomeArquivoEap = "eap.xlsx",
            EstruturaJson = System.Text.Json.JsonSerializer.Serialize(new EstruturaGeracaoPgr { Itens = new() { Item("1", "Terra"), Item("1.1", "Aterro") } }, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web)) };
        db.AddRange(obra, g);
        await db.SaveChangesAsync();
        var ia = new Ia();
        var handler = new ConferirEscopoGeracaoPgrCommandHandler(db, new Extrator(), ia);

        var r = await handler.Handle(new ConferirEscopoGeracaoPgrCommand(g.Id, "proposta.xlsx", new byte[] { 1 }), default);
        Assert.Equal(1, r.Novas);
        Assert.Equal(new[] { "1.1" }, ia.Enviados);

        var e = SerializacaoGeracaoTeste.Ler((await db.GeracoesPgrEap.SingleAsync()).EstruturaJson);
        Assert.Equal(r.Pendentes, e.Lacunas.Count);
        e.Lacunas.ForEach(l => l.Decisao = l.Nome == "Talude do Platô 18" ? LacunaEscopo.Incluida : LacunaEscopo.NaoSeAplica);
        await new SalvarGeracaoPgrEapCommandHandler(db).Handle(new SalvarGeracaoPgrEapCommand(g.Id, 2, e), default);
        e = SerializacaoGeracaoTeste.Ler((await db.GeracoesPgrEap.SingleAsync()).EstruturaJson);
        Assert.Equal("Talude do Platô 18", Assert.Single(e.Itens, i => i.Codigo == "CE.1").Nome);
        Assert.Null(ConferenciaEscopo.Pendencia(e));

        ia.Demora = true;
        await Assert.ThrowsAsync<InvalidOperationException>(() => handler.Handle(new ConferirEscopoGeracaoPgrCommand(g.Id, "b.pdf", new byte[] { 1 }), default));
    }
}
