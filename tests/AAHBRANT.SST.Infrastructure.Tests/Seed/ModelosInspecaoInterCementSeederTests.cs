using AAHBRANT.SST.Domain.Enums;
using AAHBRANT.SST.Infrastructure.Persistencia.Seed;

namespace AAHBRANT.SST.Infrastructure.Tests.Seed;

public class ModelosInspecaoInterCementSeederTests
{
    // Quantidade de itens contada nos formulários originais: ninguém tira ou soma item sem perceber.
    [Theory]
    [InlineData("Extintores", 14)]
    [InlineData("Andaimes", 19)]
    [InlineData("Escavações", 26)]
    [InlineData("Ferramentas Manuais e Elétricas", 15)]
    [InlineData("Produtos Químicos e Inflamáveis", 16)]
    [InlineData("Acessórios de Içamento", 14)]
    [InlineData("Talha Elétrica", 16)]
    [InlineData("Talha Manual", 17)]
    [InlineData("Tirfor", 17)]
    [InlineData("Guindaste", 29)]
    [InlineData("Caminhão Munck", 28)]
    [InlineData("Grua", 34)]
    [InlineData("Ponte Rolante", 18)]
    [InlineData("Monovia", 20)]
    [InlineData("Pórtico", 11)]
    [InlineData("Plataforma Elevatória (PEMT)", 18)]
    [InlineData("Conjunto Oxicorte", 21)]
    [InlineData("Ambulância", 47)]
    [InlineData("Moinhos de Bolas", 11)]
    [InlineData("Ferramentas Manuais — Inspeção de Área", 17)]
    [InlineData("Botoeiras de Emergência", 5)]
    public void Modelo_TemTodosOsItensDoFormulario(string tema, int itens) =>
        Assert.Equal(itens, ModelosInspecaoInterCementSeeder.Modelos().Single(m => m.Tema == tema)
            .Itens.Count(i => i.Secao != ModelosInspecaoInterCementSeeder.SecaoComplemento));

    [Fact]
    public void Complemento_SoNosSeisModelosAprovados() =>
        Assert.Equal(new[] { "Extintores:4", "Andaimes:2", "Trabalho em Altura:3", "Espaço Confinado:2", "Trabalho a Quente:3", "Escavações:1" },
            ModelosInspecaoInterCementSeeder.Modelos()
                .Select(m => (m.Tema, N: m.Itens.Count(i => i.Secao == ModelosInspecaoInterCementSeeder.SecaoComplemento)))
                .Where(x => x.N > 0).Select(x => $"{x.Tema}:{x.N}"));

    [Fact]
    public void Modelos_CabemNoBancoESaoAfirmacoes()
    {
        var modelos = ModelosInspecaoInterCementSeeder.Modelos();
        Assert.Equal(51, modelos.Count);
        Assert.Equal(9, modelos.Count(m => m.Itens.Count == 0));
        Assert.Equal(modelos.Count, modelos.Select(m => m.Tema).Distinct().Count());
        Assert.Equal(TipoVeiculo.CaminhaoMunck, modelos.Single(m => m.Veiculo != null).Veiculo);
        Assert.All(modelos, m => Assert.InRange(m.Tema.Length, 1, 120));
        Assert.All(modelos.SelectMany(m => m.Itens), i =>
        {
            Assert.InRange(i.Descricao.Length, 5, 500);
            // Pergunta em que "SIM" é ruim viraria Conforme errado.
            Assert.DoesNotContain("?", i.Descricao);
        });
    }
}
