using AAHBRANT.SST.Application.Relatorios;
using AAHBRANT.SST.Application.Tests.TestSupport;
using AAHBRANT.SST.Domain.Entidades;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.Tests.Relatorios;

// Envios agendados (10/12/2026): liga/desliga e pausa pela tela, sem configuração no Azure.
public class EnviosAgendadosTests
{
    private static readonly DateTime Hoje = new(2026, 12, 22);

    [Fact]
    public async Task Sem_configuracao_lista_e_aviso_ligados_e_assinaturas_desligado()
    {
        var db = DbContextFactory.Criar();
        Assert.True(await EnviosAgendados.LiberadoHojeAsync(db, TipoRelatorio.ListaPresencaDds, Hoje, default));
        Assert.True(await EnviosAgendados.LiberadoHojeAsync(db, TipoRelatorio.AvisoDocumentosVencidos, Hoje, default));
        Assert.False(await EnviosAgendados.LiberadoHojeAsync(db, TipoRelatorio.AuditoriaAssinaturas, Hoje, default));

        var lista = await new ListarEnviosAgendadosQueryHandler(db).Handle(new(Hoje), default);
        Assert.Equal(3, lista.Count);
        Assert.False(lista.Single(e => e.Tipo == TipoRelatorio.AuditoriaAssinaturas).Ligado);
    }

    [Fact]
    public async Task Pausar_todos_vale_ate_o_ultimo_dia_inclusive_e_guarda_quem_alterou()
    {
        var db = DbContextFactory.Criar();
        await new PausarTodosEnviosCommandHandler(db).Handle(
            new PausarTodosEnviosCommand(new DateTime(2026, 12, 22), new DateTime(2027, 1, 4), "Wellington"), default);

        Assert.False(await EnviosAgendados.LiberadoHojeAsync(db, TipoRelatorio.ListaPresencaDds, new DateTime(2027, 1, 4), default));
        Assert.True(await EnviosAgendados.LiberadoHojeAsync(db, TipoRelatorio.ListaPresencaDds, new DateTime(2027, 1, 5), default));
        Assert.True(await EnviosAgendados.LiberadoHojeAsync(db, TipoRelatorio.ListaPresencaDds, new DateTime(2026, 12, 21), default));

        var configs = await db.ConfiguracoesEnvioAgendado.ToListAsync();
        Assert.Equal(3, configs.Count);
        Assert.All(configs, c => Assert.Equal("Wellington", c.AlteradoPorNome));
        // Pausar não liga quem estava desligado.
        Assert.False(configs.Single(c => c.Tipo == TipoRelatorio.AuditoriaAssinaturas).Ligado);
    }

    [Fact]
    public async Task Desligar_e_tirar_pausa()
    {
        var db = DbContextFactory.Criar();
        var h = new SalvarEnvioAgendadoCommandHandler(db);
        await h.Handle(new(TipoRelatorio.AvisoDocumentosVencidos, false, null, null, null), default);
        Assert.False(await EnviosAgendados.LiberadoHojeAsync(db, TipoRelatorio.AvisoDocumentosVencidos, Hoje, default));

        await h.Handle(new(TipoRelatorio.AvisoDocumentosVencidos, true, Hoje, Hoje.AddDays(3), null), default);
        Assert.False(await EnviosAgendados.LiberadoHojeAsync(db, TipoRelatorio.AvisoDocumentosVencidos, Hoje, default));

        await h.Handle(new(TipoRelatorio.AvisoDocumentosVencidos, true, null, null, null), default);
        Assert.True(await EnviosAgendados.LiberadoHojeAsync(db, TipoRelatorio.AvisoDocumentosVencidos, Hoje, default));
        Assert.Equal("Administração", (await db.ConfiguracoesEnvioAgendado.SingleAsync()).AlteradoPorNome);
    }

    [Fact]
    public async Task Fim_antes_do_inicio_e_tipo_nao_agendado_sao_recusados()
    {
        var db = DbContextFactory.Criar();
        var h = new SalvarEnvioAgendadoCommandHandler(db);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            h.Handle(new(TipoRelatorio.ListaPresencaDds, true, Hoje, Hoje.AddDays(-1), null), default));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            h.Handle(new(TipoRelatorio.BoletimSemanal, true, null, null, null), default));
    }

    [Fact]
    public async Task Lista_de_presenca_desligada_nao_roda()
    {
        var db = DbContextFactory.Criar();
        await new SalvarEnvioAgendadoCommandHandler(db).Handle(new(TipoRelatorio.ListaPresencaDds, false, null, null, null), default);
        var handler = new ExecutarRelatoriosAgendadosCommandHandler(db, null!,
            Microsoft.Extensions.Options.Options.Create(new ConfrontoPontoOpcoes()), null!,
            Microsoft.Extensions.Logging.Abstractions.NullLogger<ExecutarRelatoriosAgendadosCommandHandler>.Instance);

        Assert.Equal(0, await handler.Handle(new ExecutarRelatoriosAgendadosCommand(new DateTime(2026, 12, 22, 9, 0, 0)), default));
        Assert.Empty(await db.ExecucoesRelatorioAgendado.ToListAsync());
    }
}
