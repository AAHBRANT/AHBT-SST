using AAHBRANT.SST.Application.Acidentes;
using AAHBRANT.SST.Application.Alertas.Motor;
using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Domain.Enums;
using AAHBRANT.SST.Infrastructure.Persistencia;
using AAHBRANT.SST.Infrastructure.Seguranca;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.Tests.Acidentes;

public class PrazoCatAcidenteTests
{
    // 07/12/2026 é segunda-feira; 11/12/2026, sexta.
    private static readonly DateTime Segunda = new(2026, 12, 7);
    private static readonly DateTime Sexta = new(2026, 12, 11);

    [Theory]
    [InlineData(TipoOcorrencia.Acidente, true, true)]
    [InlineData(TipoOcorrencia.DoencaOcupacional, true, true)]
    [InlineData(TipoOcorrencia.Acidente, false, false)]
    [InlineData(TipoOcorrencia.QuaseAcidente, true, false)]
    [InlineData(TipoOcorrencia.RegistroOcorrencia, true, false)]
    [InlineData(TipoOcorrencia.OcorrenciaComPessoaExterna, false, false)]
    public void ExigeCat_SoAcidenteOuDoencaComFuncionario(TipoOcorrencia tipo, bool temFuncionario, bool esperado)
        => Assert.Equal(esperado, PrazoCatAcidente.ExigeCat(tipo, temFuncionario));

    [Fact]
    public void Prazo_EhOProximoDiaUtil()
    {
        Assert.Equal(Segunda.AddDays(1), PrazoCatAcidente.PrazoFinal(Segunda, GravidadeAcidente.ComAfastamento));
        // Sexta → segunda (fim de semana não conta).
        Assert.Equal(Sexta.AddDays(3), PrazoCatAcidente.PrazoFinal(Sexta, GravidadeAcidente.SemAfastamento));
    }

    [Fact]
    public void Prazo_Obito_EhOProprioDia()
        => Assert.Equal(Sexta, PrazoCatAcidente.PrazoFinal(Sexta, GravidadeAcidente.Obito));

    [Fact]
    public void Situacao_CobreTodosOsCasos()
    {
        var g = GravidadeAcidente.SemAfastamento;
        Assert.Equal(SituacaoCat.NaoSeAplica, PrazoCatAcidente.Situacao(false, Segunda, g, null, null, Segunda));
        Assert.Equal(SituacaoCat.AguardandoEmissao, PrazoCatAcidente.Situacao(true, Segunda, g, null, null, Segunda.AddDays(1).AddHours(20)));
        Assert.Equal(SituacaoCat.PrazoEncerrado, PrazoCatAcidente.Situacao(true, Segunda, g, null, null, Segunda.AddDays(2)));
        Assert.Equal(SituacaoCat.EmitidaNoPrazo, PrazoCatAcidente.Situacao(true, Segunda, g, "123", Segunda.AddDays(1).AddHours(10), Segunda.AddDays(5)));
        Assert.Equal(SituacaoCat.EmitidaForaDoPrazo, PrazoCatAcidente.Situacao(true, Segunda, g, "123", Segunda.AddDays(2), Segunda.AddDays(5)));
        Assert.Equal(SituacaoCat.Emitida, PrazoCatAcidente.Situacao(true, Segunda, g, "123", null, Segunda.AddDays(5)));
    }

    private static IAppDbContext CriarDb(string nome)
        => new SstDbContext(new DbContextOptionsBuilder<SstDbContext>().UseInMemoryDatabase(nome).Options, new CurrentUserService());

    private static async Task<Acidente> SalvarAcidenteAsync(IAppDbContext db, DateTime criadoEm, Guid? trabalhadorId, string? numeroCat = null)
    {
        var a = new Acidente
        {
            ObraId = Guid.NewGuid(), Tipo = TipoOcorrencia.Acidente, Local = "Frente 1", Descricao = "Teste",
            Data = Segunda, TrabalhadorId = trabalhadorId, NumeroCat = numeroCat,
        };
        db.Acidentes.Add(a);
        await db.SaveChangesAsync();
        a.CreatedAtUtc = criadoEm;
        await db.SaveChangesAsync();
        return a;
    }

    [Fact]
    public async Task Alerta_AcidenteComFuncionarioSemCat_Alerta()
    {
        var db = CriarDb(nameof(Alerta_AcidenteComFuncionarioSemCat_Alerta));
        var a = await SalvarAcidenteAsync(db, PrazoCatAcidente.ControladoApartirDeUtc.AddHours(1), Guid.NewGuid());

        var item = Assert.Single(await new AcidenteAlertaProvider(db).ObterItensAsync());
        Assert.Equal(AcidenteAlertaProvider.OrigemCat, item.EntidadeOrigemTipo);
        Assert.Equal(a.Id, item.EntidadeOrigemId);
        Assert.Equal(Segunda.AddDays(1), item.DataVencimento);
        Assert.Equal(TipoAlerta.CatPendente, item.TipoAlertaVencendo);
    }

    [Fact]
    public async Task Alerta_ComCatOuSemFuncionarioOuAntigo_NaoAlerta()
    {
        var db = CriarDb(nameof(Alerta_ComCatOuSemFuncionarioOuAntigo_NaoAlerta));
        var corte = PrazoCatAcidente.ControladoApartirDeUtc;
        await SalvarAcidenteAsync(db, corte.AddHours(1), Guid.NewGuid(), numeroCat: "2026.1");
        await SalvarAcidenteAsync(db, corte.AddHours(1), trabalhadorId: null);
        await SalvarAcidenteAsync(db, corte.AddSeconds(-1), Guid.NewGuid());

        Assert.Empty(await new AcidenteAlertaProvider(db).ObterItensAsync());
    }
}
