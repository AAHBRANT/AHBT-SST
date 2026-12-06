using AAHBRANT.SST.Application.EstoquesEpi.Minimo;
using AAHBRANT.SST.Application.Tests.TestSupport;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.Tests.EstoquesEpi;

// Administração > Integrações > Prazo de reposição (06/12/2026): padrão global para obras sem histórico.
public class PrazoReposicaoPadraoTests
{
    [Theory]
    [InlineData(12, true, 20, 12)]   // calculado pelo G-NESIS: usa o da obra
    [InlineData(12, false, 20, 20)]  // sem cálculo: usa o padrão
    [InlineData(0, true, 20, 20)]    // valor inválido na obra: cai no padrão
    public void Efetivo_escolhe_entre_obra_e_padrao(int daObra, bool calculado, int padrao, int esperado)
        => Assert.Equal(esperado, PrazoReposicaoEpi.Efetivo(daObra, calculado ? DateTime.UtcNow : null, padrao));

    [Fact]
    public async Task Sem_configuracao_o_padrao_e_15()
    {
        var db = DbContextFactory.Criar();
        Assert.Equal(15, await PrazoReposicaoEpi.PadraoAsync(db, default));
    }

    [Fact]
    public async Task Salvar_padrao_atualiza_so_obras_sem_calculo()
    {
        var db = DbContextFactory.Criar();
        var semHistorico = new Obra { Codigo = "A", Nome = "Sem histórico", PrazoReposicaoEpiDias = 15 };
        var calculada = new Obra { Codigo = "B", Nome = "Calculada", PrazoReposicaoEpiDias = 9, PrazoReposicaoEpiCalculadoEmUtc = DateTime.UtcNow, PrazoReposicaoEpiAmostras = 4 };
        db.Obras.AddRange(semHistorico, calculada);
        await db.SaveChangesAsync();

        await new DefinirPrazoReposicaoPadraoCommandHandler(db).Handle(new DefinirPrazoReposicaoPadraoCommand(25), default);
        await new DefinirPrazoReposicaoPadraoCommandHandler(db).Handle(new DefinirPrazoReposicaoPadraoCommand(30), default);

        Assert.Equal(1, await db.ConfiguracoesEstoqueEpi.CountAsync());
        Assert.Equal(30, await PrazoReposicaoEpi.PadraoAsync(db, default));
        Assert.Equal(30, (await db.Obras.SingleAsync(o => o.Id == semHistorico.Id)).PrazoReposicaoEpiDias);
        Assert.Equal(9, (await db.Obras.SingleAsync(o => o.Id == calculada.Id)).PrazoReposicaoEpiDias);
        Assert.Equal(30, await PrazoReposicaoEpi.DaObraAsync(db, semHistorico.Id, default));
        Assert.Equal(9, await PrazoReposicaoEpi.DaObraAsync(db, calculada.Id, default));
    }

    [Fact]
    public async Task Consulta_lista_obras_ativas_com_origem()
    {
        var db = DbContextFactory.Criar();
        db.Obras.AddRange(
            new Obra { Codigo = "A", Nome = "Aurora", PrazoReposicaoEpiDias = 12, PrazoReposicaoEpiCalculadoEmUtc = DateTime.UtcNow, PrazoReposicaoEpiAmostras = 7 },
            new Obra { Codigo = "B", Nome = "Bela Vista" },
            new Obra { Codigo = "C", Nome = "Concluída", Status = StatusObra.Concluida });
        await db.SaveChangesAsync();

        var r = await new ObterPrazoReposicaoConfiguracaoQueryHandler(db).Handle(new ObterPrazoReposicaoConfiguracaoQuery(), default);

        Assert.Equal(15, r.PadraoDias);
        Assert.Null(r.AlteradoEmUtc);
        Assert.Equal(new[] { "Aurora", "Bela Vista" }, r.Obras.Select(o => o.ObraNome));
        Assert.True(r.Obras[0].Calculado);
        Assert.Equal(7, r.Obras[0].PedidosMedidos);
        Assert.False(r.Obras[1].Calculado);
        Assert.Equal(15, r.Obras[1].Dias);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(120, true)]
    [InlineData(121, false)]
    public void Validador_aceita_1_a_120(int dias, bool valido)
        => Assert.Equal(valido, new DefinirPrazoReposicaoPadraoCommandValidator().Validate(new DefinirPrazoReposicaoPadraoCommand(dias)).IsValid);
}
