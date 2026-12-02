using AAHBRANT.SST.Application.Tests.TestSupport;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Domain.Enums;
using AAHBRANT.SST.Infrastructure.Persistencia;
using AAHBRANT.SST.Infrastructure.Seguranca;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.Tests.Cameras;

public class CamerasPersistenciaTests
{
    internal static SstDbContext CriarDb(string nomeBanco, Microsoft.EntityFrameworkCore.Diagnostics.IInterceptor? interceptor = null)
    {
        ChavesCpfDeTeste.Configurar(); // a foto da ocorrência e o quadro ao vivo são cifrados com a chave das fotos
        var builder = new DbContextOptionsBuilder<SstDbContext>().UseInMemoryDatabase(nomeBanco);
        if (interceptor is not null) builder.AddInterceptors(interceptor);
        var options = builder.Options;
        return new SstDbContext(options, new CurrentUserService());
    }

    [Fact]
    public async Task GravaCameraEOcorrencia_ComValoresPadrao()
    {
        var db = CriarDb(nameof(GravaCameraEOcorrencia_ComValoresPadrao));
        var obra = new Obra { Codigo = "OB1", Nome = "Obra Teste" };
        var camera = new Camera { ObraId = obra.Id, Nome = "Betoneira", Tipo = TipoCamera.Canteiro };
        var ocorrencia = new OcorrenciaEpiCamera
        {
            CameraId = camera.Id,
            ObraId = obra.Id,
            CapturadaEmUtc = DateTime.UtcNow,
            RecebidaEmUtc = DateTime.UtcNow,
            Foto = new byte[] { 0xFF, 0xD8, 0x00 },
            PessoasNaCena = 2,
            SemCapacete = 1,
            Confianca = ConfiancaAnaliseEpi.Alta,
        };
        db.AddRange(obra, camera, ocorrencia);
        await db.SaveChangesAsync();

        var lida = await db.Cameras.SingleAsync();
        Assert.True(lida.Habilitada);
        // Câmera nova: 30 minutos entre alertas de quem não foi identificado.
        Assert.Equal(30, lida.IntervaloMinimoAlertasMinutos);
        var ocorrenciaLida = await db.OcorrenciasEpiCamera.SingleAsync();
        Assert.Equal(1, ocorrenciaLida.VezesVista);
        Assert.Equal(SituacaoOcorrenciaEpi.Nova, ocorrenciaLida.Situacao);
        Assert.False(ocorrenciaLida.AlertaEnviado);
    }
}
