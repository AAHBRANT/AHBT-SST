using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Application.Relatorios;
using AAHBRANT.SST.Application.Tests.TestSupport;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Domain.Enums;
using AAHBRANT.SST.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace AAHBRANT.SST.Application.Tests.Relatorios;

// Relatórios no WhatsApp (canal principal): mesma imagem e mesma legenda do Telegram, só para os destinatários do
// relatório com WhatsApp e autorização LGPD no perfil de usuário.
public class PublicadorRelatorioWhatsAppTests
{
    private sealed class WhatsAppSimulado : IWhatsAppService
    {
        public bool Configurado { get; set; } = true;
        public List<string> Midias { get; } = new();
        public List<MensagemModeloWhatsApp> Mensagens { get; } = new();
        public string? FalharPara { get; set; }

        public Task<string> EnviarMidiaAsync(byte[] arquivo, string tipoConteudo, string nomeArquivo, CancellationToken ct = default)
        {
            Midias.Add(tipoConteudo);
            return Task.FromResult($"midia-{Midias.Count}");
        }

        public Task<string> EnviarModeloAsync(MensagemModeloWhatsApp mensagem, CancellationToken ct = default)
        {
            if (mensagem.Destino == FalharPara) throw new InvalidOperationException("WhatsApp recusou (400) 131026");
            Mensagens.Add(mensagem);
            return Task.FromResult("wamid.1");
        }
    }

    private const string Legenda = "Presença do DDS, Obra Sul, ter 07/10: 28 de 30 presentes, 2 ausentes. Ponto x DDS: 1 bateu ponto sem DDS.";

    private static NovoRelatorio Novo(Guid obraId, TipoRelatorio tipo = TipoRelatorio.ListaPresencaDds) =>
        new(tipo, obraId, $"dds:{Guid.NewGuid()}", "Presença do DDS · Obra Sul · 07/10", Legenda,
            new byte[] { 1 }, new byte[] { 2 }, "Lista.pdf", Guid.NewGuid(), new DateTime(2026, 10, 7), new DateTime(2026, 10, 7));

    private static async Task<(SstDbContext Db, Obra Obra)> Preparar()
    {
        var db = DbContextFactory.Criar();
        var obra = new Obra { Nome = "Obra Sul", Codigo = "S" };
        db.Obras.Add(obra);
        var ok = EquipeDeTeste.Usuario(db, obra.Id, "Admin Ok", null, "+5583991734606");
        var semAut = EquipeDeTeste.Usuario(db, obra.Id, "Sem autorização", null, "+5583900000001", autorizado: false);
        var semNumero = EquipeDeTeste.Usuario(db, obra.Id, "Sem número");
        EquipeDeTeste.Usuario(db, obra.Id, "Não é destinatário", null, "+5583900000003");
        foreach (var u in new[] { ok, semAut, semNumero })
            db.DestinatariosRelatorio.Add(new DestinatarioRelatorio
            {
                UsuarioId = u.Id, ObraId = obra.Id, ListaPresenca = true, BoletimSemanal = true, Ocorrencia = true,
            });
        await db.SaveChangesAsync();
        return (db, obra);
    }

    private static PublicadorRelatorioService Criar(SstDbContext db, IWhatsAppService wa) =>
        new(db, new TelegramSimulado(), new SininhoSimulado(), NullLogger<PublicadorRelatorioService>.Instance, wa);

    [Fact]
    public async Task ListaPresenca_VaiSoParaDestinatarioAutorizado_ComLegendaIdenticaAoTelegram()
    {
        var (db, obra) = await Preparar();
        var wa = new WhatsAppSimulado();

        await Criar(db, wa).PublicarAsync(Novo(obra.Id));

        Assert.Equal(new[] { "image/png", "application/pdf" }, wa.Midias);
        Assert.Equal(2, wa.Mensagens.Count);
        var imagem = wa.Mensagens[0];
        Assert.Equal("+5583991734606", imagem.Destino);
        Assert.Equal(PublicadorRelatorioService.ModeloWhatsAppListaPresenca, imagem.Modelo);
        Assert.Equal(new[] { "Obra Sul", "07/10/2026", Legenda }, imagem.ParametrosCorpo);
        Assert.Equal(TipoCabecalhoWhatsApp.Imagem, imagem.Cabecalho);
        Assert.Equal(PublicadorRelatorioService.ModeloWhatsAppPdf, wa.Mensagens[1].Modelo);
        var envio = await db.RelatorioEnvios.SingleAsync(e => e.Canal == CanalEnvioRelatorio.WhatsApp);
        Assert.True(envio.Sucesso);
        Assert.Contains("****4606", envio.Erro);
    }

    [Fact]
    public async Task Boletim_VaiPeloModeloDeRelatorio_ComTituloEResumo()
    {
        var (db, obra) = await Preparar();
        var wa = new WhatsAppSimulado();

        await Criar(db, wa).PublicarAsync(Novo(obra.Id, TipoRelatorio.BoletimSemanal));

        var imagem = wa.Mensagens[0];
        Assert.Equal("+5583991734606", imagem.Destino);
        Assert.Equal(PublicadorRelatorioService.ModeloWhatsAppRelatorio, imagem.Modelo);
        Assert.Single(imagem.ParametrosCorpo);
        Assert.StartsWith("Presença do DDS · Obra Sul · 07/10. ", imagem.ParametrosCorpo[0]);
    }

    [Fact]
    public async Task SemAutorizacaoOuSemNumero_NaoRecebe()
    {
        var (db, obra) = await Preparar();
        var wa = new WhatsAppSimulado();
        await Criar(db, wa).PublicarAsync(Novo(obra.Id));
        Assert.All(wa.Mensagens, m => Assert.Equal("+5583991734606", m.Destino));
        Assert.Single(await db.RelatorioEnvios.Where(e => e.Canal == CanalEnvioRelatorio.WhatsApp).ToListAsync());
    }

    [Fact]
    public async Task NaoConfigurado_NaoEnvia()
    {
        var (db, obra) = await Preparar();
        var wa = new WhatsAppSimulado { Configurado = false };

        await Criar(db, wa).PublicarAsync(Novo(obra.Id));

        Assert.Empty(wa.Midias);
    }

    [Fact]
    public async Task FalhaDaMeta_FicaRegistrada_ENaoDerrubaOResto()
    {
        var (db, obra) = await Preparar();
        var wa = new WhatsAppSimulado { FalharPara = "+5583991734606" };

        var id = await Criar(db, wa).PublicarAsync(Novo(obra.Id));

        Assert.NotNull(id);
        var envio = await db.RelatorioEnvios.SingleAsync(e => e.Canal == CanalEnvioRelatorio.WhatsApp);
        Assert.False(envio.Sucesso);
        Assert.Contains("131026", envio.Erro);
        Assert.Contains(await db.RelatorioEnvios.ToListAsync(), e => e.Canal == CanalEnvioRelatorio.Telegram);
    }

    [Fact]
    public void ResumoLongo_CortaOComecoEPreservaOFim()
    {
        var longo = new string('a', 2000) + " Ponto x DDS: fim.";
        var r = PublicadorRelatorioService.ResumoParaWhatsApp(longo);
        Assert.Equal(PublicadorRelatorioService.LimiteResumoWhatsApp, r.Length);
        Assert.EndsWith("Ponto x DDS: fim.", r);
    }
}
