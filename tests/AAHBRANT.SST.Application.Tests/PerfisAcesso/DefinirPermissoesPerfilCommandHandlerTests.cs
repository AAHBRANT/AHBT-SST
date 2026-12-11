using AAHBRANT.SST.Application.Common.Seguranca;
using AAHBRANT.SST.Application.PerfisAcesso.Commands;
using AAHBRANT.SST.Application.Tests.TestSupport;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Domain.Enums;
using AAHBRANT.SST.Infrastructure.Persistencia;
using AAHBRANT.SST.Infrastructure.Seguranca;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace AAHBRANT.SST.Application.Tests.PerfisAcesso;

// Auditoria 10/12/2026: perfilacesso:gerenciar_permissoes não pode virar escada de privilégio —
// sem editar o Administrador, sem editar o próprio perfil, sem conceder o que não se tem.
public class DefinirPermissoesPerfilCommandHandlerTests
{
    private const string OidSolicitante = "oid-solicitante";

    private sealed record Cenario(
        SstDbContext Db, PerfilAcesso Admin, PerfilAcesso Tecnico, PerfilAcesso Alvo,
        Permissao QueTem, Permissao QueNaoTem);

    // Solicitante com o perfil Técnico (ou Administrador), que concede "usuario:ver" no escopo Obra.
    // O vínculo sem obra torna o alcance global; com obra, fica restrito a ela.
    private static async Task<Cenario> PrepararAsync(bool solicitanteEhAdmin = false, bool vinculoEmUmaObra = false)
    {
        var db = DbContextFactory.Criar();
        var admin = new PerfilAcesso { Nome = "Administrador", Tipo = TipoPerfilAcesso.Administrador, EhSistema = true };
        var tecnico = new PerfilAcesso { Nome = "Técnico", Tipo = TipoPerfilAcesso.TecnicoSeguranca, EhSistema = true };
        var alvo = new PerfilAcesso { Nome = "Encarregado", Tipo = TipoPerfilAcesso.TecnicoSeguranca };
        var queTem = new Permissao { Codigo = "usuario:ver", Modulo = "Usuario", Acao = "Ver" };
        var queNaoTem = new Permissao { Codigo = "usuario:excluir", Modulo = "Usuario", Acao = "Excluir" };
        var obra = new Obra { Codigo = "OA", Nome = "Obra A" };
        var solicitante = new Usuario { Nome = "Solicitante", Email = "s@x.com", AzureAdObjectId = OidSolicitante };
        db.PerfisAcesso.AddRange(admin, tecnico, alvo);
        db.Permissoes.AddRange(queTem, queNaoTem);
        db.Obras.Add(obra);
        db.Usuarios.Add(solicitante);
        await db.SaveChangesAsync();

        db.PerfisAcessoPermissoes.Add(new PerfilAcessoPermissao
        {
            PerfilAcessoId = tecnico.Id, PermissaoId = queTem.Id, Escopo = EscopoAcesso.Obra, Permitido = true
        });
        db.UsuariosPerfilObra.Add(new UsuarioPerfilObra
        {
            UsuarioId = solicitante.Id,
            PerfilAcessoId = solicitanteEhAdmin ? admin.Id : tecnico.Id,
            ObraId = vinculoEmUmaObra ? obra.Id : null
        });
        await db.SaveChangesAsync();
        return new Cenario(db, admin, tecnico, alvo, queTem, queNaoTem);
    }

    private static DefinirPermissoesPerfilCommandHandler Handler(SstDbContext db, AuditoriaDeTeste? auditoria = null) =>
        new(db, new AcessoPorObraService(db), new CurrentUserService(), auditoria ?? new AuditoriaDeTeste(),
            NullLogger<DefinirPermissoesPerfilCommandHandler>.Instance);

    private static DefinirPermissoesPerfilCommand Comando(PerfilAcesso perfil, bool autenticacao = true, params ItemPermissaoPerfil[] itens) =>
        new(perfil.Id, itens.ToList(), autenticacao ? OidSolicitante : null, autenticacao);

    private static ItemPermissaoPerfil Item(Permissao p, EscopoAcesso escopo = EscopoAcesso.Obra) => new(p.Id, escopo, true);

    [Fact]
    public async Task NaoAdministrador_NaoEditaPerfilAdministrador()
    {
        var c = await PrepararAsync();

        await Assert.ThrowsAsync<AcessoNegadoException>(() => Handler(c.Db).Handle(
            Comando(c.Admin, true, Item(c.QueTem)), default));
    }

    [Fact]
    public async Task NaoAdministrador_NaoEditaOProprioPerfil()
    {
        var c = await PrepararAsync();

        await Assert.ThrowsAsync<AcessoNegadoException>(() => Handler(c.Db).Handle(
            Comando(c.Tecnico, true, Item(c.QueTem)), default));
    }

    [Fact]
    public async Task NaoAdministrador_NaoConcedePermissaoQueNaoTem()
    {
        var c = await PrepararAsync();

        await Assert.ThrowsAsync<AcessoNegadoException>(() => Handler(c.Db).Handle(
            Comando(c.Alvo, true, Item(c.QueTem), Item(c.QueNaoTem)), default));
        Assert.False(await c.Db.PerfisAcessoPermissoes.AnyAsync(pp => pp.PerfilAcessoId == c.Alvo.Id));
    }

    [Fact]
    public async Task NaoAdministrador_ConcedePermissaoQueTem_ERegistraAuditoria()
    {
        var c = await PrepararAsync();
        var auditoria = new AuditoriaDeTeste();

        await Handler(c.Db, auditoria).Handle(Comando(c.Alvo, true, Item(c.QueTem)), default);

        Assert.True(await c.Db.PerfisAcessoPermissoes.AnyAsync(pp => pp.PerfilAcessoId == c.Alvo.Id && pp.PermissaoId == c.QueTem.Id));
        var registro = Assert.Single(auditoria.Registros);
        Assert.Equal("PerfilAcesso.PermissoesDefinidas", registro.Acao);
        Assert.Equal(c.Alvo.Id, registro.EntidadeId);
    }

    [Fact]
    public async Task NaoAdministradorRestritoAUmaObra_NaoConcedeAlcanceGlobal()
    {
        var c = await PrepararAsync(vinculoEmUmaObra: true);

        await Assert.ThrowsAsync<AcessoNegadoException>(() => Handler(c.Db).Handle(
            Comando(c.Alvo, true, Item(c.QueTem, EscopoAcesso.Global)), default));
    }

    [Fact]
    public async Task NaoAdministradorRestritoAUmaObra_ConcedeAlcanceObra()
    {
        var c = await PrepararAsync(vinculoEmUmaObra: true);

        await Handler(c.Db).Handle(Comando(c.Alvo, true, Item(c.QueTem, EscopoAcesso.Obra)), default);

        Assert.True(await c.Db.PerfisAcessoPermissoes.AnyAsync(pp => pp.PerfilAcessoId == c.Alvo.Id));
    }

    [Fact]
    public async Task NaoAdministrador_ReenviaPermissaoQueOPerfilJaTinha_SemBloquear()
    {
        // O perfil alvo já tem uma permissão que o solicitante não tem: reenviá-la (matriz "substituir
        // tudo") não é conceder nada novo, então não pode travar a edição das demais linhas.
        var c = await PrepararAsync();
        c.Db.PerfisAcessoPermissoes.Add(new PerfilAcessoPermissao
        {
            PerfilAcessoId = c.Alvo.Id, PermissaoId = c.QueNaoTem.Id, Escopo = EscopoAcesso.Obra, Permitido = true
        });
        await c.Db.SaveChangesAsync();

        await Handler(c.Db).Handle(Comando(c.Alvo, true, Item(c.QueNaoTem), Item(c.QueTem)), default);

        Assert.Equal(2, await c.Db.PerfisAcessoPermissoes.CountAsync(pp => pp.PerfilAcessoId == c.Alvo.Id));
    }

    [Fact]
    public async Task Administrador_EditaPerfilAdministradorEConcedeQualquerPermissao()
    {
        var c = await PrepararAsync(solicitanteEhAdmin: true);

        await Handler(c.Db).Handle(Comando(c.Admin, true, Item(c.QueNaoTem, EscopoAcesso.Global)), default);

        Assert.True(await c.Db.PerfisAcessoPermissoes.AnyAsync(pp => pp.PerfilAcessoId == c.Admin.Id && pp.PermissaoId == c.QueNaoTem.Id));
    }

    [Fact]
    public async Task AutenticacaoDesligada_NaoAplicaARegra()
    {
        var c = await PrepararAsync();

        await Handler(c.Db).Handle(Comando(c.Admin, false, Item(c.QueNaoTem)), default);

        Assert.True(await c.Db.PerfisAcessoPermissoes.AnyAsync(pp => pp.PerfilAcessoId == c.Admin.Id));
    }

    [Fact]
    public async Task PerfilInexistente_LancaKeyNotFound()
    {
        var c = await PrepararAsync();

        await Assert.ThrowsAsync<KeyNotFoundException>(() => Handler(c.Db).Handle(
            new DefinirPermissoesPerfilCommand(Guid.NewGuid(), new(), OidSolicitante, true), default));
    }
}
