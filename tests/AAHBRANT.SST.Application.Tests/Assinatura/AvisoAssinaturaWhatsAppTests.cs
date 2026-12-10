using AAHBRANT.SST.Application.Assinatura;
using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Application.Tests.TestSupport;
using AAHBRANT.SST.Domain.Entidades;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace AAHBRANT.SST.Application.Tests.Assinatura;

// Aviso de documento para assinar: só Técnico e Engenheiro de segurança da obra (perfil de usuário), com WhatsApp e
// autorização LGPD no perfil. Cada envio vira uma linha da trilha de assinatura.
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
    public async Task Avisa_so_tecnico_e_engenheiro_de_seguranca_pelo_perfil_e_grava_a_trilha()
    {
        var db = DbContextFactory.Criar();
        var obra = Guid.NewGuid();
        var insp = Guid.NewGuid();
        EquipeDeTeste.Usuario(db, obra, "Ana Tecnica", EquipeDeTeste.FuncaoTecnico, "+5583911110001");
        EquipeDeTeste.Usuario(db, null, "Beto EngSeg", EquipeDeTeste.FuncaoEngenheiro, "+5583911110002"); // global
        EquipeDeTeste.Usuario(db, obra, "Gil Gestor", null, "+5583911110007");                          // administrativo
        EquipeDeTeste.Usuario(db, obra, "Sem Autorizacao", EquipeDeTeste.FuncaoTecnico, "+5583911110004", autorizado: false);
        EquipeDeTeste.Usuario(db, obra, "Sem Numero", EquipeDeTeste.FuncaoTecnico);
        EquipeDeTeste.Usuario(db, Guid.NewGuid(), "Outra Obra", EquipeDeTeste.FuncaoTecnico, "+5583911110006");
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
        EquipeDeTeste.Usuario(db, obra, "Ana", EquipeDeTeste.FuncaoTecnico, "+5583911110001");
        EquipeDeTeste.Usuario(db, obra, "Beto", EquipeDeTeste.FuncaoEngenheiro, "+5583911110002");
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
}
