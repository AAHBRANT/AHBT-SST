using AAHBRANT.SST.Application.Acidentes.Commands;
using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Application.Tests.TestSupport;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Domain.Enums;
using AAHBRANT.SST.Infrastructure.Auditoria;
using AAHBRANT.SST.Infrastructure.Persistencia;

namespace AAHBRANT.SST.Application.Tests.Acidentes;

// Regra do usuário (09/12/2026): revisar o registro só antes de assinar; depois de assinado, nunca.
public class RevisarRegistroAcidenteTests
{
    private sealed class UsuarioFalso : ICurrentUserService
    {
        public Guid? UsuarioId { get; set; }
        public bool TemAcessoGlobal => true;
        public IReadOnlyList<Guid> ObrasPermitidas => Array.Empty<Guid>();
        public void DefinirUsuarioId(Guid? usuarioId) => UsuarioId = usuarioId;
        public void DefinirEscopo(bool temAcessoGlobal, IReadOnlyList<Guid> obrasPermitidas) { }
    }

    private static async Task<(SstDbContext Db, Acidente Acidente, Usuario Usuario)> PrepararAsync(StatusDocumentoAssinatura? documento = null, bool comSignatario = false)
    {
        var db = DbContextFactory.Criar();
        var obra = new Obra { Codigo = "OB1", Nome = "Ponte" };
        var usuario = new Usuario { Nome = "Revisor", Email = "revisor@teste.local" };
        var acidente = new Acidente { ObraId = obra.Id, Local = "Escavação", Descricao = "Texto original.", ConclusaoInvestigacao = "Conclusão original." };
        db.Obras.Add(obra);
        db.Usuarios.Add(usuario);
        db.Acidentes.Add(acidente);
        if (documento is { } status)
        {
            var doc = new DocumentoAssinatura { EntidadeTipo = "Acidente", EntidadeId = acidente.Id, Status = status };
            db.DocumentosAssinatura.Add(doc);
            if (comSignatario)
                db.DocumentoSignatarios.Add(new DocumentoSignatario { DocumentoAssinaturaId = doc.Id, TrabalhadorId = Guid.NewGuid(), MetodoAutenticacao = MetodoAutenticacaoAssinatura.Biometria, AssinadoEm = DateTime.UtcNow });
        }
        await db.SaveChangesAsync();
        return (db, acidente, usuario);
    }

    private static Task Revisar(SstDbContext db, Guid id, Guid usuarioId, string descricao = "Texto revisado.") =>
        new RevisarRegistroAcidenteCommandHandler(db, new AuditoriaService(db), new UsuarioFalso { UsuarioId = usuarioId })
            .Handle(new RevisarRegistroAcidenteCommand(id, descricao, "Conclusão revisada.", "Consolidação documental"), default);

    [Fact]
    public async Task SemAssinatura_RevisaEGuardaAntesEDepoisNoHistorico()
    {
        var (db, acidente, usuario) = await PrepararAsync();

        await Revisar(db, acidente.Id, usuario.Id);

        Assert.Equal("Texto revisado.", acidente.Descricao);
        Assert.Equal("Conclusão revisada.", acidente.ConclusaoInvestigacao);
        var historico = await new ListarHistoricoRegistroAcidenteQueryHandler(db).Handle(new ListarHistoricoRegistroAcidenteQuery(acidente.Id), default);
        var revisao = Assert.Single(historico);
        Assert.Equal(RevisarRegistroAcidenteCommandHandler.AcaoAuditoria, revisao.Acao);
        Assert.Equal("Revisor", revisao.Usuario);
        Assert.Equal("Consolidação documental", revisao.Motivo);
        Assert.Equal("Texto original.", revisao.DescricaoAntes);
        Assert.Equal("Texto revisado.", revisao.DescricaoDepois);
        Assert.Equal("Conclusão original.", revisao.ConclusaoAntes);
    }

    [Theory]
    [InlineData(StatusDocumentoAssinatura.Finalizado, false)]
    [InlineData(StatusDocumentoAssinatura.EmAndamento, true)]
    public async Task Assinada_NaoPodeSerRevisadaNemAlterada(StatusDocumentoAssinatura status, bool comSignatario)
    {
        var (db, acidente, usuario) = await PrepararAsync(status, comSignatario);

        var erro = await Assert.ThrowsAsync<InvalidOperationException>(() => Revisar(db, acidente.Id, usuario.Id));
        Assert.Contains("já foi assinada", erro.Message);
        Assert.Equal("Texto original.", acidente.Descricao);
        Assert.True(await AssinaturaOcorrencia.EstaAssinadaAsync(db, acidente.Id, default));
    }

    [Fact]
    public async Task AssinaturaCancelada_PermiteRevisar()
    {
        var (db, acidente, usuario) = await PrepararAsync(StatusDocumentoAssinatura.Cancelado, comSignatario: true);

        await Revisar(db, acidente.Id, usuario.Id);

        Assert.Equal("Texto revisado.", acidente.Descricao);
    }

    [Fact]
    public async Task SemMudancaDeTexto_Recusa()
    {
        var (db, acidente, usuario) = await PrepararAsync();
        acidente.ConclusaoInvestigacao = "Conclusão revisada.";
        await db.SaveChangesAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() => Revisar(db, acidente.Id, usuario.Id, "Texto original."));
    }
}
