using AAHBRANT.SST.Application.Common;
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
        Assert.Equal(4, lista.Count);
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
        Assert.Equal(4, configs.Count);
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

    [Fact]
    public async Task Quem_recebe_por_obra_sugerir_copiar_e_remover()
    {
        var db = DbContextFactory.Criar();
        var obra = new Obra { Nome = "Ponte Rio Cuiá", Codigo = "P" };
        db.Obras.Add(obra);
        var gabriel = EquipeDeTeste.Usuario(db, obra.Id, "Gabriel", null, "+5583911118211");
        var joao = EquipeDeTeste.Usuario(db, null, "João", null, null);
        await db.SaveChangesAsync();

        await new AdicionarDestinatarioEnvioCommandHandler(db).Handle(new(TipoRelatorio.ListaPresencaDds, gabriel.Id, obra.Id), default);
        await new AdicionarDestinatarioEnvioCommandHandler(db).Handle(new(TipoRelatorio.ListaPresencaDds, joao.Id, null), default);
        Assert.Equal(2, await new CopiarDestinatariosEnvioCommandHandler(db).Handle(new(TipoRelatorio.AuditoriaAssinaturas, TipoRelatorio.ListaPresencaDds), default));

        var lista = await new ListarEnviosAgendadosQueryHandler(db).Handle(new(Hoje.AddHours(9)), default);
        var auditoria = lista.Single(e => e.Tipo == TipoRelatorio.AuditoriaAssinaturas);
        Assert.Equal("Todas as obras", auditoria.Obras[0].Obra);
        Assert.Equal("João", Assert.Single(auditoria.Obras[0].Pessoas).Nome);
        var cuia = auditoria.Obras.Single(o => o.ObraId == obra.Id);
        var p = Assert.Single(cuia.Pessoas);
        Assert.True(p.WhatsAppOk);
        Assert.Equal("8211", p.TelefoneFinal);

        // Remover só tira deste envio; a lista de presença continua.
        await new RemoverDestinatarioEnvioCommandHandler(db).Handle(new(TipoRelatorio.AuditoriaAssinaturas, gabriel.Id, obra.Id), default);
        Assert.Equal(new[] { joao.Id }, await DestinatariosEnvio.DaObraAsync(db, TipoRelatorio.AuditoriaAssinaturas, obra.Id, default));
        Assert.Equal(2, (await DestinatariosEnvio.DaObraAsync(db, TipoRelatorio.ListaPresencaDds, obra.Id, default)).Count);
    }

    [Fact]
    public async Task Pausa_por_obra_vale_para_um_envio_ou_todos_e_sai_ao_tirar()
    {
        var db = DbContextFactory.Criar();
        var obra = new Obra { Nome = "Delamari", Codigo = "D" };
        db.Obras.Add(obra);
        await db.SaveChangesAsync();
        var hoje = FusoBrasilia.Agora().Date;

        await new PausarObraEnvioCommandHandler(db).Handle(new(TipoRelatorio.ListaPresencaDds, obra.Id, hoje.AddDays(3), false, "Wellington"), default);
        Assert.True(await DestinatariosEnvio.ObraPausadaAsync(db, TipoRelatorio.ListaPresencaDds, obra.Id, hoje, default));
        Assert.False(await DestinatariosEnvio.ObraPausadaAsync(db, TipoRelatorio.AvisoDocumentosVencidos, obra.Id, hoje, default));
        Assert.False(await DestinatariosEnvio.ObraPausadaAsync(db, TipoRelatorio.ListaPresencaDds, obra.Id, hoje.AddDays(4), default));

        await new PausarObraEnvioCommandHandler(db).Handle(new(TipoRelatorio.ListaPresencaDds, obra.Id, hoje.AddDays(3), true, null), default);
        Assert.True(await DestinatariosEnvio.ObraPausadaAsync(db, TipoRelatorio.DocumentoParaAssinar, obra.Id, hoje, default));

        await new TirarPausaObraEnvioCommandHandler(db).Handle(new(TipoRelatorio.ListaPresencaDds, obra.Id, true), default);
        Assert.False(await DestinatariosEnvio.ObraPausadaAsync(db, TipoRelatorio.ListaPresencaDds, obra.Id, hoje, default));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new PausarObraEnvioCommandHandler(db).Handle(new(TipoRelatorio.ListaPresencaDds, obra.Id, hoje.AddDays(-1), false, null), default));
    }

    [Fact]
    public async Task Hora_dias_canais_e_proximo_envio()
    {
        var db = DbContextFactory.Criar();
        var h = new SalvarEnvioAgendadoCommandHandler(db);
        // Itens vencidos: todo dia às 07:30, só sininho.
        await h.Handle(new(TipoRelatorio.AvisoDocumentosVencidos, true, null, null, null, "07:30", EnviosAgendados.TodoDia, CanaisEnvio.Sininho), default);
        var regra = await EnviosAgendados.ObterRegraAsync(db, TipoRelatorio.AvisoDocumentosVencidos, default);
        Assert.Equal(new TimeSpan(7, 30, 0), regra.Horario);
        Assert.True(regra.Canal(CanaisEnvio.Sininho));
        Assert.False(regra.Canal(CanaisEnvio.Email));
        // Sábado 26/12/2026 às 07:00: sai hoje às 07:30 (antes era só de segunda a sexta).
        Assert.Equal(new DateTime(2026, 12, 26, 7, 30, 0), regra.Proximo(new DateTime(2026, 12, 26, 7, 0, 0), false));
        Assert.False(regra.HoraDeRodar(new DateTime(2026, 12, 26, 7, 29, 0)));
        Assert.True(regra.HoraDeRodar(new DateTime(2026, 12, 26, 7, 30, 0)));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            h.Handle(new(TipoRelatorio.AvisoDocumentosVencidos, true, null, null, null, "25:00"), default));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            h.Handle(new(TipoRelatorio.AvisoDocumentosVencidos, true, null, null, null, null, 0), default));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            h.Handle(new(TipoRelatorio.AvisoDocumentosVencidos, true, null, null, null, null, null, CanaisEnvio.WhatsApp), default));
    }

    [Fact]
    public async Task Webhook_marca_lido_e_falha_avisa_o_administrador()
    {
        var db = DbContextFactory.Criar();
        var rel = new RelatorioGerado { Tipo = TipoRelatorio.ListaPresencaDds, ChaveUnica = "dds:9", Titulo = "Presença do DDS", Resumo = "x", Imagem = new byte[] { 1 }, GeradoEm = DateTime.UtcNow };
        db.RelatoriosGerados.Add(rel);
        db.RelatorioEnvios.Add(new RelatorioEnvio { RelatorioGeradoId = rel.Id, Canal = CanalEnvioRelatorio.WhatsApp, UsuarioId = Guid.NewGuid(), Sucesso = true, MensagemId = "wamid.1" });
        db.RelatorioEnvios.Add(new RelatorioEnvio { RelatorioGeradoId = rel.Id, Canal = CanalEnvioRelatorio.WhatsApp, UsuarioId = Guid.NewGuid(), Sucesso = true, MensagemId = "wamid.2" });
        await db.SaveChangesAsync();
        var aviso = new AvisoFalhaFalso();

        await new AAHBRANT.SST.Application.Assinatura.AtualizarStatusWhatsAppCommandHandler(db, aviso).Handle(new(new[]
        {
            new AAHBRANT.SST.Application.Assinatura.StatusWhatsAppRecebido("wamid.1", "read", null, null),
            new AAHBRANT.SST.Application.Assinatura.StatusWhatsAppRecebido("wamid.2", "failed", null, "131026"),
        }), default);

        var envios = await db.RelatorioEnvios.ToListAsync();
        Assert.NotNull(envios.Single(e => e.MensagemId == "wamid.1").LidoEm);
        Assert.NotNull(envios.Single(e => e.MensagemId == "wamid.2").FalhouEm);
        var (tipo, falhas) = Assert.Single(aviso.Avisos);
        Assert.Equal(TipoRelatorio.ListaPresencaDds, tipo);
        Assert.Contains("131026", Assert.Single(falhas));
    }

    private sealed class AvisoFalhaFalso : IAvisoFalhaEnvio
    {
        public List<(TipoRelatorio, IReadOnlyList<string>)> Avisos { get; } = new();
        public Task AvisarAsync(TipoRelatorio tipo, IReadOnlyList<string> falhas, CancellationToken ct = default)
        { Avisos.Add((tipo, falhas)); return Task.CompletedTask; }
    }
}
