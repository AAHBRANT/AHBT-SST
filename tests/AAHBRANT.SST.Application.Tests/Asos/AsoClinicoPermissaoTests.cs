using AAHBRANT.SST.Application.Asos.Queries;
using AAHBRANT.SST.Application.Common.Seguranca;
using AAHBRANT.SST.Application.Tests.TestSupport;
using AAHBRANT.SST.Application.Trabalhadores.Queries;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Infrastructure.Persistencia;
using AAHBRANT.SST.Infrastructure.Seguranca;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.Tests.Asos;

// LGPD (10/12/2026): observações clínicas do ASO e CPF/RG completos só para quem tem aso:ver_clinico
// na obra do trabalhador. Sem a permissão: clínico nulo, CPF/RG mascarados; status do ASO continua.
public class AsoClinicoPermissaoTests
{
    static AsoClinicoPermissaoTests() => ChavesCpfDeTeste.Configurar();

    private static readonly Guid ObraA = Guid.NewGuid();
    private static readonly Guid ObraB = Guid.NewGuid();

    private sealed class PermissaoFalsa(EscopoPermissao escopo) : IPermissaoUsuarioAtual
    {
        public List<string> Consultadas { get; } = new();

        public Task<EscopoPermissao> ObterEscopoAsync(string codigoPermissao, CancellationToken ct)
        {
            Consultadas.Add(codigoPermissao);
            return Task.FromResult(codigoPermissao == PermissoesDadoSensivel.AsoVerClinico ? escopo : PermissoesDadoSensivel.Nenhum);
        }
    }

    private static PermissaoFalsa ComClinicoGlobal() => new(new EscopoPermissao(true, Array.Empty<Guid>()));
    private static PermissaoFalsa SemClinico() => new(PermissoesDadoSensivel.Nenhum);
    private static PermissaoFalsa ComClinicoNaObra(Guid obra) => new(new EscopoPermissao(false, new[] { obra }));

    private static async Task<(SstDbContext Db, Trabalhador DeA, Trabalhador DeB, Aso AsoA, Aso AsoB)> SemearAsync()
    {
        var opcoes = new DbContextOptionsBuilder<SstDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        var db = new SstDbContext(opcoes, new CurrentUserService());

        var funcao = new Funcao { Nome = "Pedreiro" };
        db.Obras.AddRange(new Obra { Id = ObraA, Nome = "Obra A" }, new Obra { Id = ObraB, Nome = "Obra B" });
        var deA = new Trabalhador { ObraId = ObraA, Funcao = funcao, Nome = "Trabalhador A", Cpf = "12345678901", Rg = "12.345.678-9" };
        var deB = new Trabalhador { ObraId = ObraB, Funcao = funcao, Nome = "Trabalhador B", Cpf = "98765432100", Rg = "MG1234567" };
        db.Funcoes.Add(funcao);
        db.Trabalhadores.AddRange(deA, deB);
        await db.SaveChangesAsync();

        var asoA = new Aso { TrabalhadorId = deA.Id, DataExame = DateTime.UtcNow, DataValidade = DateTime.UtcNow.AddYears(1), ObservacoesClinicas = "clinico A" };
        var asoB = new Aso { TrabalhadorId = deB.Id, DataExame = DateTime.UtcNow, DataValidade = DateTime.UtcNow.AddYears(1), ObservacoesClinicas = "clinico B" };
        db.Asos.AddRange(asoA, asoB);
        await db.SaveChangesAsync();
        return (db, deA, deB, asoA, asoB);
    }

    [Fact]
    public async Task Detalhe_ComAsoVerClinico_DevolveObservacoesClinicas()
    {
        var (db, _, _, asoA, _) = await SemearAsync();
        var permissoes = ComClinicoGlobal();

        var aso = await new ObterAsoPorIdQueryHandler(db, permissoes).Handle(new ObterAsoPorIdQuery(asoA.Id), default);

        Assert.Equal("clinico A", aso!.ObservacoesClinicas);
        Assert.Contains(PermissoesDadoSensivel.AsoVerClinico, permissoes.Consultadas);
    }

    [Fact]
    public async Task Detalhe_SemAsoVerClinico_ObservacoesNulasMasStatusContinua()
    {
        var (db, _, _, asoA, _) = await SemearAsync();

        var aso = await new ObterAsoPorIdQueryHandler(db, SemClinico()).Handle(new ObterAsoPorIdQuery(asoA.Id), default);

        Assert.NotNull(aso);
        Assert.Null(aso!.ObservacoesClinicas);
        Assert.Equal(asoA.ResultadoStatus, aso.ResultadoStatus);
        Assert.Equal(asoA.DataValidade, aso.DataValidade);
    }

    [Fact]
    public async Task Detalhe_SemServicoDePermissao_FalhaFechada()
    {
        var (db, _, _, asoA, _) = await SemearAsync();

        var aso = await new ObterAsoPorIdQueryHandler(db).Handle(new ObterAsoPorIdQuery(asoA.Id), default);

        Assert.Null(aso!.ObservacoesClinicas);
    }

    [Fact]
    public async Task Listar_ClinicoSoNaObraA_OcultaClinicoDaObraB()
    {
        var (db, _, _, asoA, asoB) = await SemearAsync();

        var lista = await new ListarAsosQueryHandler(db, ComClinicoNaObra(ObraA)).Handle(new ListarAsosQuery(), default);

        Assert.Equal("clinico A", lista.Single(a => a.Id == asoA.Id).ObservacoesClinicas);
        Assert.Null(lista.Single(a => a.Id == asoB.Id).ObservacoesClinicas);
    }

    [Fact]
    public async Task PerfilCompleto_ComAsoVerClinico_DevolveClinicoCpfERgCompletos()
    {
        var (db, deA, _, _, _) = await SemearAsync();

        var perfil = await new ObterPerfilCompletoTrabalhadorQueryHandler(db, ComClinicoGlobal())
            .Handle(new ObterPerfilCompletoTrabalhadorQuery(deA.Id), default);

        Assert.Equal("12345678901", perfil!.Cpf);
        Assert.Equal("12.345.678-9", perfil.Rg);
        Assert.Equal("clinico A", perfil.Asos.Single().ObservacoesClinicas);
    }

    [Fact]
    public async Task PerfilCompleto_SemAsoVerClinico_OcultaClinicoEMascaraCpfERg()
    {
        var (db, deA, _, _, _) = await SemearAsync();

        var perfil = await new ObterPerfilCompletoTrabalhadorQueryHandler(db, SemClinico())
            .Handle(new ObterPerfilCompletoTrabalhadorQuery(deA.Id), default);

        Assert.Equal("***.456.789-**", perfil!.Cpf);
        Assert.Equal("**.***.**8-9", perfil.Rg);
        Assert.Null(perfil.Asos.Single().ObservacoesClinicas);
        Assert.Single(perfil.Asos);
    }

    [Fact]
    public async Task PerfilCompleto_ClinicoEmOutraObra_TrataComoSemPermissao()
    {
        var (db, deA, _, _, _) = await SemearAsync();

        var perfil = await new ObterPerfilCompletoTrabalhadorQueryHandler(db, ComClinicoNaObra(ObraB))
            .Handle(new ObterPerfilCompletoTrabalhadorQuery(deA.Id), default);

        Assert.Equal("***.456.789-**", perfil!.Cpf);
        Assert.Null(perfil.Asos.Single().ObservacoesClinicas);
    }

    [Theory]
    [InlineData("123.456.789-01", "***.456.789-**")]
    [InlineData("12345678901", "***.456.789-**")]
    [InlineData("123", "***.***.***-**")]
    [InlineData("", "")]
    public void MascaraCpf(string entrada, string esperado) => Assert.Equal(esperado, MascaraDocumento.Cpf(entrada));

    [Theory]
    [InlineData("MG1234567", "*******67")]
    [InlineData("12.345.678-9", "**.***.**8-9")]
    [InlineData("1234", "****")]
    [InlineData(null, null)]
    public void MascaraRg(string? entrada, string? esperado) => Assert.Equal(esperado, MascaraDocumento.Rg(entrada));
}
