using AAHBRANT.SST.Application.Alertas.Motor;
using AAHBRANT.SST.Application.Common;
using AAHBRANT.SST.Application.ExigenciasCliente;
using AAHBRANT.SST.Application.Tests.TestSupport;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Domain.Enums;
using AAHBRANT.SST.Infrastructure.Persistencia;

namespace AAHBRANT.SST.Application.Tests.ExigenciasCliente;

public class ExigenciasClienteTests
{
    private static readonly byte[] Pdf = "%PDF-1.4 teste"u8.ToArray();
    private static DateTime D(int a, int m, int d) => new(a, m, d);
    private static IDisposable Hoje(int a, int m, int d) => FusoBrasilia.FixarRelogioUtc(new DateTime(a, m, d, 15, 0, 0, DateTimeKind.Utc));

    private static async Task<(SstDbContext Db, Obra Obra)> PrepararAsync(DateTime? desde)
    {
        var db = DbContextFactory.Criar();
        var obra = new Obra { Codigo = "072", Nome = "Caxitu", ExigenciasInterCementDesde = desde };
        db.Obras.Add(obra);
        await db.SaveChangesAsync();
        return (db, obra);
    }

    private static SalvarDesvioExigenciaCommand Desvio(Guid obra, OrigemDesvioCliente origem, DateTime data, string codigo = "MD-01",
        ResultadoDesvioCliente resultado = ResultadoDesvioCliente.EmAnalise) =>
        new(null, obra, origem, codigo, null, data, null, "Sem óculos", null, origem == OrigemDesvioCliente.Notificacao ? data : null,
            null, null, resultado, null, null, null);

    [Fact]
    public void PrazoDefesa_ContaCincoDiasUteis() =>
        // sexta 08/01/2027 → seg 11, ter 12, qua 13, qui 14, sex 15
        Assert.Equal(D(2027, 1, 15), RegrasDesvioCliente.PrazoDefesa(D(2027, 1, 8)));

    [Theory]
    [InlineData(NivelDesvioCliente.Leve, 0, 0)]
    [InlineData(NivelDesvioCliente.Leve, 1, 1)]
    [InlineData(NivelDesvioCliente.Leve, 2, 2)]
    [InlineData(NivelDesvioCliente.Media, 0, 1)]
    [InlineData(NivelDesvioCliente.Media, 1, 2)]
    [InlineData(NivelDesvioCliente.Grave, 0, 2)]
    [InlineData(NivelDesvioCliente.Grave, 1, 4)]
    [InlineData(NivelDesvioCliente.Gravissima, 0, 3)]
    [InlineData(NivelDesvioCliente.Gravissima, 1, 6)]
    public void Multa_SegueATabelaDoAnexo(NivelDesvioCliente nivel, int reincidencia, int sm) =>
        Assert.Equal(sm, RegrasDesvioCliente.SalariosMinimos(nivel, reincidencia));

    [Fact]
    public async Task Reincidencia_Ate90Dias_SemContarAutodeclaracaoNemCancelada()
    {
        using var _ = Hoje(2027, 12, 1);
        var (db, obra) = await PrepararAsync(D(2026, 12, 21));
        var h = new SalvarDesvioExigenciaCommandHandler(db);
        await h.Handle(Desvio(obra.Id, OrigemDesvioCliente.Notificacao, D(2027, 1, 10)), default);
        await h.Handle(Desvio(obra.Id, OrigemDesvioCliente.Autodeclaracao, D(2027, 1, 20)), default);
        await h.Handle(Desvio(obra.Id, OrigemDesvioCliente.Notificacao, D(2027, 1, 25), resultado: ResultadoDesvioCliente.PenalidadeCancelada), default);
        await h.Handle(Desvio(obra.Id, OrigemDesvioCliente.Notificacao, D(2027, 4, 10)), default); // 90 dias da 1ª
        await h.Handle(Desvio(obra.Id, OrigemDesvioCliente.Notificacao, D(2027, 4, 11), "MD-02"), default); // outro código
        await h.Handle(Desvio(obra.Id, OrigemDesvioCliente.Notificacao, D(2027, 7, 10)), default); // 91 dias

        var l = await new ListarDesviosExigenciaQueryHandler(db).Handle(new(obra.Id), default);
        DesvioExigenciaDto Em(DateTime d) => l.Single(x => x.DataConstatacao == d);
        Assert.Equal(0, Em(D(2027, 1, 10)).Reincidencia);
        Assert.Equal(0, Em(D(2027, 1, 25)).SalariosMinimos);
        Assert.Equal((1, 2), (Em(D(2027, 4, 10)).Reincidencia, Em(D(2027, 4, 10)).SalariosMinimos));
        Assert.Equal(0, Em(D(2027, 4, 11)).Reincidencia);
        Assert.Equal(0, Em(D(2027, 7, 10)).Reincidencia);
    }

    [Fact]
    public async Task Autodeclaracao_SoFicaIsentaComCorrecaoComunicacaoEEvidencia()
    {
        using var _ = Hoje(2027, 1, 20);
        var (db, obra) = await PrepararAsync(D(2026, 12, 21));
        var h = new SalvarDesvioExigenciaCommandHandler(db);
        var c = Desvio(obra.Id, OrigemDesvioCliente.Autodeclaracao, D(2027, 1, 10));
        var id = await h.Handle(c, default);
        async Task<DesvioExigenciaDto> Ler() => Assert.Single(await new ListarDesviosExigenciaQueryHandler(db).Handle(new(obra.Id), default));

        Assert.False((await Ler()).Isento);
        Assert.Equal(3, (await Ler()).PendenciasIsencao.Count);
        await h.Handle(c with { Id = id, MedidaImediata = "Óculos entregue", DataComunicacao = D(2027, 1, 10), Evidencia = new("foto.pdf", "application/pdf", Pdf) }, default);
        Assert.True((await Ler()).Isento);
        // Editar sem reenviar o arquivo mantém a evidência; trocar a origem não é permitido.
        await h.Handle(c with { Id = id, MedidaImediata = "Óculos entregue", DataComunicacao = D(2027, 1, 11) }, default);
        Assert.True((await Ler()).Isento);
        await Assert.ThrowsAsync<InvalidOperationException>(() => h.Handle(c with { Id = id, Origem = OrigemDesvioCliente.Notificacao, DataNotificacao = D(2027, 1, 10) }, default));
    }

    [Fact]
    public void Competencias_CalculamAtrasoMultaEMesesSeguidos()
    {
        var gravadas = new[]
        {
            new CompetenciaExigenciaCliente { Ano = 2027, Mes = 1, Situacao = SituacaoBancoDoc.Aprovado, DataEnvio = D(2027, 1, 27) },
            new CompetenciaExigenciaCliente { Ano = 2027, Mes = 2, Situacao = SituacaoBancoDoc.Reprovado, DataEnvio = D(2027, 2, 20) },
            new CompetenciaExigenciaCliente { Ano = 2027, Mes = 3, Situacao = SituacaoBancoDoc.Enviado, DataEnvio = D(2027, 3, 25) },
        };
        var l = CompetenciasExigencia.Montar(D(2026, 12, 21), null, D(2027, 4, 1), gravadas);
        Assert.Equal(new[] { 12, 1, 2, 3, 4 }, l.Select(x => x.Mes));
        Assert.Equal((97, 10m, 1), (l[0].DiasAtraso, l[0].MultaPercentual, l[0].MesesSeguidosEmAtraso)); // teto de 10%
        Assert.Equal((2, 1m, 2), (l[1].DiasAtraso, l[1].MultaPercentual, l[1].MesesSeguidosEmAtraso));
        Assert.Equal((35, 3), (l[2].DiasAtraso, l[2].MesesSeguidosEmAtraso)); // reprovado segue contando
        Assert.Equal((0, 0), (l[3].DiasAtraso, l[3].MesesSeguidosEmAtraso));
        Assert.Equal(0, l[4].DiasAtraso);
    }

    [Fact]
    public void Competencias_AtivadaDepoisDoDia25_ComecaNoMesSeguinte_EParaNoTermino()
    {
        Assert.Empty(CompetenciasExigencia.Montar(D(2026, 12, 26), null, D(2026, 12, 30), []));
        Assert.Equal(2, CompetenciasExigencia.Montar(D(2027, 1, 1), D(2027, 2, 10), D(2027, 6, 1), []).Count);
    }

    [Fact]
    public async Task ObraSemAOpcao_NaoAceitaRegistroNemGeraAlerta()
    {
        using var _ = Hoje(2027, 2, 20);
        var (db, obra) = await PrepararAsync(null);
        await Assert.ThrowsAsync<InvalidOperationException>(() => new ListarCompetenciasExigenciaQueryHandler(db).Handle(new(obra.Id), default));
        await Assert.ThrowsAsync<InvalidOperationException>(() => new SalvarDesvioExigenciaCommandHandler(db)
            .Handle(Desvio(obra.Id, OrigemDesvioCliente.Autodeclaracao, D(2027, 1, 10)), default));
        Assert.Empty(await new ExigenciaClienteAlertaProvider(db).ObterItensAsync());
    }

    [Fact]
    public async Task Alertas_CumpridoOuObraDesligada_VaiComoSubstituido()
    {
        using var _ = Hoje(2027, 1, 20);
        var (db, obra) = await PrepararAsync(D(2027, 1, 4));
        db.DocumentosExigenciaCliente.Add(new DocumentoExigenciaCliente { ObraId = obra.Id, Tipo = TipoDocumentoExigencia.Ltcat, Titulo = "LTCAT", DataValidade = D(2027, 2, 1) });
        await db.SaveChangesAsync();
        await new SalvarDesvioExigenciaCommandHandler(db).Handle(Desvio(obra.Id, OrigemDesvioCliente.Notificacao, D(2027, 1, 18)), default);
        var p = new ExigenciaClienteAlertaProvider(db);

        var itens = await p.ObterItensAsync();
        Assert.Equal(3, itens.Count);
        Assert.All(itens, i => Assert.False(i.Substituido));
        Assert.Contains(itens, i => i.DataVencimento == D(2027, 1, 25));

        await new AtualizarCompetenciaExigenciaCommandHandler(db).Handle(new(obra.Id, 2027, 1, SituacaoBancoDoc.Enviado, D(2027, 1, 20), null, null), default);
        Assert.True((await p.ObterItensAsync()).Single(i => i.EntidadeOrigemTipo == "CompetenciaExigenciaCliente").Substituido);

        await new DefinirExigenciasInterCementCommandHandler(db).Handle(new(obra.Id, false, null), default);
        Assert.All(await p.ObterItensAsync(), i => Assert.True(i.Substituido));
    }

    [Fact]
    public void Validacao_ArtExigeNumeroEResponsavel_EReprovadoExigeMotivo()
    {
        var v = new SalvarDocumentoExigenciaCommandValidator();
        SalvarDocumentoExigenciaCommand Doc(TipoDocumentoExigencia t, SituacaoBancoDoc s) => new(null, Guid.NewGuid(), t, "Doc", null, null, null, null, s,
            s == SituacaoBancoDoc.NaoEnviado ? null : FusoBrasilia.Hoje(), null, null, null);
        Assert.Equal(2, v.Validate(Doc(TipoDocumentoExigencia.Art, SituacaoBancoDoc.NaoEnviado)).Errors.Count);
        Assert.True(v.Validate(Doc(TipoDocumentoExigencia.Ltcat, SituacaoBancoDoc.NaoEnviado)).IsValid);
        Assert.Contains(v.Validate(Doc(TipoDocumentoExigencia.Ltcat, SituacaoBancoDoc.Reprovado)).Errors, e => e.ErrorMessage.Contains("motivo"));
        Assert.False(v.Validate(Doc(TipoDocumentoExigencia.Ltcat, SituacaoBancoDoc.NaoEnviado) with { Arquivo = new("x.pdf", "application/pdf", "nao pdf"u8.ToArray()) }).IsValid);
    }

    [Fact]
    public void Validacao_CodigoNaoTipificadoExigeNivelDoComite()
    {
        var v = new SalvarDesvioExigenciaCommandValidator();
        var c = Desvio(Guid.NewGuid(), OrigemDesvioCliente.Autodeclaracao, FusoBrasilia.Hoje(), "NT-01");
        Assert.False(v.Validate(c).IsValid);
        Assert.True(v.Validate(c with { NivelComite = NivelDesvioCliente.Grave }).IsValid);
        Assert.False(v.Validate(c with { Codigo = "XX-99" }).IsValid);
    }

    [Fact]
    public void Ocultacao_NuncaFicaIsenta() =>
        Assert.NotEmpty(RegrasDesvioCliente.PendenciasIsencao("GV-12", "corrigido", D(2027, 1, 10), true));

    [Fact]
    public async Task BloqueioCadastral_DuasGravissimasEm12Meses_OuOcultacao()
    {
        using var _ = Hoje(2028, 12, 1);
        var (db, obra) = await PrepararAsync(D(2026, 12, 21));
        var h = new SalvarDesvioExigenciaCommandHandler(db);
        foreach (var (data, codigo) in new[] { (D(2027, 1, 10), "GV-01"), (D(2027, 6, 1), "GR-01"), (D(2028, 1, 10), "GV-03"), (D(2028, 6, 1), "GV-12") })
            await h.Handle(Desvio(obra.Id, OrigemDesvioCliente.Notificacao, data, codigo), default);
        var l = await new ListarDesviosExigenciaQueryHandler(db).Handle(new(obra.Id), default);
        Assert.Equal(new[] { "GV-03", "GV-12" }, l.Where(x => x.RiscoBloqueioCadastral).Select(x => x.Codigo).Order());

        var (db2, obra2) = await PrepararAsync(D(2026, 12, 21));
        var h2 = new SalvarDesvioExigenciaCommandHandler(db2);
        await h2.Handle(Desvio(obra2.Id, OrigemDesvioCliente.Notificacao, D(2027, 1, 10), "GV-01"), default);
        await h2.Handle(Desvio(obra2.Id, OrigemDesvioCliente.Notificacao, D(2028, 1, 11), "GV-03"), default); // passou de 12 meses
        Assert.All(await new ListarDesviosExigenciaQueryHandler(db2).Handle(new(obra2.Id), default), x => Assert.False(x.RiscoBloqueioCadastral));
    }

    [Fact]
    public void Competencia_EnviadaAntesDoDia5_Avisa()
    {
        var l = CompetenciasExigencia.Montar(D(2027, 1, 1), null, D(2027, 2, 10),
        [
            new CompetenciaExigenciaCliente { Ano = 2027, Mes = 1, Situacao = SituacaoBancoDoc.Enviado, DataEnvio = D(2027, 1, 4) },
            new CompetenciaExigenciaCliente { Ano = 2027, Mes = 2, Situacao = SituacaoBancoDoc.Enviado, DataEnvio = D(2027, 2, 5) },
        ]);
        Assert.Equal(new[] { true, false }, l.Select(x => x.EnviadoAntesDaAbertura));
    }

    [Fact]
    public void Catalogo_TemOs36CodigosDoAnexo()
    {
        var porNivel = CatalogoInfracoesCliente.Itens.GroupBy(i => i.Codigo[..2]).ToDictionary(g => g.Key, g => g.Count());
        Assert.Equal((12, 8, 10, 5, 1), (porNivel["GV"], porNivel["GR"], porNivel["MD"], porNivel["LV"], porNivel["NT"]));
        Assert.Equal(36, CatalogoInfracoesCliente.Itens.Select(i => i.Codigo).Distinct().Count());
        Assert.All(CatalogoInfracoesCliente.Itens, i => Assert.NotEmpty(i.TextoCompleto));
    }
}
