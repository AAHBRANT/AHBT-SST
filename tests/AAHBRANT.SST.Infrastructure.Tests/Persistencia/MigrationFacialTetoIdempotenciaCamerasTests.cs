using AAHBRANT.SST.Infrastructure.Persistencia.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;

namespace AAHBRANT.SST.Infrastructure.Tests;

// Migration da Fase 0 das câmeras (AdicionarFacialTetoEIdempotenciaCameras), conferida sem banco: as operações geradas por Up.
// Ela ALTERA DADO EXISTENTE (intervalo de envio 3 s -> 10 s) e o default false do facial vale para as câmeras já cadastradas;
// o índice único é o que barra a segunda análise do mesmo quadro entre réplicas.
public class MigrationFacialTetoIdempotenciaCamerasTests
{
    private static IReadOnlyList<MigrationOperation> Up() => new AdicionarFacialTetoEIdempotenciaCameras().UpOperations;

    [Fact]
    public void Up_PassaParaDezSegundosSoAsCamerasNoPadraoAntigoDeTres()
    {
        var sql = Assert.Single(Up().OfType<SqlOperation>());
        Assert.Contains("SET IntervaloEnvioSegundos = 10 WHERE IntervaloEnvioSegundos = 3", sql.Sql);
        Assert.Contains("UPDATE Cameras", sql.Sql);
    }

    [Fact]
    public void Up_ReconhecimentoFacial_NasceDesligadoNasCamerasExistentes()
    {
        var coluna = Assert.Single(Up().OfType<AddColumnOperation>(), c => c.Table == "Cameras" && c.Name == "ReconhecimentoFacial");
        Assert.False(coluna.IsNullable);
        Assert.Equal(false, coluna.DefaultValue);
    }

    [Fact]
    public void Up_IndiceDoQuadro_EUnicoPorCameraECaptura()
    {
        var indice = Assert.Single(Up().OfType<CreateIndexOperation>(), i => i.Name == "IX_QuadrosAnalisadosCamera_CameraId_CapturadaEmUtc");
        Assert.True(indice.IsUnique);
        Assert.Equal("QuadrosAnalisadosCamera", indice.Table);
        Assert.Equal(new[] { "CameraId", "CapturadaEmUtc" }, indice.Columns);
    }
}
