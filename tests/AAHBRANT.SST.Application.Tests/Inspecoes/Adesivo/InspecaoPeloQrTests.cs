using AAHBRANT.SST.Application.Inspecoes.Adesivo;
using AAHBRANT.SST.Application.Tests.TestSupport;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Domain.Enums;
using AAHBRANT.SST.Infrastructure.Persistencia;

namespace AAHBRANT.SST.Application.Tests.Inspecoes.Adesivo;

// QR do item: qualquer pessoa consulta, só o Técnico de Segurança da obra inspeciona (23/12/2026).
public class InspecaoPeloQrTests
{
    private const string Uid = "ITM-teste";

    private static async Task<(SstDbContext Db, Obra Obra, Obra Outra, TagIdentificacao Tag)> CenarioAsync()
    {
        var db = DbContextFactory.Criar();
        var obra = new Obra { Codigo = "1", Nome = "Obra" };
        var outra = new Obra { Codigo = "2", Nome = "Outra" };
        var tema = new TemaInspecao { Nome = "Extintores" };
        var item = new ItemInspecionavel { TemaInspecaoId = tema.Id, ObraId = obra.Id, Identificacao = "EXT-1", Setor = "Almoxarifado", Local = "Sala 2" };
        var tag = new TagIdentificacao { Uid = Uid, Tipo = TipoTag.QrCode, Status = StatusTag.Vinculada, EntidadeVinculadaTipo = TipoEntidadeVinculada.ItemInspecionavel, EntidadeVinculadaId = item.Id };
        db.AddRange(obra, outra, tema, item, tag);
        await db.SaveChangesAsync();
        return (db, obra, outra, tag);
    }

    private static async Task<string> UsuarioAsync(SstDbContext db, TipoPerfilAcesso tipo, Guid? obraId, StatusUsuario status = StatusUsuario.Ativo)
    {
        var oid = Guid.NewGuid().ToString();
        var perfil = new PerfilAcesso { Nome = tipo.ToString(), Tipo = tipo };
        var u = new Usuario { Nome = "U", Email = $"{oid}@teste.com", AzureAdObjectId = oid, Status = status };
        db.AddRange(perfil, u, new UsuarioPerfilObra { UsuarioId = u.Id, PerfilAcessoId = perfil.Id, ObraId = obraId });
        await db.SaveChangesAsync();
        return oid;
    }

    private static Task<bool> Pode(SstDbContext db, string? oid) => new PodeInspecionarPeloQrQueryHandler(db).Handle(new(Uid, oid), default);

    [Fact]
    public async Task SoTecnicoDaObraDoItemInspeciona()
    {
        var (db, obra, outra, _) = await CenarioAsync();

        Assert.True(await Pode(db, await UsuarioAsync(db, TipoPerfilAcesso.TecnicoSeguranca, obra.Id)));
        Assert.True(await Pode(db, await UsuarioAsync(db, TipoPerfilAcesso.TecnicoSeguranca, null)));

        Assert.False(await Pode(db, await UsuarioAsync(db, TipoPerfilAcesso.TecnicoSeguranca, outra.Id)));
        Assert.False(await Pode(db, await UsuarioAsync(db, TipoPerfilAcesso.EngenheiroSeguranca, obra.Id)));
        Assert.False(await Pode(db, await UsuarioAsync(db, TipoPerfilAcesso.Administrador, null)));
        Assert.False(await Pode(db, await UsuarioAsync(db, TipoPerfilAcesso.TecnicoSeguranca, obra.Id, StatusUsuario.Inativo)));
        Assert.False(await Pode(db, null));
    }

    [Fact]
    public async Task QuemNaoETecnicoNaoCriaInspecao()
    {
        var (db, obra, _, _) = await CenarioAsync();
        var oid = await UsuarioAsync(db, TipoPerfilAcesso.Administrador, obra.Id);

        // Sem mediator: a recusa acontece antes de qualquer criação.
        Assert.Null(await new IniciarInspecaoPeloQrCommandHandler(db, null!).Handle(new(Uid, oid), default));
        Assert.Empty(db.Inspecoes);
    }

    [Fact]
    public async Task QrPerdidoNaoAbreNemInspeciona_EImprimirDeNovoGeraOutro()
    {
        var (db, obra, _, tag) = await CenarioAsync();
        var oid = await UsuarioAsync(db, TipoPerfilAcesso.TecnicoSeguranca, obra.Id);
        tag.Status = StatusTag.Perdida;
        await db.SaveChangesAsync();

        Assert.False(await Pode(db, oid));
        var itemId = tag.EntidadeVinculadaId!.Value;
        var novo = (await TagQrDoObjeto.GarantirAsync(db, TipoEntidadeVinculada.ItemInspecionavel, new[] { itemId }, default))[itemId];
        Assert.NotEqual(Uid, novo);
    }

    [Fact]
    public async Task ItemSemInspecaoAbreAPaginaPublica()
    {
        var (db, _, _, _) = await CenarioAsync();

        var dto = await new ResolverEquipamentoPublicoQueryHandler(db).Handle(new(Uid), default);

        Assert.Equal(("SemInspecao", "EXT-1", "Almoxarifado · Sala 2", "Extintores", "Obra", true, false),
            (dto!.Situacao, dto.ObjetoIdentificacao, dto.Local, dto.Tema, dto.ObraNome, dto.AceitaInspecao, dto.TemDocumento));
    }
}
