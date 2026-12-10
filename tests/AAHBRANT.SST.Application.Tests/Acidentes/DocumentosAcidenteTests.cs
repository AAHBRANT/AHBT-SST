using AAHBRANT.SST.Application.Acidentes.Commands;
using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Application.Tests.TestSupport;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Domain.Enums;
using AAHBRANT.SST.Infrastructure.Auditoria;
using AAHBRANT.SST.Infrastructure.Persistencia;

namespace AAHBRANT.SST.Application.Tests.Acidentes;

// Documentos anexos (10/12/2026): antes da assinatura anexa e remove; depois só acrescenta, com motivo.
public class DocumentosAcidenteTests
{
    private static readonly byte[] Pdf = "%PDF-1.4 teste"u8.ToArray();

    private sealed class UsuarioFalso : ICurrentUserService
    {
        public Guid? UsuarioId { get; set; }
        public bool TemAcessoGlobal => true;
        public IReadOnlyList<Guid> ObrasPermitidas => Array.Empty<Guid>();
        public void DefinirUsuarioId(Guid? usuarioId) => UsuarioId = usuarioId;
        public void DefinirEscopo(bool temAcessoGlobal, IReadOnlyList<Guid> obrasPermitidas) { }
    }

    private static async Task<(SstDbContext Db, Acidente Acidente, UsuarioFalso Usuario)> PrepararAsync(bool assinada = false)
    {
        var db = DbContextFactory.Criar();
        var obra = new Obra { Codigo = "OB1", Nome = "Ponte" };
        var usuario = new Usuario { Nome = "Gabriel", Email = "gabriel@teste.local" };
        var acidente = new Acidente { ObraId = obra.Id, Local = "Eixo 02", Descricao = "Texto." };
        db.Obras.Add(obra);
        db.Usuarios.Add(usuario);
        db.Acidentes.Add(acidente);
        if (assinada)
            db.DocumentosAssinatura.Add(new DocumentoAssinatura { EntidadeTipo = "Acidente", EntidadeId = acidente.Id, Status = StatusDocumentoAssinatura.Finalizado });
        await db.SaveChangesAsync();
        return (db, acidente, new UsuarioFalso { UsuarioId = usuario.Id });
    }

    private static Task<Guid> Anexar(SstDbContext db, UsuarioFalso u, Guid acidenteId, string? motivo = null) =>
        new AnexarDocumentoAcidenteCommandHandler(db, new AuditoriaService(db), u)
            .Handle(new AnexarDocumentoAcidenteCommand(acidenteId, TipoDocumentoOcorrencia.Vistoria, "vistoria.pdf", "application/pdf", Pdf, null, motivo), default);

    private static Task Remover(SstDbContext db, UsuarioFalso u, Guid documentoId) =>
        new RemoverDocumentoAcidenteCommandHandler(db, new AuditoriaService(db), u).Handle(new RemoverDocumentoAcidenteCommand(documentoId), default);

    [Fact]
    public async Task SemAssinatura_AnexaComHashERemoveComHistorico()
    {
        var (db, acidente, u) = await PrepararAsync();

        var id = await Anexar(db, u, acidente.Id);
        var lista = await new ListarDocumentosAcidenteQueryHandler(db).Handle(new ListarDocumentosAcidenteQuery(acidente.Id), default);
        var doc = Assert.Single(lista.Documentos);
        Assert.False(lista.Assinada);
        Assert.False(doc.AposAssinatura);
        Assert.Equal("Gabriel", doc.AnexadoPor);
        Assert.Equal(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Pdf)), doc.HashSha256);

        await Remover(db, u, id);

        Assert.Empty((await new ListarDocumentosAcidenteQueryHandler(db).Handle(new ListarDocumentosAcidenteQuery(acidente.Id), default)).Documentos);
        var historico = await new ListarHistoricoRegistroAcidenteQueryHandler(db).Handle(new ListarHistoricoRegistroAcidenteQuery(acidente.Id), default);
        Assert.Equal(new[] { DocumentosOcorrencia.AcaoAnexado, DocumentosOcorrencia.AcaoRemovido }, historico.Select(h => h.Acao));
        Assert.All(historico, h => Assert.Equal("vistoria.pdf", h.Arquivo));
    }

    [Fact]
    public async Task Assinada_ExigeMotivoEMarcaComoAposAssinatura()
    {
        var (db, acidente, u) = await PrepararAsync(assinada: true);

        var erro = await Assert.ThrowsAsync<InvalidOperationException>(() => Anexar(db, u, acidente.Id));
        Assert.Contains("motivo", erro.Message);

        await Anexar(db, u, acidente.Id, "Laudo recebido depois da assinatura");
        var doc = Assert.Single((await new ListarDocumentosAcidenteQueryHandler(db).Handle(new ListarDocumentosAcidenteQuery(acidente.Id), default)).Documentos);
        Assert.True(doc.AposAssinatura);
        Assert.Equal("Laudo recebido depois da assinatura", doc.MotivoAposAssinatura);
    }

    [Fact]
    public async Task Assinada_NaoRemoveNemOAnexadoAntes()
    {
        var (db, acidente, u) = await PrepararAsync();
        var id = await Anexar(db, u, acidente.Id);
        db.DocumentosAssinatura.Add(new DocumentoAssinatura { EntidadeTipo = "Acidente", EntidadeId = acidente.Id, Status = StatusDocumentoAssinatura.Finalizado });
        await db.SaveChangesAsync();

        var erro = await Assert.ThrowsAsync<InvalidOperationException>(() => Remover(db, u, id));
        Assert.Contains("já foi assinada", erro.Message);
        Assert.Single((await new ListarDocumentosAcidenteQueryHandler(db).Handle(new ListarDocumentosAcidenteQuery(acidente.Id), default)).Documentos);
    }

    [Fact]
    public void Validador_RecusaTipoNaoPermitidoEConteudoQueNaoConfere()
    {
        var v = new AnexarDocumentoAcidenteCommandValidator();
        Assert.False(v.Validate(new AnexarDocumentoAcidenteCommand(Guid.NewGuid(), TipoDocumentoOcorrencia.Outro, "x.exe", "application/x-msdownload", Pdf, null, null)).IsValid);
        Assert.False(v.Validate(new AnexarDocumentoAcidenteCommand(Guid.NewGuid(), TipoDocumentoOcorrencia.Outro, "x.pdf", "application/pdf", new byte[] { 1, 2, 3 }, null, null)).IsValid);
        Assert.True(v.Validate(new AnexarDocumentoAcidenteCommand(Guid.NewGuid(), TipoDocumentoOcorrencia.Laudo, "x.pdf", "application/pdf", Pdf, null, null)).IsValid);
    }
}
