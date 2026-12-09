using AAHBRANT.SST.Application.Assinatura;
using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Application.Tests.TestSupport;
using AAHBRANT.SST.Domain.Entidades;
using Microsoft.Extensions.Logging.Abstractions;

namespace AAHBRANT.SST.Application.Tests.Assinatura;

// Aviso de documento para assinar: só Gestor e Engenheiro da obra, com WhatsApp, consentimento e canal WhatsApp/Ambos.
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
            return Task.FromResult("wamid");
        }
    }

    private static ContatoObra C(Guid obra, string nome, string num, PapelContatoObra papel, bool consent = true,
        CanalPreferidoContato canal = CanalPreferidoContato.Ambos) => new()
    {
        ObraId = obra, Nome = nome, WhatsApp = num, Papel = papel, CanalPreferido = canal,
        ConsentimentoWhatsAppEm = consent ? DateTime.UtcNow : null,
    };

    [Fact]
    public async Task Avisa_so_gestor_e_engenheiro_com_consentimento()
    {
        var db = DbContextFactory.Criar();
        var obra = Guid.NewGuid();
        db.ContatosObra.AddRange(
            C(obra, "Ana Gestora", "+5583911110001", PapelContatoObra.Gestor),
            C(obra, "Beto Eng", "+5583911110002", PapelContatoObra.Engenheiro),
            C(obra, "Caio Enc", "+5583911110003", PapelContatoObra.Encarregado),
            C(obra, "Sem Consent", "+5583911110004", PapelContatoObra.Engenheiro, consent: false),
            C(obra, "So Email", "+5583911110005", PapelContatoObra.Gestor, canal: CanalPreferidoContato.Email),
            C(Guid.NewGuid(), "Outra", "+5583911110006", PapelContatoObra.Gestor));
        await db.SaveChangesAsync();
        var wa = new WhatsAppSimulado();

        var n = await AvisoAssinaturaWhatsApp.AvisarAsync(db, wa, NullLogger.Instance, obra, "Inspeção – Obra Sul", "inspecoes/1", default);

        Assert.Equal(2, n);
        Assert.All(wa.Mensagens, m => Assert.Equal("documento_para_assinar", m.Modelo));
        Assert.Contains(wa.Mensagens, m => m.ParametrosCorpo[0] == "Ana" && m.ParametrosCorpo[1] == "Inspeção – Obra Sul");
        Assert.All(wa.Mensagens, m => Assert.Equal("inspecoes/1", m.ParametroBotaoUrl));
    }

    [Fact]
    public async Task Falha_de_um_contato_nao_impede_os_outros_e_sem_configuracao_nao_envia()
    {
        var db = DbContextFactory.Criar();
        var obra = Guid.NewGuid();
        db.ContatosObra.AddRange(C(obra, "Ana", "+5583911110001", PapelContatoObra.Gestor),
            C(obra, "Beto", "+5583911110002", PapelContatoObra.Engenheiro));
        await db.SaveChangesAsync();

        var wa = new WhatsAppSimulado { FalharPara = "+5583911110001" };
        Assert.Equal(1, await AvisoAssinaturaWhatsApp.AvisarAsync(db, wa, NullLogger.Instance, obra, "Doc", "x", default));

        var off = new WhatsAppSimulado { Configurado = false };
        Assert.Equal(0, await AvisoAssinaturaWhatsApp.AvisarAsync(db, off, NullLogger.Instance, obra, "Doc", "x", default));
        Assert.Empty(off.Mensagens);
    }
}
