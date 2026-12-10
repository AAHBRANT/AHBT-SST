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

    private sealed class WhatsAppTeste : AAHBRANT.SST.Application.Common.Interfaces.IWhatsAppService
    {
        public bool Configurado => true;
        public List<AAHBRANT.SST.Application.Common.Interfaces.MensagemModeloWhatsApp> Mensagens { get; } = new();
        public Task<string> EnviarMidiaAsync(byte[] a, string t, string n, CancellationToken ct = default) => Task.FromResult("m");
        public Task<string> EnviarModeloAsync(AAHBRANT.SST.Application.Common.Interfaces.MensagemModeloWhatsApp m, CancellationToken ct = default)
        { Mensagens.Add(m); return Task.FromResult("w"); }
    }
    private sealed class ImagemNula : AAHBRANT.SST.Application.Relatorios.Auditoria.IImagemAuditoriaAssinaturasService
    {
        public byte[] Gerar(AAHBRANT.SST.Application.Relatorios.Auditoria.AuditoriaAssinaturasDados d) => new byte[] { 1 };
    }
    private static EnviarTesteEnvioAgendadoCommandHandler Teste(AAHBRANT.SST.Infrastructure.Persistencia.SstDbContext db, WhatsAppTeste wa) =>
        new(db, wa, new ImagemNula(), Microsoft.Extensions.Options.Options.Create(new AAHBRANT.SST.Application.Relatorios.Auditoria.AuditoriaAssinaturasOpcoes()));

    [Fact]
    public async Task Enviar_teste_manda_a_ultima_lista_so_para_a_pessoa_e_nao_entra_no_historico()
    {
        var db = DbContextFactory.Criar();
        var obra = new Obra { Nome = "Ponte Rio Cuiá", Codigo = "P" };
        db.Obras.Add(obra);
        var rafa = EquipeDeTeste.Usuario(db, null, "Rafaela", null, "+5583911115069");
        db.RelatoriosGerados.Add(new RelatorioGerado
        {
            Tipo = TipoRelatorio.ListaPresencaDds, ObraId = obra.Id, ChaveUnica = "dds:1", Titulo = "Presença do DDS", Resumo = "28 de 30",
            Imagem = new byte[] { 1 }, Pdf = new byte[] { 2 }, PdfNome = "lista.pdf", GeradoEm = new DateTime(2026, 12, 10, 11, 3, 0),
            PeriodoInicio = new DateTime(2026, 12, 9),
        });
        await db.SaveChangesAsync();
        var wa = new WhatsAppTeste();

        var msg = await Teste(db, wa).Handle(new(TipoRelatorio.ListaPresencaDds, rafa.Id), default);

        Assert.Contains("Rafaela (****5069)", msg);
        Assert.Equal(2, wa.Mensagens.Count);
        Assert.All(wa.Mensagens, m => Assert.Equal("+5583911115069", m.Destino));
        Assert.Equal(new[] { "Ponte Rio Cuiá", "09/12/2026", "28 de 30" }, wa.Mensagens[0].ParametrosCorpo);
        Assert.Empty(await db.RelatorioEnvios.ToListAsync());
    }

    [Fact]
    public async Task Enviar_teste_recusa_sem_autorizacao_e_envio_por_email()
    {
        var db = DbContextFactory.Criar();
        var sem = EquipeDeTeste.Usuario(db, null, "Sem Aut", null, "+5583911110001", autorizado: false);
        await db.SaveChangesAsync();
        var wa = new WhatsAppTeste();

        await Assert.ThrowsAsync<InvalidOperationException>(() => Teste(db, wa).Handle(new(TipoRelatorio.ListaPresencaDds, sem.Id), default));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Teste(db, wa).Handle(new(TipoRelatorio.AvisoDocumentosVencidos, sem.Id), default));
        Assert.Empty(wa.Mensagens);
    }
}
