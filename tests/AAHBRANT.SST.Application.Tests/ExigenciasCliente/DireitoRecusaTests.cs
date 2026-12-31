using AAHBRANT.SST.Application.Common;
using AAHBRANT.SST.Application.ExigenciasCliente;
using AAHBRANT.SST.Application.Tests.TestSupport;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Domain.Enums;
using AAHBRANT.SST.Infrastructure.Documentos;
using AAHBRANT.SST.Infrastructure.Persistencia;

namespace AAHBRANT.SST.Application.Tests.ExigenciasCliente;

public class DireitoRecusaTests
{
    private static readonly DateTime Hoje = FusoBrasilia.Hoje();

    private static RegistroDireitoRecusa Registro(string local = "Torre 2") => new(Hoje, "AAHBRANT", "Gestor A", "Pessoa B", 4, local,
        OrigemDireitoRecusa.Engenharia, "Vala sem escoramento", RiscoDireitoRecusa.QuedaAltura | RiscoDireitoRecusa.Outro, "Soterramento");

    private static async Task<(SstDbContext Db, Guid ObraId)> PrepararAsync(bool ativa = true)
    {
        var db = DbContextFactory.Criar();
        var obra = new Obra { Codigo = "072", Nome = "Caxitu", ExigenciasInterCementDesde = ativa ? new DateTime(2026, 12, 21) : null };
        db.Obras.Add(obra);
        await db.SaveChangesAsync();
        return (db, obra.Id);
    }

    private static Task<Guid> SalvarAsync(SstDbContext db, Guid obraId, Guid? id = null, string? versao = null, string local = "Torre 2") =>
        new SalvarDireitoRecusaCommandHandler(db, new GeradorNumeroDocumentoService(db)).Handle(new(id, obraId, Registro(local), versao), default);
    private static Task<DireitoRecusaDto> LerAsync(SstDbContext db, Guid id) => new ObterDireitoRecusaQueryHandler(db).Handle(new(id), default);
    private static async Task GestaoAsync(SstDbContext db, Guid id, bool procede = true) =>
        await new AvaliarGestaoDireitoRecusaCommandHandler(db).Handle(new(id, procede, true, "Escorar a vala", "Gestor A", Hoje, (await LerAsync(db, id)).Versao), default);
    private static async Task SstAsync(SstDbContext db, Guid id, bool adequada) =>
        await new AvaliarSstDireitoRecusaCommandHandler(db).Handle(new(id, adequada, "Texto", "Técnico C", Hoje, (await LerAsync(db, id)).Versao), default);
    private static async Task EncerrarAsync(SstDbContext db, Guid id) =>
        await new EncerrarDireitoRecusaCommandHandler(db).Handle(new(id, true, false, "Gestor A", Hoje, (await LerAsync(db, id)).Versao), default);

    [Fact]
    public async Task ObraSemInterCement_NaoRegistraNemLista()
    {
        var (db, obra) = await PrepararAsync(false);
        await Assert.ThrowsAsync<InvalidOperationException>(() => SalvarAsync(db, obra));
        await Assert.ThrowsAsync<InvalidOperationException>(() => new ListarDireitosRecusaQueryHandler(db).Handle(new(obra), default));
    }

    [Fact]
    public async Task Fluxo_PassaPelasQuatroEtapasEmOrdem()
    {
        var (db, obra) = await PrepararAsync();
        var id = await SalvarAsync(db, obra);
        Assert.Matches(@"^DR-\d{4}-0001$", (await LerAsync(db, id)).Numero);
        await Assert.ThrowsAsync<InvalidOperationException>(() => SstAsync(db, id, true));
        await Assert.ThrowsAsync<InvalidOperationException>(() => EncerrarAsync(db, id));
        await GestaoAsync(db, id);
        Assert.Equal(SituacaoDireitoRecusa.AguardandoSst, (await LerAsync(db, id)).Situacao);
        await Assert.ThrowsAsync<InvalidOperationException>(() => EncerrarAsync(db, id));
        await SstAsync(db, id, true);
        Assert.Equal(SituacaoDireitoRecusa.AguardandoEncerramento, (await LerAsync(db, id)).Situacao);
        await EncerrarAsync(db, id);
        Assert.Equal(SituacaoDireitoRecusa.Encerrado, (await LerAsync(db, id)).Situacao);
        await Assert.ThrowsAsync<InvalidOperationException>(() => GestaoAsync(db, id));
    }

    [Fact]
    public async Task AcaoInadequada_VoltaParaGestao_ENovaAcaoExigeNovaAvaliacao()
    {
        var (db, obra) = await PrepararAsync();
        var id = await SalvarAsync(db, obra);
        await GestaoAsync(db, id);
        await SstAsync(db, id, false);
        Assert.Equal(SituacaoDireitoRecusa.GestaoRever, (await LerAsync(db, id)).Situacao);
        await Assert.ThrowsAsync<InvalidOperationException>(() => EncerrarAsync(db, id));
        await GestaoAsync(db, id);
        var r = await LerAsync(db, id);
        Assert.Equal(SituacaoDireitoRecusa.AguardandoSst, r.Situacao);
        Assert.Null(r.AcaoAdequada);
        Assert.Null(r.AvaliadorSst);
    }

    [Fact]
    public async Task Registro_SoMudaAntesDaGestao_EComVersaoAtual()
    {
        var (db, obra) = await PrepararAsync();
        var id = await SalvarAsync(db, obra);
        await Assert.ThrowsAsync<InvalidOperationException>(() => SalvarAsync(db, obra, id, "0"));
        await SalvarAsync(db, obra, id, (await LerAsync(db, id)).Versao, "Torre 3");
        Assert.Equal("Torre 3", (await LerAsync(db, id)).Local);
        await GestaoAsync(db, id);
        var versao = (await LerAsync(db, id)).Versao;
        await Assert.ThrowsAsync<InvalidOperationException>(() => SalvarAsync(db, obra, id, versao));
    }

    [Theory]
    [InlineData(true, false, true)]
    [InlineData(false, false, false)]
    [InlineData(true, true, false)]
    [InlineData(null, null, false)]
    public void Encerrar_SoComRiscoControladoESemRiscoRestante(bool? eliminado, bool? ainda, bool valido) =>
        Assert.Equal(valido, new EncerrarDireitoRecusaCommandValidator().Validate(new EncerrarDireitoRecusaCommand(Guid.NewGuid(), eliminado, ainda, "X", Hoje, "1")).IsValid);

    [Fact]
    public void Validadores_ExigemOQueOFormularioPede()
    {
        var v = new SalvarDireitoRecusaCommandValidator();
        bool Ok(RegistroDireitoRecusa r) => v.Validate(new SalvarDireitoRecusaCommand(null, Guid.NewGuid(), r, null)).IsValid;
        Assert.True(Ok(Registro()));
        Assert.False(Ok(Registro() with { OutroRisco = " " }));
        Assert.False(Ok(Registro() with { Riscos = 0 }));
        Assert.False(Ok(Registro() with { Riscos = (RiscoDireitoRecusa)64 }));
        Assert.False(Ok(Registro() with { Data = Hoje.AddDays(1) }));
        Assert.False(Ok(Registro() with { PessoasEnvolvidas = 0 }));
        Assert.False(new AvaliarGestaoDireitoRecusaCommandValidator().Validate(new AvaliarGestaoDireitoRecusaCommand(Guid.NewGuid(), false, true, "", "X", Hoje, "1")).IsValid);
        Assert.False(new AvaliarSstDireitoRecusaCommandValidator().Validate(new AvaliarSstDireitoRecusaCommand(Guid.NewGuid(), false, "", "X", Hoje, "1")).IsValid);
    }

    [Fact]
    public async Task AssinadoSoDepoisDeEncerrar_EExcluirTiraDaLista()
    {
        var (db, obra) = await PrepararAsync();
        var id = await SalvarAsync(db, obra);
        var anexar = new AnexarAssinadoDireitoRecusaCommand(id, new("assinado.pdf", "application/pdf", "%PDF-1.4"u8.ToArray()));
        await Assert.ThrowsAsync<InvalidOperationException>(() => new AnexarAssinadoDireitoRecusaCommandHandler(db).Handle(anexar, default));
        await GestaoAsync(db, id);
        await SstAsync(db, id, true);
        await EncerrarAsync(db, id);
        await new AnexarAssinadoDireitoRecusaCommandHandler(db).Handle(anexar, default);
        await new DivulgarDireitoRecusaCommandHandler(db).Handle(new(id, Hoje, "DDS"), default);
        Assert.Equal("assinado.pdf", (await new BaixarAssinadoDireitoRecusaQueryHandler(db).Handle(new(id), default)).Nome);
        Assert.Single(await new ListarDireitosRecusaQueryHandler(db).Handle(new(obra), default));
        await new ExcluirDireitoRecusaCommandHandler(db).Handle(new(id), default);
        Assert.Empty(await new ListarDireitosRecusaQueryHandler(db).Handle(new(obra), default));
    }
}
