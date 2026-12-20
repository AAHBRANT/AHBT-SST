using AAHBRANT.SST.Application.Dds.Commands;
using AAHBRANT.SST.Application.Dds.Queries;
using AAHBRANT.SST.Application.Tests.TestSupport;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.Tests.Obras;

// DDS semanal com obra paralisada (20/12/2026): dia parado sem registro não cobra DDS e a semana pode encerrar.
public class ParalisacaoObraDdsSemanalTests
{
    private static async Task<(Infrastructure.Persistencia.SstDbContext Db, DdsSemanal Semana)> MontarAsync(DateTime inicioParalisacao)
    {
        var db = DbContextFactory.Criar();
        var obra = new Obra { Codigo = "OB-1", Nome = "Obra", Status = StatusObra.Paralisada };
        var usuario = new Usuario { Nome = "Técnico", Email = "tec@x.com", AzureAdObjectId = "aad-tec" };
        db.Obras.Add(obra);
        db.Usuarios.Add(usuario);
        var segunda = new DateTime(2026, 12, 21);
        var semana = new DdsSemanal
        {
            ObraId = obra.Id, ResponsavelUsuarioId = usuario.Id,
            DataInicioSemana = segunda, DataFimSemana = segunda.AddDays(4),
        };
        db.DdsSemanais.Add(semana);
        db.ParalisacoesObra.Add(new ParalisacaoObra
        {
            ObraId = obra.Id, DataInicio = inicioParalisacao, DataRetorno = new DateTime(2027, 1, 5),
            Motivo = MotivoParalisacaoObra.RecessoFeriasColetivas,
        });
        await db.SaveChangesAsync();
        return (db, semana);
    }

    [Fact]
    public async Task Detalhe_MarcaDiasParalisados_EEncerrarAceita()
    {
        var (db, semana) = await MontarAsync(new DateTime(2026, 12, 20));

        var detalhe = await new ObterDdsSemanalDetalheQueryHandler(db).Handle(new ObterDdsSemanalDetalheQuery(semana.Id), default);
        Assert.All(detalhe!.Dias, d => Assert.True(d.ObraParalisada));
        Assert.All(detalhe.Dias, d => Assert.Equal("Recesso/férias coletivas", d.MotivoParalisacao));

        await new EncerrarDdsSemanalCommandHandler(db).Handle(new EncerrarDdsSemanalCommand(semana.Id, "aad-tec", null, null), default);
        Assert.Equal(StatusDdsSemanal.Concluida, (await db.DdsSemanais.SingleAsync()).Status);
    }

    [Fact]
    public async Task Encerrar_ParalisacaoParcial_AindaCobraDiasTrabalhados()
    {
        // Parada a partir de quarta: segunda e terça continuam sem registro.
        var (db, semana) = await MontarAsync(new DateTime(2026, 12, 23));

        var detalhe = await new ObterDdsSemanalDetalheQueryHandler(db).Handle(new ObterDdsSemanalDetalheQuery(semana.Id), default);
        Assert.Equal(3, detalhe!.Dias.Count(d => d.ObraParalisada));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new EncerrarDdsSemanalCommandHandler(db).Handle(new EncerrarDdsSemanalCommand(semana.Id, "aad-tec", null, null), default));
        Assert.Contains("Faltam 2 dia(s)", ex.Message);
    }
}
