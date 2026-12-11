using AAHBRANT.SST.Application.Common.Seguranca;
using AAHBRANT.SST.Application.Tests.TestSupport;
using AAHBRANT.SST.Application.Usuarios.Commands;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Domain.Enums;
using AAHBRANT.SST.Infrastructure.Persistencia;
using AAHBRANT.SST.Infrastructure.Seguranca;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace AAHBRANT.SST.Application.Tests.Usuarios;

// Auditoria 06/10/2026 (A1): usuario:editar não pode virar escada para o perfil Administrador.
// Auditoria 10/12/2026: nem para ampliar escopo — só se concede a obra (ou o global) que já se tem.
public class AtribuirPerfilObraCommandHandlerTests
{
    private const string OidSolicitante = "oid-solicitante";

    private sealed record Cenario(SstDbContext Db, Usuario Alvo, PerfilAcesso Admin, PerfilAcesso Tecnico, Obra ObraA, Obra ObraB);

    private static async Task<Cenario> PrepararAsync(bool solicitanteEhAdmin, bool vinculoSolicitanteNaObraA = false)
    {
        var db = DbContextFactory.Criar();
        var admin = new PerfilAcesso { Nome = "Administrador", Tipo = TipoPerfilAcesso.Administrador, EhSistema = true };
        var tecnico = new PerfilAcesso { Nome = "Técnico", Tipo = TipoPerfilAcesso.TecnicoSeguranca, EhSistema = true };
        var solicitante = new Usuario { Nome = "Solicitante", Email = "s@x.com", AzureAdObjectId = OidSolicitante };
        var alvo = new Usuario { Nome = "Alvo", Email = "a@x.com", AzureAdObjectId = "oid-alvo" };
        var obraA = new Obra { Codigo = "OA", Nome = "Obra A" };
        var obraB = new Obra { Codigo = "OB", Nome = "Obra B" };
        db.PerfisAcesso.AddRange(admin, tecnico);
        db.Usuarios.AddRange(solicitante, alvo);
        db.Obras.AddRange(obraA, obraB);
        await db.SaveChangesAsync();

        db.UsuariosPerfilObra.Add(new UsuarioPerfilObra
        {
            UsuarioId = solicitante.Id,
            PerfilAcessoId = solicitanteEhAdmin ? admin.Id : tecnico.Id,
            ObraId = vinculoSolicitanteNaObraA ? obraA.Id : null
        });
        await db.SaveChangesAsync();
        return new Cenario(db, alvo, admin, tecnico, obraA, obraB);
    }

    // Escopo como o EscopoPorObraMiddleware deixaria: global (padrão), ou restrito às obras informadas.
    private static AtribuirPerfilObraCommandHandler Handler(SstDbContext db, AuditoriaDeTeste? auditoria = null, params Guid[] obrasDoSolicitante)
    {
        var usuarioAtual = new CurrentUserService();
        if (obrasDoSolicitante.Length > 0)
            usuarioAtual.DefinirEscopo(temAcessoGlobal: false, obrasDoSolicitante);
        return new AtribuirPerfilObraCommandHandler(db, usuarioAtual, auditoria ?? new AuditoriaDeTeste(),
            NullLogger<AtribuirPerfilObraCommandHandler>.Instance);
    }

    [Fact]
    public async Task NaoAdministrador_NaoConcedePerfilAdministrador()
    {
        var c = await PrepararAsync(solicitanteEhAdmin: false);

        await Assert.ThrowsAsync<AcessoNegadoException>(() => Handler(c.Db).Handle(
            new AtribuirPerfilObraCommand(c.Alvo.Id, c.Admin.Id, null, OidSolicitante, true), default));
    }

    [Fact]
    public async Task NaoAdministrador_NaoConcedePerfilASiMesmo()
    {
        var c = await PrepararAsync(solicitanteEhAdmin: false);
        var solicitante = await c.Db.Usuarios.FirstAsync(u => u.AzureAdObjectId == OidSolicitante);

        await Assert.ThrowsAsync<AcessoNegadoException>(() => Handler(c.Db).Handle(
            new AtribuirPerfilObraCommand(solicitante.Id, c.Tecnico.Id, null, OidSolicitante, true), default));
    }

    [Fact]
    public async Task Administrador_ConcedePerfilAdministrador()
    {
        var c = await PrepararAsync(solicitanteEhAdmin: true);

        var id = await Handler(c.Db).Handle(
            new AtribuirPerfilObraCommand(c.Alvo.Id, c.Admin.Id, null, OidSolicitante, true), default);

        Assert.NotEqual(Guid.Empty, id);
    }

    [Fact]
    public async Task NaoAdministradorGlobal_ConcedePerfilComumAOutroUsuario()
    {
        var c = await PrepararAsync(solicitanteEhAdmin: false);

        var id = await Handler(c.Db).Handle(
            new AtribuirPerfilObraCommand(c.Alvo.Id, c.Tecnico.Id, null, OidSolicitante, true), default);

        Assert.NotEqual(Guid.Empty, id);
    }

    [Fact]
    public async Task NaoAdministradorRestritoAObraA_NaoConcedeEscopoGlobal()
    {
        var c = await PrepararAsync(solicitanteEhAdmin: false, vinculoSolicitanteNaObraA: true);

        await Assert.ThrowsAsync<AcessoNegadoException>(() => Handler(c.Db, null, c.ObraA.Id).Handle(
            new AtribuirPerfilObraCommand(c.Alvo.Id, c.Tecnico.Id, null, OidSolicitante, true), default));
        Assert.False(await c.Db.UsuariosPerfilObra.AnyAsync(v => v.UsuarioId == c.Alvo.Id));
    }

    [Fact]
    public async Task NaoAdministradorRestritoAObraA_NaoConcedeObraB()
    {
        var c = await PrepararAsync(solicitanteEhAdmin: false, vinculoSolicitanteNaObraA: true);

        await Assert.ThrowsAsync<AcessoNegadoException>(() => Handler(c.Db, null, c.ObraA.Id).Handle(
            new AtribuirPerfilObraCommand(c.Alvo.Id, c.Tecnico.Id, c.ObraB.Id, OidSolicitante, true), default));
    }

    [Fact]
    public async Task NaoAdministradorRestritoAObraA_ConcedeNaObraA()
    {
        var c = await PrepararAsync(solicitanteEhAdmin: false, vinculoSolicitanteNaObraA: true);

        var id = await Handler(c.Db, null, c.ObraA.Id).Handle(
            new AtribuirPerfilObraCommand(c.Alvo.Id, c.Tecnico.Id, c.ObraA.Id, OidSolicitante, true), default);

        Assert.NotEqual(Guid.Empty, id);
    }

    [Fact]
    public async Task AdministradorDeUmaObra_ConcedeEscopoGlobal()
    {
        var c = await PrepararAsync(solicitanteEhAdmin: true, vinculoSolicitanteNaObraA: true);

        var id = await Handler(c.Db, null, c.ObraA.Id).Handle(
            new AtribuirPerfilObraCommand(c.Alvo.Id, c.Tecnico.Id, null, OidSolicitante, true), default);

        Assert.NotEqual(Guid.Empty, id);
    }

    [Fact]
    public async Task Atribuicao_RegistraNaTrilhaDeAuditoria()
    {
        var c = await PrepararAsync(solicitanteEhAdmin: false);
        var auditoria = new AuditoriaDeTeste();

        var id = await Handler(c.Db, auditoria).Handle(
            new AtribuirPerfilObraCommand(c.Alvo.Id, c.Tecnico.Id, null, OidSolicitante, true), default);

        var registro = Assert.Single(auditoria.Registros);
        Assert.Equal("UsuarioPerfilObra.Atribuido", registro.Acao);
        Assert.Equal(id, registro.EntidadeId);
    }

    [Fact]
    public async Task AtribuicaoNegada_NaoRegistraAuditoria()
    {
        var c = await PrepararAsync(solicitanteEhAdmin: false, vinculoSolicitanteNaObraA: true);
        var auditoria = new AuditoriaDeTeste();

        await Assert.ThrowsAsync<AcessoNegadoException>(() => Handler(c.Db, auditoria, c.ObraA.Id).Handle(
            new AtribuirPerfilObraCommand(c.Alvo.Id, c.Tecnico.Id, c.ObraB.Id, OidSolicitante, true), default));
        Assert.Empty(auditoria.Registros);
    }

    [Fact]
    public async Task ObraInexistente_LancaKeyNotFound()
    {
        var c = await PrepararAsync(solicitanteEhAdmin: true);

        await Assert.ThrowsAsync<KeyNotFoundException>(() => Handler(c.Db).Handle(
            new AtribuirPerfilObraCommand(c.Alvo.Id, c.Tecnico.Id, Guid.NewGuid(), OidSolicitante, true), default));
    }

    [Fact]
    public async Task AutenticacaoDesligada_NaoAplicaARegra()
    {
        var c = await PrepararAsync(solicitanteEhAdmin: false);

        var id = await Handler(c.Db).Handle(
            new AtribuirPerfilObraCommand(c.Alvo.Id, c.Admin.Id, null, null, false), default);

        Assert.NotEqual(Guid.Empty, id);
    }
}
