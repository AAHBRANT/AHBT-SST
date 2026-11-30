using AAHBRANT.SST.Application.EscopoPcmso;
using AAHBRANT.SST.Application.Tests.TestSupport;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.Tests.EscopoPcmso;

// Revisão do PGR x PCMSO (30/11/2026): o que muda entre duas revisões do PGR e entra no PCMSO, e como a pendência fecha.
public class ImpactoRevisaoPgrTests
{
    private static RetratoFuncaoPcmso F(string nome, int[] ghes, (string Perigo, NivelRisco Nivel)[] riscos, params string[] criticas) =>
        new(nome, ghes.ToList(), riscos.Select(r => new RetratoRiscoPcmso(r.Perigo, "Físico", r.Nivel)).ToList(), criticas.ToList());

    [Fact]
    public void Comparar_MesmaEstrutura_ComGheRenumerado_NaoTemMudanca()
    {
        var antes = new RetratoPcmso(new() { F("Pedreiro", new[] { 1 }, new[] { ("Ruído", NivelRisco.Moderado) }) });
        var depois = new RetratoPcmso(new() { F("PEDREIRO", new[] { 3 }, new[] { ("ruido", NivelRisco.Moderado) }) });

        var m = ImpactoRevisaoPgr.Comparar(antes, depois);

        Assert.Equal(0, m.Total);
    }

    [Fact]
    public void Comparar_FuncaoQueEntraOuSai_LevaRiscosECriticasJunto_SemRepetirNasOutrasListas()
    {
        var antes = new RetratoPcmso(new()
        {
            F("Pedreiro", new[] { 1 }, new[] { ("Ruído", NivelRisco.Moderado) }),
            F("Pintor", new[] { 2 }, new[] { ("Poeira de sílica", NivelRisco.Moderado) }),
        });
        var depois = new RetratoPcmso(new()
        {
            F("Pedreiro", new[] { 1 }, new[] { ("Ruído", NivelRisco.Moderado) }),
            F("Soldador", new[] { 5 }, new[] { ("Fumos metálicos", NivelRisco.Alto) }, "Trabalho em altura (NR-35)"),
        });

        var m = ImpactoRevisaoPgr.Comparar(antes, depois);

        Assert.Equal(2, m.Total);
        var entrou = Assert.Single(m.Funcoes, f => f.Tipo == TipoMudancaFuncaoPcmso.Entrou);
        Assert.Equal("Soldador", entrou.Funcao);
        Assert.Contains("Fumos metálicos", entrou.Riscos);
        Assert.Contains("Trabalho em altura (NR-35)", entrou.Criticas);
        Assert.Equal("Pintor", Assert.Single(m.Funcoes, f => f.Tipo == TipoMudancaFuncaoPcmso.Saiu).Funcao);
        Assert.Empty(m.Riscos);
        Assert.Empty(m.Criticas);
    }

    [Fact]
    public void Comparar_RiscoNovoRetiradoEComNivelDiferente_AgrupaAsFuncoes()
    {
        var antes = new RetratoPcmso(new()
        {
            F("Operador", new[] { 3 }, new[] { ("Ruído contínuo", NivelRisco.Moderado), ("Vibração", NivelRisco.Baixo) }),
            F("Motorista", new[] { 3 }, new[] { ("Ruído contínuo", NivelRisco.Moderado) }),
        });
        var depois = new RetratoPcmso(new()
        {
            F("Operador", new[] { 3 }, new[] { ("Ruído contínuo", NivelRisco.Alto), ("Calor", NivelRisco.Moderado) }, "Operação de equipamentos de movimentação de carga (NR-11)"),
            F("Motorista", new[] { 3 }, new[] { ("Ruído contínuo", NivelRisco.Alto) }),
        });

        var m = ImpactoRevisaoPgr.Comparar(antes, depois);

        var nivel = Assert.Single(m.Riscos, r => r.Tipo == TipoMudancaRiscoPcmso.Nivel);
        Assert.Equal(new[] { "Motorista", "Operador" }, nivel.Funcoes);
        Assert.Equal(NivelRisco.Moderado, nivel.NivelAntes);
        Assert.Equal(NivelRisco.Alto, nivel.NivelDepois);
        Assert.Equal("Calor", Assert.Single(m.Riscos, r => r.Tipo == TipoMudancaRiscoPcmso.Novo).Perigo);
        Assert.Equal("Vibração", Assert.Single(m.Riscos, r => r.Tipo == TipoMudancaRiscoPcmso.Retirado).Perigo);
        Assert.Equal(TipoMudancaCriticaPcmso.Nova, Assert.Single(m.Criticas).Tipo);
        Assert.Empty(m.Funcoes);
    }

    // Obra com PGR vigente, GHE 1 com ARMADOR exposto a queda de altura, PCMSO vigente com exames para o ARMADOR.
    private static async Task<(Infrastructure.Persistencia.SstDbContext Db, Obra Obra, Pgr Pgr, Atividade Atividade)> CriarAsync()
    {
        var db = DbContextFactory.Criar();
        var obra = new Obra { Nome = "Parque Roger", Codigo = "PR" };
        var armador = new Funcao { Nome = "ARMADOR" };
        db.AddRange(obra, armador);
        var pgr = new Pgr { ObraId = obra.Id, Nome = "PGR Parque Roger", Status = StatusPgr.Vigente, DataElaboracao = new DateTime(2026, 10, 1) };
        db.Pgrs.Add(pgr);
        db.PcmsoDetalhes.Add(new PcmsoDetalhe { ObraId = obra.Id, Nome = "PCMSO Parque Roger", Status = StatusPcmsoDocumento.Vigente, DataEmissao = new DateTime(2026, 10, 5) });
        var ghe = new Ghe { ObraId = obra.Id, Numero = 1, Setor = "Estrutura" };
        ghe.Funcoes.Add(new GheFuncao { FuncaoId = armador.Id });
        db.Ghes.Add(ghe);
        var atividade = new Atividade { ObraId = obra.Id, GheId = ghe.Id, Nome = "Montagem de pilares" };
        db.Atividades.Add(atividade);
        var queda = new Perigo { Nome = "Queda de altura", Agente = "Acidente" };
        db.Perigos.Add(queda);
        db.Riscos.Add(new Risco { AtividadeId = atividade.Id, PerigoId = queda.Id, NivelRisco = NivelRisco.Alto });
        db.ExamesFuncaoObra.Add(new ExameFuncaoObra { ObraId = obra.Id, FuncaoId = armador.Id, Exame = "Acuidade visual" });
        await db.SaveChangesAsync();
        return (db, obra, pgr, atividade);
    }

    private static async Task AdicionarRiscoAsync(Infrastructure.Persistencia.SstDbContext db, Atividade atividade, string perigo, NivelRisco nivel)
    {
        var p = new Perigo { Nome = perigo, Agente = "Químico" };
        db.Perigos.Add(p);
        db.Riscos.Add(new Risco { AtividadeId = atividade.Id, PerigoId = p.Id, NivelRisco = nivel });
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task Registrar_SemMudanca_FicaSemMudanca_ENaoAbrePendencia()
    {
        var (db, obra, pgr, _) = await CriarAsync();
        var antes = await ImpactoRevisaoPgr.CapturarAsync(db, obra.Id, default);

        var impacto = await ImpactoRevisaoPgr.RegistrarAsync(db, obra.Id, pgr.Id, antes, "João", default);

        Assert.NotNull(impacto);
        Assert.Equal(SituacaoImpactoPcmso.SemMudanca, impacto!.Situacao);
    }

    [Fact]
    public async Task Registrar_PrimeiraEstrutura_NaoGravaNada()
    {
        var (db, obra, pgr, _) = await CriarAsync();

        var impacto = await ImpactoRevisaoPgr.RegistrarAsync(db, obra.Id, pgr.Id, new RetratoPcmso(new()), "João", default);

        Assert.Null(impacto);
        Assert.Empty(await db.ImpactosPcmsoRevisaoPgr.ToListAsync());
    }

    [Fact]
    public async Task DuasRevisoesSemRevisarOPcmso_ASegundaSomaAsMudancasDaPrimeira()
    {
        var (db, obra, pgr, atividade) = await CriarAsync();
        var antes1 = await ImpactoRevisaoPgr.CapturarAsync(db, obra.Id, default);
        await AdicionarRiscoAsync(db, atividade, "Fumos metálicos", NivelRisco.Alto);
        var primeira = await ImpactoRevisaoPgr.RegistrarAsync(db, obra.Id, pgr.Id, antes1, "João", default);

        var antes2 = await ImpactoRevisaoPgr.CapturarAsync(db, obra.Id, default);
        await AdicionarRiscoAsync(db, atividade, "Poeira mineral", NivelRisco.Moderado);
        var segunda = await ImpactoRevisaoPgr.RegistrarAsync(db, obra.Id, pgr.Id, antes2, "João", default);

        Assert.Equal(SituacaoImpactoPcmso.Substituida, (await db.ImpactosPcmsoRevisaoPgr.FirstAsync(i => i.Id == primeira!.Id)).Situacao);
        Assert.Equal(SituacaoImpactoPcmso.Pendente, segunda!.Situacao);
        var riscos = ImpactoRevisaoPgr.LerMudancas(segunda.MudancasJson).Riscos.Select(r => r.Perigo).OrderBy(p => p).ToList();
        Assert.Equal(new[] { "Fumos metálicos", "Poeira mineral" }, riscos);
    }

    [Fact]
    public async Task NovaRevisaoDoPcmso_ComDataDepoisDaRevisaoDoPgr_FechaAPendencia()
    {
        var (db, obra, pgr, atividade) = await CriarAsync();
        var antes = await ImpactoRevisaoPgr.CapturarAsync(db, obra.Id, default);
        await AdicionarRiscoAsync(db, atividade, "Fumos metálicos", NivelRisco.Alto);
        var impacto = await ImpactoRevisaoPgr.RegistrarAsync(db, obra.Id, pgr.Id, antes, "João", default);

        await ImpactoRevisaoPgr.ResolverPorRevisaoPcmsoAsync(db, obra.Id, DateTime.UtcNow.AddDays(-2), null, default);
        await db.SaveChangesAsync();
        Assert.Equal(SituacaoImpactoPcmso.Pendente, (await db.ImpactosPcmsoRevisaoPgr.FirstAsync(i => i.Id == impacto!.Id)).Situacao);

        await ImpactoRevisaoPgr.ResolverPorRevisaoPcmsoAsync(db, obra.Id, DateTime.UtcNow, null, default);
        await db.SaveChangesAsync();
        Assert.Equal(SituacaoImpactoPcmso.PcmsoRevisado, (await db.ImpactosPcmsoRevisaoPgr.FirstAsync(i => i.Id == impacto!.Id)).Situacao);
    }

    private sealed class IaFake : IParecerImpactoPcmsoIa
    {
        public Task<ParecerImpactoPcmsoIa> GerarAsync(ContextoParecerImpactoPcmso contexto, CancellationToken ct) =>
            Task.FromResult(new ParecerImpactoPcmsoIa(false, "- Coberto pelo quadro atual.", "Mudanças cobertas pelo quadro de exames vigente."));
    }

    [Fact]
    public async Task ParecerDaIaSugereSemImpacto_NaoFechaAPendencia_SoAConfirmacaoDoEngenheiroFecha()
    {
        var (db, obra, pgr, atividade) = await CriarAsync();
        var antes = await ImpactoRevisaoPgr.CapturarAsync(db, obra.Id, default);
        await AdicionarRiscoAsync(db, atividade, "Fumos metálicos", NivelRisco.Alto);
        var impacto = await ImpactoRevisaoPgr.RegistrarAsync(db, obra.Id, pgr.Id, antes, "João", default);

        var dto = await new GerarParecerIaImpactoPcmsoCommandHandler(db, new IaFake()).Handle(new GerarParecerIaImpactoPcmsoCommand(impacto!.Id), default);

        Assert.Equal(ParecerIaImpactoPcmso.SemImpactoProvavel, dto!.ParecerIa);
        Assert.Equal(SituacaoImpactoPcmso.Pendente, dto.Situacao);
        Assert.Equal("Mudanças cobertas pelo quadro de exames vigente.", dto.ParecerIaJustificativa);

        await new ConfirmarSemImpactoPcmsoCommandHandler(db).Handle(new ConfirmarSemImpactoPcmsoCommand(impacto.Id, "Coberto.", null, "João"), default);

        var salvo = await db.ImpactosPcmsoRevisaoPgr.FirstAsync(i => i.Id == impacto.Id);
        Assert.Equal(SituacaoImpactoPcmso.SemImpactoConfirmado, salvo.Situacao);
        Assert.Equal("João", salvo.ConfirmadoPorNome);
        Assert.Equal("- Coberto pelo quadro atual.", salvo.ParecerIaNaConfirmacao);
    }

    [Fact]
    public async Task AbaPgrPcmso_FuncaoQueEntrou_NaoSeRepeteNasOutrasDivergencias()
    {
        var (db, obra, pgr, atividade) = await CriarAsync();
        var antes = await ImpactoRevisaoPgr.CapturarAsync(db, obra.Id, default);
        var soldador = new Funcao { Nome = "SOLDADOR" };
        db.Funcoes.Add(soldador);
        var ghe = await db.Ghes.FirstAsync();
        db.GheFuncoes.Add(new GheFuncao { GheId = ghe.Id, FuncaoId = soldador.Id });
        await db.SaveChangesAsync();
        await ImpactoRevisaoPgr.RegistrarAsync(db, obra.Id, pgr.Id, antes, "João", default);

        var r = await new ObterImpactoPcmsoObraQueryHandler(db).Handle(new ObterImpactoPcmsoObraQuery(obra.Id), default);

        Assert.NotNull(r!.Impacto);
        Assert.Equal("SOLDADOR", Assert.Single(r.Impacto!.Mudancas.Funcoes).Funcao);
        Assert.DoesNotContain(r.OutrasDivergencias, d => d.Funcao == "SOLDADOR");
        Assert.Equal(0, r.ExamesPorFuncao.GetValueOrDefault("SOLDADOR"));
    }
}
