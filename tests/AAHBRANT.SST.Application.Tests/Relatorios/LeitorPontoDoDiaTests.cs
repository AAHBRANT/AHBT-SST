using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Application.Relatorios;
using AAHBRANT.SST.Application.Tests.TestSupport;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Infrastructure.Persistencia;
using AAHBRANT.SST.Infrastructure.Seguranca;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.Tests.Relatorios;

// Leitura do ponto de um dia para o confronto: CPF trocado pelo hash, cadastro do SST inteiro (sem o escopo por obra
// de quem roda), falhas viram "indisponível" (exceto cancelamento) e uma só consulta ao G-RH por data.
public class LeitorPontoDoDiaTests
{
    static LeitorPontoDoDiaTests() => ChavesCpfDeTeste.Configurar();

    private static readonly DateOnly Dia = new(2026, 10, 7);

    private static (SstDbContext Db, CurrentUserService Usuario) NovoBanco()
    {
        var usuario = new CurrentUserService();
        var opcoes = new DbContextOptionsBuilder<SstDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        return (new SstDbContext(opcoes, usuario), usuario);
    }

    private static EntradaPontoGrhDto Entrada(string cpf) =>
        new(cpf, Dia, Dia.ToDateTime(new TimeOnly(6, 50)), false, SituacaoDiaPonto.Trabalhado);

    private static PontoGrhSimulado Ponto(params EntradaPontoGrhDto[] entradas) =>
        new() { Responder = _ => new PontoDiaGrhResultado(entradas, Dia.ToDateTime(new TimeOnly(12, 0))) };

    private static LeitorPontoDoDia Leitor(PontoGrhSimulado ponto, SstDbContext db, LoggerSimulado<LeitorPontoDoDia>? logger = null) =>
        new(ponto, new CpfHashService(), db, logger ?? new LoggerSimulado<LeitorPontoDoDia>());

    [Fact]
    public async Task Cadastro_SoAtivos_InclusiveDeObraForaDoEscopoDeQuemRoda()
    {
        var (db, usuario) = NovoBanco();
        var obraDoEscopo = new Obra { Nome = "A", Codigo = "A" };
        var outraObra = new Obra { Nome = "B", Codigo = "B" };
        db.AddRange(obraDoEscopo, outraObra,
            new Trabalhador { Nome = "Ativo de outra obra", Cpf = "11111111111", ObraId = outraObra.Id },
            new Trabalhador { Nome = "Inativo", Cpf = "22222222222", ObraId = obraDoEscopo.Id, Ativo = false });
        await db.SaveChangesAsync();
        usuario.DefinirEscopo(false, new[] { obraDoEscopo.Id }); // o filtro global esconderia a outra obra
        var hash = new CpfHashService();

        var lido = await Leitor(Ponto(Entrada("11111111111"), Entrada("22222222222"), Entrada("33333333333")), db)
            .ObterAsync(Dia, CancellationToken.None);

        Assert.Equal(new[] { hash.CalcularHash("11111111111") }, lido.CpfHashesCadastrados);
        Assert.Equal(3, lido.Entradas.Count);
        Assert.False(lido.Indisponivel);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("abc.def-gh")]
    public async Task CpfVazioOuNaoNumerico_EDescartado(string cpfInvalido)
    {
        var (db, _) = NovoBanco();

        var lido = await Leitor(Ponto(Entrada(cpfInvalido), Entrada("123.456.789-09")), db).ObterAsync(Dia, CancellationToken.None);

        var e = Assert.Single(lido.Entradas);
        Assert.Equal(new CpfHashService().CalcularHash("12345678909"), e.CpfHash);
        Assert.DoesNotContain("12345678909", e.CpfHash); // o CPF em texto não segue adiante
    }

    [Fact]
    public async Task Cancelamento_ERelancado_NaoViraIndisponivel()
    {
        var (db, _) = NovoBanco();
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var ponto = new PontoGrhSimulado { Falha = new OperationCanceledException(cts.Token) };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Leitor(ponto, db).ObterAsync(Dia, cts.Token));
    }

    [Fact]
    public async Task Indisponibilidade_TambemFicaEmCache_UmaConsultaPorData()
    {
        var (db, _) = NovoBanco();
        var ponto = new PontoGrhSimulado { Falha = new TimeoutException("fora do ar") };
        var logger = new LoggerSimulado<LeitorPontoDoDia>();
        var leitor = Leitor(ponto, db, logger);

        var primeira = await leitor.ObterAsync(Dia, CancellationToken.None);
        var segunda = await leitor.ObterAsync(Dia, CancellationToken.None);
        await leitor.ObterAsync(Dia.AddDays(-1), CancellationToken.None);

        Assert.True(primeira.Indisponivel);
        Assert.Same(primeira, segunda);
        Assert.Equal(ConfrontoPontoDds.MotivoPontoForaDoAr, primeira.MotivoIndisponivel);
        Assert.Equal(new[] { Dia, Dia.AddDays(-1) }, ponto.Consultas);
        Assert.Equal(2, logger.Registros.Count); // um aviso por data, não por DDS
    }
}
