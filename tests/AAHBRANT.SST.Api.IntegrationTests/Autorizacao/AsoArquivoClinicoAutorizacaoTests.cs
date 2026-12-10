using System.Reflection;
using AAHBRANT.SST.Api.Controllers;
using Microsoft.AspNetCore.Authorization;

namespace AAHBRANT.SST.Api.IntegrationTests.Autorizacao;

// LGPD (10/12/2026): o arquivo do ASO é o exame em si — baixar exige aso:ver_clinico; o status continua
// em aso:ver_status (listar e detalhe, que ocultam o campo clínico no handler).
public class AsoArquivoClinicoAutorizacaoTests
{
    private static string Politica(string acao) =>
        typeof(AsosController).GetMethod(acao)!.GetCustomAttributes<AuthorizeAttribute>().Single().Policy!;

    [Fact]
    public void BaixarArquivoExigeAsoVerClinico()
        => Assert.Equal("aso:ver_clinico", Politica(nameof(AsosController.ObterArquivo)));

    [Fact]
    public void ListarEDetalheContinuamEmAsoVerStatus()
    {
        Assert.Equal("aso:ver_status", Politica(nameof(AsosController.Listar)));
        Assert.Equal("aso:ver_status", Politica(nameof(AsosController.ObterPorId)));
    }
}
