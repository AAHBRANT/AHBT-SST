using AAHBRANT.SST.Application.Alertas.Motor;
using AAHBRANT.SST.Application.Common;
using AAHBRANT.SST.Application.Obras.Commands;
using AAHBRANT.SST.Application.Obras.Paralisacao;
using AAHBRANT.SST.Application.Obras.Queries;
using AAHBRANT.SST.Application.Relatorios;
using AAHBRANT.SST.Application.Tests.Alertas;
using AAHBRANT.SST.Application.Tests.TestSupport;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Domain.Enums;
using AAHBRANT.SST.Domain.Interfaces;
using AAHBRANT.SST.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.Tests.Obras;

// Obra paralisada fora dos indicadores (20/12/2026). Relógio fixo: hoje = 20/12/2026 em Brasília.
public class ParalisacaoObraTests
{
    private static readonly DateTime Hoje = new(2026, 12, 20);
    private static IDisposable Relogio() => FusoBrasilia.FixarRelogioUtc(new DateTime(2026, 12, 20, 15, 0, 0, DateTimeKind.Utc));

    private static async Task<(SstDbContext Db, Obra Obra)> MontarAsync(StatusObra status = StatusObra.EmAndamento)
    {
        var db = DbContextFactory.Criar();
        var obra = new Obra { Codigo = "OB-1", Nome = "Obra Teste", Status = status };
        db.Obras.Add(obra);
        await db.SaveChangesAsync();
        return (db, obra);
    }

    private static ParalisarObraCommand Recesso(Guid obraId, DateTime inicio, DateTime? retorno = null, bool auto = false) =>
        new(obraId, MotivoParalisacaoObra.RecessoFeriasColetivas, inicio, retorno, auto, null, "Fulano");

    // ---------- PeriodosParalisacao (puro) ----------
    [Fact]
    public void Periodos_ContemEContaDias_RetornoExclusivo()
    {
        var p = new PeriodosParalisacao(new[] { (new DateTime(2026, 12, 20), (DateTime?)new DateTime(2027, 1, 5)) });
        Assert.True(p.Contem(new DateTime(2026, 12, 20)));
        Assert.True(p.Contem(new DateTime(2027, 1, 4)));
        Assert.False(p.Contem(new DateTime(2027, 1, 5)));
        Assert.False(p.Contem(new DateTime(2026, 12, 19)));
        Assert.Equal(12, p.DiasParalisados(new DateTime(2026, 12, 1), new DateTime(2026, 12, 31)));
        Assert.Equal(19, p.DiasAtivos(new DateTime(2026, 12, 1), new DateTime(2026, 12, 31)));
    }

    [Fact]
    public void Periodos_Aberto_ContaAteOFim()
    {
        var p = new PeriodosParalisacao(new[] { (new DateTime(2026, 12, 20), (DateTime?)null) });
        Assert.True(p.Contem(new DateTime(2030, 1, 1)));
        Assert.Equal(12, p.DiasParalisados(new DateTime(2026, 12, 1), new DateTime(2026, 12, 31)));
    }

    [Fact]
    public void EmpurrarVencimento_EstendePelosDiasParados_EItera()
    {
        // Parado 10..14 (5 dias) e 20..21 (2 dias). Vencimento 18 -> +5 = 23, que cobre o segundo período -> +2 = 25.
        var p = new PeriodosParalisacao(new[]
        {
            (new DateTime(2026, 12, 10), (DateTime?)new DateTime(2026, 12, 15)),
            (new DateTime(2026, 12, 20), (DateTime?)new DateTime(2026, 12, 22)),
        });
        Assert.Equal(new DateTime(2026, 12, 25), p.EmpurrarVencimento(new DateTime(2026, 12, 1), new DateTime(2026, 12, 18)));
        Assert.Equal(new DateTime(2026, 12, 5), p.EmpurrarVencimento(new DateTime(2026, 12, 1), new DateTime(2026, 12, 5)));
    }

    [Fact]
    public void EmpurrarVencimento_PeriodoAberto_NaoEmpurra()
    {
        // Paralisação agendada/aberta (sem retorno) antes do vencimento: fim desconhecido, vencimento fica igual.
        var p = new PeriodosParalisacao(new[] { (new DateTime(2026, 12, 20), (DateTime?)null) });
        Assert.Equal(new DateTime(2026, 12, 25), p.EmpurrarVencimento(new DateTime(2026, 12, 1), new DateTime(2026, 12, 25)));
    }

    [Theory]
    [InlineData(StatusObra.EmAndamento, true, StatusObra.Paralisada)]
    [InlineData(StatusObra.Paralisada, false, StatusObra.EmAndamento)]
    [InlineData(StatusObra.Concluida, true, StatusObra.Concluida)]
    [InlineData(StatusObra.Planejada, false, StatusObra.Planejada)]
    public void StatusEsperado(StatusObra atual, bool emCurso, StatusObra esperado)
    {
        var aberta = emCurso ? new ParalisacaoObra { DataInicio = Hoje.AddDays(-1) } : null;
        Assert.Equal(esperado, CalendarioObraAtiva.StatusEsperado(atual, aberta, Hoje));
    }

    // ---------- Paralisar ----------
    [Fact]
    public async Task Paralisar_Hoje_MudaStatusEGuardaAnterior()
    {
        using var _ = Relogio();
        var (db, obra) = await MontarAsync();

        var dto = await new ParalisarObraCommandHandler(db).Handle(Recesso(obra.Id, Hoje, new DateTime(2027, 1, 5), true), default);

        Assert.Equal(StatusObra.Paralisada, (await db.Obras.SingleAsync()).Status);
        Assert.Equal("EmCurso", dto.Situacao);
        Assert.Equal(1, dto.DiasParalisados);
        Assert.Equal("Recesso/férias coletivas", dto.MotivoDescricao);
        Assert.Equal(StatusObra.EmAndamento, dto.StatusAnterior);
        Assert.Equal("Fulano", dto.RegistradaPorNome);
    }

    [Fact]
    public async Task Paralisar_Agendada_NaoMudaStatus_ESincronizarAplicaNoDia()
    {
        var (db, obra) = await MontarAsync(StatusObra.Planejada);
        using (Relogio())
        {
            var dto = await new ParalisarObraCommandHandler(db).Handle(Recesso(obra.Id, Hoje.AddDays(3)), default);
            Assert.Equal("Agendada", dto.Situacao);
            Assert.Equal(0, dto.DiasParalisados);
            Assert.Equal(StatusObra.Planejada, (await db.Obras.SingleAsync()).Status);
        }
        using (FusoBrasilia.FixarRelogioUtc(new DateTime(2026, 12, 23, 15, 0, 0, DateTimeKind.Utc)))
        {
            await new SincronizarParalisacoesObraCommandHandler(db).Handle(new SincronizarParalisacoesObraCommand(), default);
            Assert.Equal(StatusObra.Paralisada, (await db.Obras.SingleAsync()).Status);
        }
    }

    [Fact]
    public async Task Paralisar_RecusaPeriodoAbertoExistente_EObraConcluida()
    {
        using var _ = Relogio();
        var (db, obra) = await MontarAsync();
        await new ParalisarObraCommandHandler(db).Handle(Recesso(obra.Id, Hoje), default);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new ParalisarObraCommandHandler(db).Handle(Recesso(obra.Id, Hoje.AddDays(1)), default));

        var (db2, concluida) = await MontarAsync(StatusObra.Concluida);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new ParalisarObraCommandHandler(db2).Handle(Recesso(concluida.Id, Hoje), default));
    }

    [Fact]
    public async Task Paralisar_RecusaSobreposicaoComPeriodoEncerrado()
    {
        using var _ = Relogio();
        var (db, obra) = await MontarAsync();
        db.ParalisacoesObra.Add(new ParalisacaoObra { ObraId = obra.Id, DataInicio = Hoje.AddDays(-10), DataRetorno = Hoje.AddDays(-2) });
        await db.SaveChangesAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new ParalisarObraCommandHandler(db).Handle(Recesso(obra.Id, Hoje.AddDays(-5)), default));
    }

    [Fact]
    public async Task Paralisar_ObraInexistente_KeyNotFound()
    {
        using var _ = Relogio();
        var (db, _) = await MontarAsync();
        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            new ParalisarObraCommandHandler(db).Handle(Recesso(Guid.NewGuid(), Hoje), default));
    }

    [Fact]
    public void Validator_Paralisar()
    {
        using var _ = Relogio();
        var v = new ParalisarObraCommandValidator();
        var id = Guid.NewGuid();
        Assert.False(v.Validate(new ParalisarObraCommand(id, MotivoParalisacaoObra.Outro, Hoje, null, false, null)).IsValid);
        Assert.True(v.Validate(new ParalisarObraCommand(id, MotivoParalisacaoObra.Outro, Hoje, null, false, "Greve")).IsValid);
        Assert.False(v.Validate(new ParalisarObraCommand(id, MotivoParalisacaoObra.ChuvaClima, Hoje, null, true, null)).IsValid);
        Assert.False(v.Validate(new ParalisarObraCommand(id, MotivoParalisacaoObra.ChuvaClima, Hoje, Hoje, false, null)).IsValid);
        Assert.False(v.Validate(new ParalisarObraCommand(id, MotivoParalisacaoObra.ChuvaClima, Hoje.AddDays(-91), null, false, null)).IsValid);
        Assert.False(v.Validate(new ParalisarObraCommand(id, MotivoParalisacaoObra.ChuvaClima, Hoje.AddDays(61), null, false, null)).IsValid);
        Assert.False(v.Validate(new ParalisarObraCommand(id, (MotivoParalisacaoObra)99, Hoje, null, false, null)).IsValid);
    }

    // ---------- Retomar ----------
    [Fact]
    public async Task Retomar_FechaPeriodoEVoltaStatusAnterior()
    {
        var (db, obra) = await MontarAsync(StatusObra.Planejada);
        using (Relogio())
            await new ParalisarObraCommandHandler(db).Handle(Recesso(obra.Id, Hoje.AddDays(-5)), default);

        using (Relogio())
        {
            var dto = await new RetomarObraCommandHandler(db).Handle(new RetomarObraCommand(obra.Id, null, null, "Beltrano"), default);
            Assert.Equal("Encerrada", dto.Situacao);
            Assert.Equal(Hoje, dto.DataRetorno);
            Assert.Equal(5, dto.DiasParalisados);
            Assert.Equal("Beltrano", dto.RetomadaPorNome);
            Assert.Equal(StatusObra.Planejada, (await db.Obras.SingleAsync()).Status);
        }
    }

    [Fact]
    public async Task Retomar_NoDiaDoInicio_DesativaPeriodo()
    {
        using var _ = Relogio();
        var (db, obra) = await MontarAsync();
        await new ParalisarObraCommandHandler(db).Handle(Recesso(obra.Id, Hoje), default);
        await new RetomarObraCommandHandler(db).Handle(new RetomarObraCommand(obra.Id, null, null), default);

        Assert.Empty(await db.ParalisacoesObra.ToListAsync());
        Assert.Equal(StatusObra.EmAndamento, (await db.Obras.SingleAsync()).Status);
    }

    [Fact]
    public async Task Retomar_SemPeriodoAberto_Recusa()
    {
        using var _ = Relogio();
        var (db, obra) = await MontarAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new RetomarObraCommandHandler(db).Handle(new RetomarObraCommand(obra.Id, null, null), default));
    }

    [Fact]
    public async Task Sincronizar_RetomadaAutomaticaNoRetornoPrevisto_Idempotente()
    {
        var (db, obra) = await MontarAsync();
        using (Relogio())
            await new ParalisarObraCommandHandler(db).Handle(Recesso(obra.Id, Hoje, new DateTime(2027, 1, 5), true), default);

        using (FusoBrasilia.FixarRelogioUtc(new DateTime(2027, 1, 5, 15, 0, 0, DateTimeKind.Utc)))
        {
            var handler = new SincronizarParalisacoesObraCommandHandler(db);
            Assert.True(await handler.Handle(new SincronizarParalisacoesObraCommand(), default) > 0);
            Assert.Equal(0, await handler.Handle(new SincronizarParalisacoesObraCommand(), default));

            var p = await db.ParalisacoesObra.SingleAsync();
            Assert.Equal(new DateTime(2027, 1, 5), p.DataRetorno);
            Assert.True(p.RetomadaAutomaticamente);
            Assert.Equal("Retomada automática", p.RetomadaPorNome);
            Assert.Equal(StatusObra.EmAndamento, (await db.Obras.SingleAsync()).Status);
        }
    }

    // ---------- Corrigir / excluir ----------
    [Fact]
    public async Task Atualizar_ERessincronizaStatus_ExcluirVoltaStatus()
    {
        using var _ = Relogio();
        var (db, obra) = await MontarAsync();
        var dto = await new ParalisarObraCommandHandler(db).Handle(Recesso(obra.Id, Hoje.AddDays(-3)), default);

        var corrigido = await new AtualizarParalisacaoObraCommandHandler(db).Handle(new AtualizarParalisacaoObraCommand(
            obra.Id, dto.Id, MotivoParalisacaoObra.ChuvaClima, Hoje.AddDays(-4), null, false, Hoje.AddDays(-1), null), default);
        Assert.Equal("Encerrada", corrigido.Situacao);
        Assert.Equal(3, corrigido.DiasParalisados);
        Assert.Equal(StatusObra.EmAndamento, (await db.Obras.SingleAsync()).Status);

        var outro = await new ParalisarObraCommandHandler(db).Handle(Recesso(obra.Id, Hoje), default);
        Assert.Equal(StatusObra.Paralisada, (await db.Obras.SingleAsync()).Status);
        await new ExcluirParalisacaoObraCommandHandler(db).Handle(new ExcluirParalisacaoObraCommand(obra.Id, outro.Id), default);
        Assert.Equal(StatusObra.EmAndamento, (await db.Obras.SingleAsync()).Status);
        Assert.Single(await db.ParalisacoesObra.ToListAsync());
    }

    // ---------- Formulário da obra ----------
    [Fact]
    public async Task AtualizarObra_NaoPermiteParalisarNemRetomarPeloStatus()
    {
        using var _ = Relogio();
        var (db, obra) = await MontarAsync();
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => new AtualizarObraCommandHandler(db).Handle(Comando(obra.Id, StatusObra.Paralisada), default));
        Assert.Contains("Paralisar obra", ex.Message);

        await new ParalisarObraCommandHandler(db).Handle(Recesso(obra.Id, Hoje.AddDays(-2)), default);
        await Assert.ThrowsAsync<InvalidOperationException>(() => new AtualizarObraCommandHandler(db).Handle(Comando(obra.Id, StatusObra.EmAndamento), default));
    }

    [Fact]
    public async Task AtualizarObra_ParalisadaParaConcluida_FechaPeriodo()
    {
        using var _ = Relogio();
        var (db, obra) = await MontarAsync();
        await new ParalisarObraCommandHandler(db).Handle(Recesso(obra.Id, Hoje.AddDays(-2)), default);

        await new AtualizarObraCommandHandler(db).Handle(Comando(obra.Id, StatusObra.Concluida), default);

        var p = await db.ParalisacoesObra.SingleAsync();
        Assert.Equal(Hoje, p.DataRetorno);
        Assert.Equal("Obra concluída", p.RetomadaPorNome);
        Assert.Equal(StatusObra.Concluida, (await db.Obras.SingleAsync()).Status);
    }

    [Fact]
    public void CriarObra_NaoAceitaParalisada()
    {
        var v = new CriarObraCommandValidator();
        var r = v.Validate(new CriarObraCommand("C", "N", null, StatusObra.Paralisada, null, null, null, null, null, null, Array.Empty<byte>(), "image/png"));
        Assert.Contains(r.Errors, e => e.ErrorMessage == "Cadastre a obra e depois use Paralisar obra.");
    }

    private static AtualizarObraCommand Comando(Guid id, StatusObra status) =>
        new(id, "OB-1", "Obra Teste", null, status, null, null, null, null, null, null);

    // ---------- DTO da obra ----------
    [Fact]
    public async Task ListarObras_PreencheParalisacaoAtualEPeriodos()
    {
        using var _ = Relogio();
        var (db, obra) = await MontarAsync();
        db.ParalisacoesObra.Add(new ParalisacaoObra { ObraId = obra.Id, DataInicio = Hoje.AddDays(-30), DataRetorno = Hoje.AddDays(-20) });
        await db.SaveChangesAsync();
        await new ParalisarObraCommandHandler(db).Handle(Recesso(obra.Id, Hoje), default);

        var dto = (await new ListarObrasQueryHandler(db).Handle(new ListarObrasQuery(), default)).Single();
        Assert.NotNull(dto.ParalisacaoAtual);
        Assert.Equal("EmCurso", dto.ParalisacaoAtual!.Situacao);
        Assert.Equal(2, dto.PeriodosParalisacao.Count);

        var porId = await new ObterObraPorIdQueryHandler(db).Handle(new ObterObraPorIdQuery(obra.Id), default);
        Assert.Equal(2, porId!.PeriodosParalisacao.Count);
    }

    // ---------- Consumidores ----------
    [Fact]
    public async Task EnviosAutomaticos_ObraParalisadaContaComoPausada()
    {
        using var _ = Relogio();
        var (db, obra) = await MontarAsync();
        await new ParalisarObraCommandHandler(db).Handle(Recesso(obra.Id, Hoje), default);
        var pausadas = await DestinatariosEnvio.ObrasPausadasAsync(db, TipoRelatorio.ListaPresencaDds, Hoje, default);
        Assert.Contains(obra.Id, pausadas);
    }

    [Fact]
    public async Task MotorDeAlertas_IgnoraObraParalisada_ExcetoAcidente()
    {
        using var _ = Relogio();
        var (db, obra) = await MontarAsync();
        await new ParalisarObraCommandHandler(db).Handle(Recesso(obra.Id, Hoje), default);

        AlertaOrigemItem Item(string tipo) => new()
        {
            EntidadeOrigemTipo = tipo, EntidadeOrigemId = Guid.NewGuid(), DataVencimento = Hoje.AddDays(-1),
            TipoAlertaVencendo = TipoAlerta.AsoVencendo, Titulo = tipo, ObraId = obra.Id,
        };
        var aso = new AlertaOrigemProviderFalso { Modulo = TipoModuloAlerta.Aso, Itens = new() { Item("Aso") } };
        var acidente = new AlertaOrigemProviderFalso { Modulo = TipoModuloAlerta.Acidente, Itens = new() { Item("Acidente") } };
        var engine = new AlertaEngineService(db, new List<IAlertaOrigemProvider> { aso, acidente },
            new FilaNotificacaoTeamsFalsa(), new FilaCalendarioTeamsFalsa());

        await engine.ProcessarAsync();

        var alertas = await db.Alertas.ToListAsync();
        Assert.Single(alertas);
        Assert.Equal("Acidente", alertas[0].EntidadeOrigemTipo);
    }
}
