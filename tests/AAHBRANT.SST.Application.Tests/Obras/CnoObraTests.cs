using AAHBRANT.SST.Application.Obras.Commands;
using AAHBRANT.SST.Application.Tests.TestSupport;
using AAHBRANT.SST.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.Tests.Obras;

public class CnoObraTests
{
    private static readonly byte[] PngMinimo = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };

    private static CriarObraCommand NovaObra(string? cno) => new(
        Codigo: "OB-CNO", Nome: "Obra CNO", Cliente: null, Status: StatusObra.Planejada,
        DataInicio: null, DataPrevisaoTermino: null, Endereco: null, Cidade: null, Uf: null, Cnpj: null,
        LogoConteudo: PngMinimo, LogoContentType: "image/png", Cno: cno);

    private static AtualizarObraCommand Atualizar(Guid id, string? cno) => new(
        Id: id, Codigo: "OB-CNO", Nome: "Obra CNO", Cliente: null, Status: StatusObra.Planejada,
        DataInicio: null, DataPrevisaoTermino: null, DataTerminoReal: null, Endereco: null, Cidade: null, Uf: null,
        Cno: cno);

    [Fact]
    public async Task Criar_SalvaCnoSemEspacosNasPontas()
    {
        var db = DbContextFactory.Criar();
        var id = await new CriarObraCommandHandler(db).Handle(NovaObra("  90.021.96264/77 "), CancellationToken.None);

        var obra = await db.Obras.SingleAsync(o => o.Id == id);
        Assert.Equal("90.021.96264/77", obra.Cno);
    }

    [Fact]
    public async Task Atualizar_SemEnviarCno_MantemOQueEstavaSalvo()
    {
        var db = DbContextFactory.Criar();
        var id = await new CriarObraCommandHandler(db).Handle(NovaObra("90.021.96264/77"), CancellationToken.None);

        await new AtualizarObraCommandHandler(db).Handle(Atualizar(id, null), CancellationToken.None);

        Assert.Equal("90.021.96264/77", (await db.Obras.SingleAsync(o => o.Id == id)).Cno);
    }

    [Fact]
    public async Task Atualizar_ComCnoVazio_LimpaECnoNovoSubstitui()
    {
        var db = DbContextFactory.Criar();
        var id = await new CriarObraCommandHandler(db).Handle(NovaObra("90.021.96264/77"), CancellationToken.None);

        await new AtualizarObraCommandHandler(db).Handle(Atualizar(id, "11.222.33333/44"), CancellationToken.None);
        Assert.Equal("11.222.33333/44", (await db.Obras.SingleAsync(o => o.Id == id)).Cno);

        await new AtualizarObraCommandHandler(db).Handle(Atualizar(id, ""), CancellationToken.None);
        Assert.Null((await db.Obras.SingleAsync(o => o.Id == id)).Cno);
    }

    [Fact]
    public void Validador_RejeitaCnoMaiorQue20Caracteres()
    {
        var resultado = new CriarObraCommandValidator().Validate(NovaObra(new string('9', 21)));
        Assert.Contains(resultado.Errors, e => e.PropertyName == "Cno");
    }
}
