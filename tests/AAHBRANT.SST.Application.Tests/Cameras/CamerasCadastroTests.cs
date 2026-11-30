using AAHBRANT.SST.Application.Cameras;
using AAHBRANT.SST.Application.Cameras.Commands;
using AAHBRANT.SST.Application.Cameras.Queries;
using AAHBRANT.SST.Application.Tests.TestSupport;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace AAHBRANT.SST.Application.Tests.Cameras;

public class CamerasCadastroTests
{
    [Fact]
    public async Task Criar_GravaCameraNaObra()
    {
        var db = CamerasPersistenciaTests.CriarDb(nameof(Criar_GravaCameraNaObra));
        var obra = new Obra { Codigo = "OB1", Nome = "Obra Teste" };
        db.Add(obra);
        await db.SaveChangesAsync();

        var id = await new CriarCameraCommandHandler(db).Handle(
            new CriarCameraCommand(obra.Id, "  Betoneira ", null, TipoCamera.Canteiro, true, 0), default);

        var camera = await db.Cameras.SingleAsync(c => c.Id == id);
        Assert.Equal("Betoneira", camera.Nome);
        Assert.Equal(obra.Id, camera.ObraId);
    }

    [Fact]
    public async Task Criar_NomeRepetidoNaMesmaObra_LancaInvalidOperationException()
    {
        var db = CamerasPersistenciaTests.CriarDb(nameof(Criar_NomeRepetidoNaMesmaObra_LancaInvalidOperationException));
        var obra = new Obra { Codigo = "OB1", Nome = "Obra Teste" };
        db.AddRange(obra, new Camera { ObraId = obra.Id, Nome = "Betoneira" });
        await db.SaveChangesAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() => new CriarCameraCommandHandler(db).Handle(
            new CriarCameraCommand(obra.Id, "Betoneira", null, TipoCamera.Canteiro, true, 0), default));
    }

    [Fact]
    public async Task Criar_ObraInexistente_LancaKeyNotFoundException()
    {
        var db = CamerasPersistenciaTests.CriarDb(nameof(Criar_ObraInexistente_LancaKeyNotFoundException));

        await Assert.ThrowsAsync<KeyNotFoundException>(() => new CriarCameraCommandHandler(db).Handle(
            new CriarCameraCommand(Guid.NewGuid(), "Betoneira", null, TipoCamera.Canteiro, true, 0), default));
    }

    [Fact]
    public async Task Atualizar_AlteraCamposSemMudarObra()
    {
        var db = CamerasPersistenciaTests.CriarDb(nameof(Atualizar_AlteraCamposSemMudarObra));
        var obra = new Obra { Codigo = "OB1", Nome = "Obra Teste" };
        var camera = new Camera { ObraId = obra.Id, Nome = "Betoneira" };
        db.AddRange(obra, camera);
        await db.SaveChangesAsync();

        await new AtualizarCameraCommandHandler(db).Handle(
            new AtualizarCameraCommand(camera.Id, "Portaria", null, TipoCamera.Portaria, false, 10), default);

        var lida = await db.Cameras.SingleAsync();
        Assert.Equal("Portaria", lida.Nome);
        Assert.Equal(TipoCamera.Portaria, lida.Tipo);
        Assert.False(lida.Habilitada);
        Assert.Equal(10, lida.IntervaloMinimoAlertasMinutos);
        Assert.Equal(obra.Id, lida.ObraId);
    }

    [Fact]
    public async Task Excluir_FazExclusaoLogicaEPreservaOcorrencias()
    {
        var db = CamerasPersistenciaTests.CriarDb(nameof(Excluir_FazExclusaoLogicaEPreservaOcorrencias));
        var obra = new Obra { Codigo = "OB1", Nome = "Obra Teste" };
        var camera = new Camera { ObraId = obra.Id, Nome = "Betoneira" };
        var ocorrencia = new OcorrenciaEpiCamera { CameraId = camera.Id, ObraId = obra.Id, Foto = new byte[] { 1 }, SemCapacete = 1, PessoasNaCena = 1 };
        db.AddRange(obra, camera, ocorrencia);
        await db.SaveChangesAsync();

        await new ExcluirCameraCommandHandler(db).Handle(new ExcluirCameraCommand(camera.Id), default);

        Assert.Empty(await db.Cameras.ToListAsync());
        Assert.Single(await db.OcorrenciasEpiCamera.ToListAsync());
    }

    [Fact]
    public async Task Listar_FiltraPorObraEContaOcorrenciasDeHoje()
    {
        var db = CamerasPersistenciaTests.CriarDb(nameof(Listar_FiltraPorObraEContaOcorrenciasDeHoje));
        var obra1 = new Obra { Codigo = "OB1", Nome = "Obra Um" };
        var obra2 = new Obra { Codigo = "OB2", Nome = "Obra Dois" };
        var camera1 = new Camera { ObraId = obra1.Id, Nome = "Betoneira", TotalAnalises = 7 };
        var camera2 = new Camera { ObraId = obra2.Id, Nome = "Portaria" };
        db.AddRange(obra1, obra2, camera1, camera2,
            new OcorrenciaEpiCamera { CameraId = camera1.Id, ObraId = obra1.Id, Foto = new byte[] { 1 }, RecebidaEmUtc = DateTime.UtcNow },
            new OcorrenciaEpiCamera { CameraId = camera1.Id, ObraId = obra1.Id, Foto = new byte[] { 1 }, RecebidaEmUtc = DateTime.UtcNow.AddDays(-3) });
        await db.SaveChangesAsync();

        var lista = await new ListarCamerasQueryHandler(db).Handle(new ListarCamerasQuery(obra1.Id), default);

        var item = Assert.Single(lista);
        Assert.Equal("Betoneira", item.Nome);
        Assert.Equal("Obra Um", item.ObraNome);
        Assert.Equal(1, item.OcorrenciasHoje);
        Assert.Equal(7, item.TotalAnalises);
    }

    [Fact]
    public void Validador_RecusaNomeVazioEIntervaloNegativo()
    {
        var validador = new CriarCameraCommandValidator();

        Assert.False(validador.Validate(new CriarCameraCommand(Guid.NewGuid(), "", null, TipoCamera.Canteiro, true, 0)).IsValid);
        Assert.False(validador.Validate(new CriarCameraCommand(Guid.NewGuid(), "Betoneira", null, TipoCamera.Canteiro, true, -1)).IsValid);
        Assert.True(validador.Validate(new CriarCameraCommand(Guid.NewGuid(), "Betoneira", null, TipoCamera.Canteiro, true, 0)).IsValid);
    }

    // ---------- Fase 0: reconhecimento facial e teto diário no cadastro ----------

    private static async Task<(AAHBRANT.SST.Infrastructure.Persistencia.SstDbContext Db, Obra Obra)> ComObra(string nomeBanco)
    {
        var db = CamerasPersistenciaTests.CriarDb(nomeBanco);
        var obra = new Obra { Codigo = "OB1", Nome = "Obra Teste" };
        db.Add(obra);
        await db.SaveChangesAsync();
        return (db, obra);
    }

    [Fact]
    public async Task Criar_CameraNova_NasceComFacialDesligadoIntervalo10ESemTetoProprio()
    {
        var (db, obra) = await ComObra(nameof(Criar_CameraNova_NasceComFacialDesligadoIntervalo10ESemTetoProprio));

        var id = await new CriarCameraCommandHandler(db).Handle(
            new CriarCameraCommand(obra.Id, "Betoneira", null, TipoCamera.Canteiro, true, 0), default);

        var camera = await db.Cameras.SingleAsync(c => c.Id == id);
        Assert.False(camera.ReconhecimentoFacial);
        Assert.Equal(10, camera.IntervaloEnvioSegundos);
        Assert.Null(camera.TetoAnalisesDia);
        Assert.Null(camera.TetoDiarioAtingidoEmUtc);
    }

    [Fact]
    public async Task Criar_ComFacialETetoInformados_GravaOsValores()
    {
        var (db, obra) = await ComObra(nameof(Criar_ComFacialETetoInformados_GravaOsValores));

        var id = await new CriarCameraCommandHandler(db).Handle(
            new CriarCameraCommand(obra.Id, "Betoneira", null, TipoCamera.Canteiro, true, 0, ReconhecimentoFacial: true, TetoAnalisesDia: 500), default);

        var camera = await db.Cameras.SingleAsync(c => c.Id == id);
        Assert.True(camera.ReconhecimentoFacial);
        Assert.Equal(500, camera.TetoAnalisesDia);
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData(1, true)]
    [InlineData(100_000, true)]
    [InlineData(0, false)]
    [InlineData(-1, false)]
    [InlineData(100_001, false)]
    public void Validador_TetoDeAnalises_NuloOu1A100000(int? teto, bool valido)
    {
        var criar = new CriarCameraCommand(Guid.NewGuid(), "Betoneira", null, TipoCamera.Canteiro, true, 0, TetoAnalisesDia: teto);
        var atualizar = new AtualizarCameraCommand(Guid.NewGuid(), "Betoneira", null, TipoCamera.Canteiro, true, 0, TetoAnalisesDia: teto);

        var resultadoCriar = new CriarCameraCommandValidator().Validate(criar);
        var resultadoAtualizar = new AtualizarCameraCommandValidator().Validate(atualizar);

        Assert.Equal(valido, resultadoCriar.IsValid);
        Assert.Equal(valido, resultadoAtualizar.IsValid);
        if (!valido) Assert.Contains(resultadoCriar.Errors, e => e.ErrorMessage == TetoDiarioCameraRegras.MensagemTetoForaDaFaixa);
    }

    [Fact]
    public void Validador_Atualizar_UsarTetoPadraoJuntoComTetoInformado_Recusa()
    {
        var validador = new AtualizarCameraCommandValidator();

        Assert.False(validador.Validate(new AtualizarCameraCommand(Guid.NewGuid(), "Betoneira", null, TipoCamera.Canteiro, true, 0,
            TetoAnalisesDia: 300, UsarTetoPadrao: true)).IsValid);
        Assert.True(validador.Validate(new AtualizarCameraCommand(Guid.NewGuid(), "Betoneira", null, TipoCamera.Canteiro, true, 0,
            UsarTetoPadrao: true)).IsValid);
        Assert.True(validador.Validate(new AtualizarCameraCommand(Guid.NewGuid(), "Betoneira", null, TipoCamera.Canteiro, true, 0,
            TetoAnalisesDia: 300, UsarTetoPadrao: false)).IsValid);
    }

    [Fact]
    public async Task Atualizar_CamposOmitidos_NaoMudamFacialNemTeto()
    {
        var (db, obra) = await ComObra(nameof(Atualizar_CamposOmitidos_NaoMudamFacialNemTeto));
        var camera = new Camera { ObraId = obra.Id, Nome = "Betoneira", ReconhecimentoFacial = true, TetoAnalisesDia = 700 };
        db.Add(camera);
        await db.SaveChangesAsync();

        await new AtualizarCameraCommandHandler(db).Handle(
            new AtualizarCameraCommand(camera.Id, "Betoneira", null, TipoCamera.Canteiro, true, 0), default);

        var lida = await db.Cameras.SingleAsync();
        Assert.True(lida.ReconhecimentoFacial);
        Assert.Equal(700, lida.TetoAnalisesDia);
    }

    [Fact]
    public async Task Atualizar_InformaFacialETeto_EDepoisVoltaAoTetoPadrao()
    {
        var (db, obra) = await ComObra(nameof(Atualizar_InformaFacialETeto_EDepoisVoltaAoTetoPadrao));
        var camera = new Camera { ObraId = obra.Id, Nome = "Betoneira" };
        db.Add(camera);
        await db.SaveChangesAsync();
        var handler = new AtualizarCameraCommandHandler(db);

        await handler.Handle(new AtualizarCameraCommand(camera.Id, "Betoneira", null, TipoCamera.Canteiro, true, 0,
            ReconhecimentoFacial: true, TetoAnalisesDia: 1500), default);
        var depoisDeInformar = (await db.Cameras.AsNoTracking().SingleAsync());
        await handler.Handle(new AtualizarCameraCommand(camera.Id, "Betoneira", null, TipoCamera.Canteiro, true, 0,
            ReconhecimentoFacial: false, UsarTetoPadrao: true), default);
        var depoisDoPadrao = (await db.Cameras.AsNoTracking().SingleAsync());

        Assert.True(depoisDeInformar.ReconhecimentoFacial);
        Assert.Equal(1500, depoisDeInformar.TetoAnalisesDia);
        Assert.False(depoisDoPadrao.ReconhecimentoFacial);
        Assert.Null(depoisDoPadrao.TetoAnalisesDia);
    }

    [Fact]
    public async Task Listar_DevolveFacialTetoEfetivoAnalisesDeHojeETetoAtingido()
    {
        var relogio = new RelogioDeTeste(); // 30/11/2026 12:00 UTC = 09:00 em Brasília
        var hoje = new DateTime(2026, 11, 30);
        var (db, obra) = await ComObra(nameof(Listar_DevolveFacialTetoEfetivoAnalisesDeHojeETetoAtingido));
        db.AddRange(
            // Teto próprio 10, já atingido hoje.
            new Camera { ObraId = obra.Id, Nome = "A", ReconhecimentoFacial = true, TetoAnalisesDia = 10, DiaDoConsumo = hoje, AnalisesNoDia = 10 },
            // Sem teto próprio: vale o global (2000); 30 análises hoje.
            new Camera { ObraId = obra.Id, Nome = "B", DiaDoConsumo = hoje, AnalisesNoDia = 30 },
            // Contadores de ontem: hoje ainda não analisou, e o teto de ontem não vale mais.
            new Camera { ObraId = obra.Id, Nome = "C", TetoAnalisesDia = 5, DiaDoConsumo = hoje.AddDays(-1), AnalisesNoDia = 5 });
        await db.SaveChangesAsync();

        var lista = await new ListarCamerasQueryHandler(db, Options.Create(new TetoDiarioCameraOpcoes()), relogio)
            .Handle(new ListarCamerasQuery(obra.Id), default);

        var a = lista.Single(x => x.Nome == "A");
        var b = lista.Single(x => x.Nome == "B");
        var c = lista.Single(x => x.Nome == "C");
        Assert.Equal((true, (int?)10, 10, 10, true), (a.ReconhecimentoFacial, a.TetoAnalisesDia, a.TetoAnalisesDiaEfetivo, a.AnalisesHoje, a.TetoAtingidoHoje));
        Assert.Equal((false, (int?)null, 2000, 30, false), (b.ReconhecimentoFacial, b.TetoAnalisesDia, b.TetoAnalisesDiaEfetivo, b.AnalisesHoje, b.TetoAtingidoHoje));
        Assert.Equal(((int?)5, 5, 0, false), (c.TetoAnalisesDia, c.TetoAnalisesDiaEfetivo, c.AnalisesHoje, c.TetoAtingidoHoje));
    }

    [Fact]
    public async Task Listar_TetoGlobalZero_EfetivoZeroENuncaAtingidoPorAnalises()
    {
        var relogio = new RelogioDeTeste();
        var (db, obra) = await ComObra(nameof(Listar_TetoGlobalZero_EfetivoZeroENuncaAtingidoPorAnalises));
        db.Add(new Camera { ObraId = obra.Id, Nome = "A", DiaDoConsumo = new DateTime(2026, 11, 30), AnalisesNoDia = 99_999 });
        await db.SaveChangesAsync();

        var item = Assert.Single(await new ListarCamerasQueryHandler(db, Options.Create(new TetoDiarioCameraOpcoes { AnalisesPorCamera = 0 }), relogio)
            .Handle(new ListarCamerasQuery(obra.Id), default));

        Assert.Equal(0, item.TetoAnalisesDiaEfetivo);
        Assert.Equal(99_999, item.AnalisesHoje);
        Assert.False(item.TetoAtingidoHoje);
    }
}
