using AAHBRANT.SST.Application.Common;
using AAHBRANT.SST.Application.Assinatura;
using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Application.Tests.TestSupport;
using AAHBRANT.SST.Domain.Entidades;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace AAHBRANT.SST.Application.Tests.Assinatura;

// Aviso de documento para assinar: quem está em Envios automáticos › Documento para assinar (pessoas da obra e de
// "Todas as obras"), com WhatsApp e autorização LGPD no perfil. Cada envio vira uma linha da trilha de assinatura.
public class AvisoAssinaturaWhatsAppTests
{
    private sealed class WhatsAppSimulado : IWhatsAppService
    {
        public bool Configurado { get; set; } = true;
        public List<MensagemModeloWhatsApp> Mensagens { get; } = new();
        public string? FalharPara { get; set; }
        public Task<string> EnviarMidiaAsync(byte[] a, string t, string n, CancellationToken ct = default) => Task.FromResult("m");
        public Task<string> EnviarModeloAsync(MensagemModeloWhatsApp m, CancellationToken ct = default)
        {
            if (m.Destino == FalharPara) throw new InvalidOperationException("falhou");
            Mensagens.Add(m);
            return Task.FromResult("wamid." + Mensagens.Count);
        }
    }

    [Fact]
    public async Task Avisa_quem_esta_na_tabela_da_obra_e_de_todas_as_obras_e_grava_a_trilha()
    {
        var db = DbContextFactory.Criar();
        var obra = Guid.NewGuid();
        var outra = Guid.NewGuid();
        var insp = Guid.NewGuid();
        var ana = EquipeDeTeste.Usuario(db, obra, "Ana Tecnica", EquipeDeTeste.FuncaoTecnico, "+5583911110001");
        var beto = EquipeDeTeste.Usuario(db, null, "Beto EngSeg", EquipeDeTeste.FuncaoEngenheiro, "+5583911110002"); // global
        EquipeDeTeste.Usuario(db, obra, "Gil Gestor", null, "+5583911110007");                                     // fora da tabela
        var semAut = EquipeDeTeste.Usuario(db, obra, "Sem Autorizacao", EquipeDeTeste.FuncaoTecnico, "+5583911110004", autorizado: false);
        var semNum = EquipeDeTeste.Usuario(db, obra, "Sem Numero", EquipeDeTeste.FuncaoTecnico);
        var deOutra = EquipeDeTeste.Usuario(db, outra, "Outra Obra", EquipeDeTeste.FuncaoTecnico, "+5583911110006");
        await db.SaveChangesAsync();
        foreach (var (u, o) in new[] { (ana, (Guid?)obra), (beto, null), (semAut, obra), (semNum, obra), (deOutra, outra) })
            await AAHBRANT.SST.Application.Relatorios.DestinatariosEnvio.AdicionarAsync(db, TipoRelatorio.DocumentoParaAssinar, u.Id, o, default);
        await db.SaveChangesAsync();
        var wa = new WhatsAppSimulado();

        var n = await AvisoAssinaturaWhatsApp.AvisarAsync(db, wa, NullLogger.Instance, obra, "Inspecao", insp,
            "Inspeção – Obra Sul", "inspecoes/1", default);

        Assert.Equal(2, n);
        Assert.All(wa.Mensagens, m => Assert.Equal("documento_para_assinar", m.Modelo));
        Assert.Contains(wa.Mensagens, m => m.ParametrosCorpo[0] == "Ana" && m.ParametrosCorpo[1] == "Inspeção – Obra Sul");
        Assert.All(wa.Mensagens, m => Assert.Matches("^inspecoes/1\\?wa=[0-9a-f]{24}$", m.ParametroBotaoUrl!));

        var trilha = await db.RastreiosEnvioWhatsApp.IgnoreQueryFilters().ToListAsync();
        Assert.Equal(2, trilha.Count);
        Assert.All(trilha, r => { Assert.Equal(insp, r.EntidadeId); Assert.NotNull(r.UsuarioId); });
        Assert.Contains(trilha, r => r.DestinatarioNome == "Ana Tecnica" && r.TelefoneFinal == "0001" && r.MensagemId != null);
        Assert.Contains(trilha, r => r.DestinatarioPapel == "Engenheiro de segurança");
    }

    [Fact]
    public async Task Falha_de_um_envio_fica_na_trilha_e_sem_configuracao_nao_envia()
    {
        var db = DbContextFactory.Criar();
        var obra = Guid.NewGuid();
        var ana = EquipeDeTeste.Usuario(db, obra, "Ana", EquipeDeTeste.FuncaoTecnico, "+5583911110001");
        var beto = EquipeDeTeste.Usuario(db, obra, "Beto", EquipeDeTeste.FuncaoEngenheiro, "+5583911110002");
        await db.SaveChangesAsync();
        foreach (var u in new[] { ana, beto })
            await AAHBRANT.SST.Application.Relatorios.DestinatariosEnvio.AdicionarAsync(db, TipoRelatorio.DocumentoParaAssinar, u.Id, obra, default);
        await db.SaveChangesAsync();

        var wa = new WhatsAppSimulado { FalharPara = "+5583911110001" };
        Assert.Equal(1, await AvisoAssinaturaWhatsApp.AvisarAsync(db, wa, NullLogger.Instance, obra, "Inspecao", Guid.NewGuid(), "Doc", "x", default));
        var falha = await db.RastreiosEnvioWhatsApp.IgnoreQueryFilters().SingleAsync(r => r.DestinatarioNome == "Ana");
        Assert.NotNull(falha.FalhouEm);
        Assert.Equal("falhou", falha.Erro);

        var off = new WhatsAppSimulado { Configurado = false };
        Assert.Equal(0, await AvisoAssinaturaWhatsApp.AvisarAsync(db, off, NullLogger.Instance, obra, "Inspecao", Guid.NewGuid(), "Doc", "x", default));
        Assert.Empty(off.Mensagens);
    }

    [Fact]
    public async Task Status_da_meta_e_clique_preenchem_a_trilha_sem_voltar_etapa()
    {
        var db = DbContextFactory.Criar();
        var r = new RastreioEnvioWhatsApp
        {
            EntidadeTipo = "Inspecao", EntidadeId = Guid.NewGuid(), Documento = "Doc", CaminhoBotao = "x",
            DestinatarioNome = "Ana", TelefoneFinal = "0001", MensagemId = "wamid.1", Token = "abcdef0123456789abcdef01",
            EnviadoEm = DateTime.UtcNow,
        };
        db.RastreiosEnvioWhatsApp.Add(r);
        await db.SaveChangesAsync();

        var lido = new DateTime(2026, 12, 9, 12, 0, 0, DateTimeKind.Utc);
        await new AtualizarStatusWhatsAppCommandHandler(db).Handle(new AtualizarStatusWhatsAppCommand(new[]
        {
            new StatusWhatsAppRecebido("wamid.1", "read", lido, null),
            new StatusWhatsAppRecebido("wamid.1", "delivered", lido.AddMinutes(5), null),
            new StatusWhatsAppRecebido("outro", "read", lido, null),
        }), default);
        Assert.Equal(lido, r.LidoEm);
        Assert.Equal(lido, r.EntregueEm);

        Assert.True(await new RegistrarCliqueWhatsAppCommandHandler(db).Handle(new RegistrarCliqueWhatsAppCommand("ABCDEF0123456789abcdef01"), default));
        Assert.NotNull(r.AbriuLinkEm);
        Assert.False(await new RegistrarCliqueWhatsAppCommandHandler(db).Handle(new RegistrarCliqueWhatsAppCommand("nao-existe-123"), default));
    }

    [Fact]
    public void Situacao_segue_a_ordem_da_trilha()
    {
        var t0 = DateTime.UtcNow;
        Assert.Equal("enviado", ObterTrilhaAssinaturaQueryHandler.Situacao(new(t0, null, null, null, null, null, null), false));
        Assert.Equal("entregue", ObterTrilhaAssinaturaQueryHandler.Situacao(new(t0, t0, null, null, null, null, null), false));
        Assert.Equal("abriu", ObterTrilhaAssinaturaQueryHandler.Situacao(new(t0, t0, t0, null, null, t0, null), false));
        Assert.Equal("falhou", ObterTrilhaAssinaturaQueryHandler.Situacao(new(t0, null, null, t0, "x", null, null), false));
        Assert.Equal("documento_assinado", ObterTrilhaAssinaturaQueryHandler.Situacao(new(t0, t0, null, null, null, null, null), true));
        Assert.Equal("assinado", ObterTrilhaAssinaturaQueryHandler.Situacao(new(t0, t0, t0, null, null, t0, t0), false));
    }

    [Fact]
    public async Task Desligado_disparo_desligado_ou_obra_em_pausa_nao_envia()
    {
        var db = DbContextFactory.Criar();
        var obra = Guid.NewGuid();
        var ana = EquipeDeTeste.Usuario(db, obra, "Ana", EquipeDeTeste.FuncaoTecnico, "+5583911110001");
        await db.SaveChangesAsync();
        await AAHBRANT.SST.Application.Relatorios.DestinatariosEnvio.AdicionarAsync(db, TipoRelatorio.DocumentoParaAssinar, ana.Id, obra, default);
        var config = new ConfiguracaoEnvioAgendado { Tipo = TipoRelatorio.DocumentoParaAssinar, Opcoes = AAHBRANT.SST.Application.Relatorios.OpcoesDocumento.Ocorrencia };
        db.ConfiguracoesEnvioAgendado.Add(config);
        await db.SaveChangesAsync();
        var wa = new WhatsAppSimulado();

        // Inspeção desligada: o automático não sai; ocorrência (no clique) sai.
        Assert.Equal(0, await AvisoAssinaturaWhatsApp.AvisarAsync(db, wa, NullLogger.Instance, obra, "Inspecao", Guid.NewGuid(), "Doc", "x", default));
        Assert.Equal(1, await AvisoAssinaturaWhatsApp.AvisarAsync(db, wa, NullLogger.Instance, obra, "Acidente", Guid.NewGuid(), "Doc", "x", default,
            ana.Id, AAHBRANT.SST.Application.Relatorios.OpcoesDocumento.Ocorrencia));

        // Obra em pausa: nada sai e o clique explica o motivo.
        var hoje = AAHBRANT.SST.Application.Common.FusoBrasilia.Agora().Date;
        db.PausasEnvioObra.Add(new PausaEnvioObra { Tipo = TipoRelatorio.DocumentoParaAssinar, ObraId = obra, PausadoDe = hoje, PausadoAte = hoje.AddDays(2) });
        await db.SaveChangesAsync();
        Assert.Contains("pausa", await AvisoAssinaturaWhatsApp.BloqueioAsync(db, obra, AAHBRANT.SST.Application.Relatorios.OpcoesDocumento.Ocorrencia, default));

        // Desligado de vez.
        config.Ligado = false;
        await db.SaveChangesAsync();
        Assert.Contains("desligado", await AvisoAssinaturaWhatsApp.BloqueioAsync(db, Guid.NewGuid(), AAHBRANT.SST.Application.Relatorios.OpcoesDocumento.Ocorrencia, default));
        Assert.Single(wa.Mensagens);
    }
}
