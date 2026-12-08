using AAHBRANT.SST.Application.Common;

namespace AAHBRANT.SST.Application.Tests.Common;

public class FuncaoPadraoTests
{
    [Theory]
    [InlineData("Motorista Operador de Munck", "Motorista")]
    [InlineData("Motorista De Caminhão Basculante", "Motorista")]
    [InlineData("Motorista Carreteiro", "Motorista")]
    [InlineData("motorista", "Motorista")]
    [InlineData("Greidista / Nivelador", "Greidista")]
    [InlineData("Auxiliar Administrativo", "Auxiliar Administrativo de Obras")]
    [InlineData("Montador e Desmontador de Andaimes", "Montador De Andaimes")]
    [InlineData("Op. De Maquina Nivel 3", "Operador De Maquina Nivel 3")]
    [InlineData("Operador De Maquina Nivel 3", "Operador De Maquina Nivel 3")]
    [InlineData("Pedreiro", "Pedreiro")]
    [InlineData("Motoristas Externos", "Motoristas Externos")]
    public void Nome_DevolveOPadrao(string entrada, string esperado) => Assert.Equal(esperado, FuncaoPadrao.Nome(entrada));

    [Fact]
    public void EhVariacao_SoParaNomesQueMudam()
    {
        Assert.True(FuncaoPadrao.EhVariacao("Motorista Carreteiro"));
        Assert.False(FuncaoPadrao.EhVariacao("Motorista"));
        Assert.False(FuncaoPadrao.EhVariacao("Pedreiro"));
    }
}
