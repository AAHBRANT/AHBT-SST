using AAHBRANT.SST.Infrastructure.Integracao.GNesis;

namespace AAHBRANT.SST.Infrastructure.Tests.GNesis;

public class ClassificadorGNesisTests
{
    private static readonly GNesisOptions Padrao = new();

    private static bool Relevante(string descricao) =>
        ClassificadorGNesis.Relevante(descricao, Padrao.PalavrasChaveDescoberta, Padrao.PalavrasExcluidasDescoberta);

    [Theory]
    [InlineData("Capacete branco classe B")]
    [InlineData("CAPACETES DE SEGURANÇA")]
    [InlineData("Luvas de raspa")]
    [InlineData("Luva de vaqueta")]
    [InlineData("Bota de segurança com bico de aço")]
    [InlineData("Óculos de proteção incolor")]
    [InlineData("Oculos ampla visao")]
    [InlineData("Cinto de segurança tipo paraquedista")]
    [InlineData("Calça jeans operacional")]
    [InlineData("Camisa manga longa")]
    [InlineData("Extintor de pó químico 6 kg")]
    [InlineData("Cone de sinalização 75 cm")]
    [InlineData("Fita zebrada 70 mm")]
    public void ItemDeEpiUniformeEEpc_EhRelevante(string descricao) => Assert.True(Relevante(descricao));

    [Theory]
    [InlineData("Cimento CP II 50 kg")]
    [InlineData("Bota-fora de material excedente")]
    [InlineData("Serviço de bota fora")]
    [InlineData("Luva de PVC soldável 50 mm")]
    [InlineData("Luva de redução 75x50")]
    [InlineData("Calçada em concreto")]
    [InlineData("Conexão PVC 100 mm")]
    [InlineData("Robotas industriais")]
    [InlineData("")]
    [InlineData(null)]
    public void MaterialDeObraComNomeParecido_NaoEhRelevante(string? descricao) => Assert.False(Relevante(descricao));

    [Fact]
    public void Normalizar_IgnoraAcentoCaixaEEspacos() =>
        Assert.Equal("calca jeans", ClassificadorGNesis.Normalizar("  CALÇA   Jeans "));

    [Fact]
    public void CodigoSemInsumo_EhEstavelPorDescricaoNormalizada()
    {
        var a = ClassificadorGNesis.CodigoSemInsumo("Capacete Branco");
        Assert.Equal(a, ClassificadorGNesis.CodigoSemInsumo("  capacete   branco "));
        Assert.NotEqual(a, ClassificadorGNesis.CodigoSemInsumo("Capacete azul"));
        Assert.StartsWith("SEMCOD:", a);
        Assert.Equal(a, a.ToUpperInvariant());
        Assert.True(a.Length <= 100);
    }

    [Fact]
    public void ItemSemInsumoId_ComPalavraChave_EntraComCodigoGerado()
    {
        var r = GNesisFabrica.Recebimento(descricao: "Capacete branco") with
        {
            Itens = [new ItemRecebidoGNesis(7, null, "Capacete branco", "UN", 10)]
        };
        var p = GNesisRecebimentoMapper.Mapear(r, GNesisFabrica.Filtro(vinculado: false, palavras: ["capacete"]))!;
        var item = Assert.Single(p.Itens);
        Assert.Equal(ClassificadorGNesis.CodigoSemInsumo("Capacete branco"), item.ProdutoCodigo);
        Assert.Equal("UN", item.Unidade);
    }

    [Fact]
    public void ItemSemInsumoId_SemPalavraChave_SemDescricaoOuSemUnidade_EhOmitido()
    {
        var palavras = new[] { "capacete" };
        foreach (var item in new[]
        {
            new ItemRecebidoGNesis(1, null, "Tábua 30 x 3,00", "UN", 5),
            new ItemRecebidoGNesis(2, null, null, null, 300),
            new ItemRecebidoGNesis(3, null, "Capacete branco", null, 5),
        })
        {
            var r = GNesisFabrica.Recebimento() with { Itens = [item] };
            Assert.Null(GNesisRecebimentoMapper.Mapear(r, GNesisFabrica.Filtro(vinculado: false, palavras: palavras)));
        }
    }

    [Fact]
    public void ItemSemInsumoId_JaVinculadoPeloCodigoGerado_EntraMesmoSemPalavraChave()
    {
        var codigo = ClassificadorGNesis.CodigoSemInsumo("Material especial da casa");
        var filtro = new FiltroGNesis(new HashSet<(string, string)> { (codigo, "UN") }, new HashSet<(string, string)>(), []);
        var r = GNesisFabrica.Recebimento() with { Itens = [new ItemRecebidoGNesis(1, null, "Material especial da casa", "UN", 5)] };
        Assert.NotNull(GNesisRecebimentoMapper.Mapear(r, filtro));
    }

    [Fact]
    public void ItemVinculado_NaoEhBloqueadoPelasExclusoes()
    {
        var r = GNesisFabrica.Recebimento(descricao: "Luva de PVC");
        var filtro = new FiltroGNesis(new HashSet<(string, string)> { ("INS-001", "SC") }, new HashSet<(string, string)>(),
            Padrao.PalavrasChaveDescoberta, Padrao.PalavrasExcluidasDescoberta);
        Assert.NotNull(GNesisRecebimentoMapper.Mapear(r, filtro));
    }

    [Theory]
    [InlineData("Capacete branco classe B", "EPI", "capacete")]
    [InlineData("Luvas de vaqueta", "EPI", "luva")]
    [InlineData("Camisa manga longa", "UNIFORME", "camisa")]
    [InlineData("Calça jeans operacional", "UNIFORME", "calca")]
    [InlineData("Extintor de pó químico 6 kg", "EPC", "extintor")]
    [InlineData("Cone de sinalização", "EPC", "cone")]
    public void SugerirCategoria_ClassificaPelaDescricao(string descricao, string categoria, string palavra)
    {
        var s = ClassificadorGNesis.SugerirCategoria(descricao);
        Assert.Equal((categoria, palavra), (s!.Value.Categoria, s.Value.Palavra));
    }

    [Theory]
    [InlineData("Cimento CP II")]
    [InlineData("Calçada em concreto")]
    [InlineData("Conexão PVC")]
    [InlineData(null)]
    public void SugerirCategoria_SemPalavraConhecida_VemNulo(string? descricao) =>
        Assert.Null(ClassificadorGNesis.SugerirCategoria(descricao));
}
