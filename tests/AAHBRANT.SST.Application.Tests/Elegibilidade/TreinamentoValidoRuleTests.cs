using AAHBRANT.SST.Application.Common;
using AAHBRANT.SST.Application.Elegibilidade.Rules;
using AAHBRANT.SST.Application.Tests.TestSupport;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Domain.Interfaces;

namespace AAHBRANT.SST.Application.Tests.Elegibilidade;

public class TreinamentoValidoRuleTests
{
    private static Trabalhador CriarTrabalhador(string nomeFuncao = "Pedreiro") => new()
    {
        Nome = "Trabalhador Teste",
        Matricula = "MAT-0002",
        Cpf = "11111111111",
        ObraId = Guid.NewGuid(),
        Funcao = new Funcao { Nome = nomeFuncao },
    };

    private static CursoTreinamento CriarCurso() => new()
    {
        Nome = "NR-35 Trabalho em Altura",
        ValidadeEmMeses = 24,
    };

    [Fact]
    public async Task Sem_treinamento_algum_nao_e_atendido()
    {
        using var db = DbContextFactory.Criar();
        var trabalhador = CriarTrabalhador();
        db.Trabalhadores.Add(trabalhador);
        await db.SaveChangesAsync();

        var regra = new TreinamentoValidoRule(db);
        var resultado = await regra.AvaliarAsync(new EligibilityRequest { TrabalhadorId = trabalhador.Id, ObraId = trabalhador.ObraId });

        Assert.False(resultado.Atendido);
    }

    [Fact]
    public async Task Treinamento_dentro_da_validade_e_atendido()
    {
        using var db = DbContextFactory.Criar();
        var trabalhador = CriarTrabalhador();
        var curso = CriarCurso();
        db.Trabalhadores.Add(trabalhador);
        db.CursosTreinamento.Add(curso);
        db.Treinamentos.Add(new Treinamento
        {
            TrabalhadorId = trabalhador.Id,
            CursoTreinamentoId = curso.Id,
            DataRealizacao = DateTime.UtcNow.AddMonths(-6),
            DataValidade = DateTime.UtcNow.AddMonths(18),
            CargaHorariaRealizada = 8,
        });
        await db.SaveChangesAsync();

        var regra = new TreinamentoValidoRule(db);
        var resultado = await regra.AvaliarAsync(new EligibilityRequest { TrabalhadorId = trabalhador.Id, ObraId = trabalhador.ObraId });

        Assert.True(resultado.Atendido);
    }

    [Fact]
    public async Task Treinamento_vencido_nao_e_atendido()
    {
        using var db = DbContextFactory.Criar();
        var trabalhador = CriarTrabalhador();
        var curso = CriarCurso();
        db.Trabalhadores.Add(trabalhador);
        db.CursosTreinamento.Add(curso);
        db.Treinamentos.Add(new Treinamento
        {
            TrabalhadorId = trabalhador.Id,
            CursoTreinamentoId = curso.Id,
            DataRealizacao = DateTime.UtcNow.AddMonths(-30),
            DataValidade = DateTime.UtcNow.AddMonths(-6),
            CargaHorariaRealizada = 8,
        });
        await db.SaveChangesAsync();

        var regra = new TreinamentoValidoRule(db);
        var resultado = await regra.AvaliarAsync(new EligibilityRequest { TrabalhadorId = trabalhador.Id, ObraId = trabalhador.ObraId });

        Assert.False(resultado.Atendido);
    }

    // 10/12 às 22h de Brasília = 11/12 01h UTC. Treinamento que vence 10/12 ainda vale hoje em Brasília.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task Treinamento_que_vence_hoje_continua_valido_as_22h_de_brasilia(int horaUtc)
    {
        using var relogio = FusoBrasilia.FixarRelogioUtc(new DateTime(2026, 12, 11, horaUtc, 30, 0, DateTimeKind.Utc));
        using var db = DbContextFactory.Criar();
        var trabalhador = CriarTrabalhador();
        var curso = CriarCurso();
        db.Trabalhadores.Add(trabalhador);
        db.CursosTreinamento.Add(curso);
        db.Treinamentos.Add(new Treinamento
        {
            TrabalhadorId = trabalhador.Id,
            CursoTreinamentoId = curso.Id,
            DataRealizacao = new DateTime(2024, 12, 10),
            DataValidade = new DateTime(2026, 12, 10),
            CargaHorariaRealizada = 8,
        });
        await db.SaveChangesAsync();

        var regra = new TreinamentoValidoRule(db);
        var resultado = await regra.AvaliarAsync(new EligibilityRequest { TrabalhadorId = trabalhador.Id, ObraId = trabalhador.ObraId });

        Assert.True(resultado.Atendido);
    }

    [Fact]
    public void Hoje_usa_o_dia_de_brasilia_e_nao_o_utc()
    {
        using var _ = FusoBrasilia.FixarRelogioUtc(new DateTime(2026, 12, 11, 1, 0, 0, DateTimeKind.Utc));
        Assert.Equal(new DateTime(2026, 12, 10), FusoBrasilia.Hoje());
    }

    [Fact]
    public async Task Tecnico_de_seguranca_sem_treinamento_e_dispensado()
    {
        using var db = DbContextFactory.Criar();
        var trabalhador = CriarTrabalhador("Técnico de Segurança");
        db.Trabalhadores.Add(trabalhador);
        await db.SaveChangesAsync();

        var regra = new TreinamentoValidoRule(db);
        var resultado = await regra.AvaliarAsync(new EligibilityRequest { TrabalhadorId = trabalhador.Id, ObraId = trabalhador.ObraId });

        Assert.True(resultado.Atendido);
        Assert.Equal("Dispensado - Técnico de Segurança", resultado.Detalhe);
    }
}
