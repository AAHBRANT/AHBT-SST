using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Application.Relatorios;
using AAHBRANT.SST.Application.Relatorios.Auditoria;
using AAHBRANT.SST.Application.Tests.TestSupport;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Domain.Enums;
using AAHBRANT.SST.Infrastructure.Persistencia;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace AAHBRANT.SST.Application.Tests.Relatorios.Auditoria;

public class EnviarAuditoriaAssinaturasCommandTests
{
    private sealed class WhatsAppSimulado : IWhatsAppService
    {
        public bool Configurado => true;
        public List<MensagemModeloWhatsApp> Mensagens { get; } = new();
        public Task<string> EnviarMidiaAsync(byte[] a, string t, string n, CancellationToken ct = default) => Task.FromResult("midia-1");
        public Task<string> EnviarModeloAsync(MensagemModeloWhatsApp m, CancellationToken ct = default) { Mensagens.Add(m); return Task.FromResult("w"); }
    }
    private sealed class ImagemSimulada : IImagemAuditoriaAssinaturasService
    {
        public AuditoriaAssinaturasDados? Ultimo;
        public byte[] Gerar(AuditoriaAssinaturasDados d) { Ultimo = d; return new byte[] { 1 }; }
    }

    private static readonly DateTime Oito = new(2026, 12, 10, 8, 5, 0);

    private static async Task<SstDbContext> ComEntregaSemTecnico(string obraNome = "Beira Rio", bool ligado = true)
    {
        var db = DbContextFactory.Criar();
        // Nasce desligado (aguarda a Meta); a tela Envios agendados liga.
        if (ligado) db.ConfiguracoesEnvioAgendado.Add(new ConfiguracaoEnvioAgendado { Tipo = TipoRelatorio.AuditoriaAssinaturas, Ligado = true });
        var obra = new Obra { Nome = obraNome, Codigo = "B" };
        var trab = new Trabalhador { Nome = "João", ObraId = obra.Id };
        db.Obras.Add(obra); db.Trabalhadores.Add(trab);
        var entrega = new EntregaEpi { TrabalhadorId = trab.Id, DataEntrega = new DateTime(2026, 11, 10) };
        db.EntregasEpi.Add(entrega);
        var doc = new DocumentoAssinatura { EntidadeTipo = "EntregaEpi", EntidadeId = entrega.Id };
        db.DocumentosAssinatura.Add(doc);
        db.DocumentoSignatarios.Add(new DocumentoSignatario { DocumentoAssinaturaId = doc.Id, TrabalhadorId = trab.Id, MetodoAutenticacao = MetodoAutenticacaoAssinatura.Biometria });
        // Administrador: usuário com o WhatsApp da configuração antiga; vira "Todas as obras" na primeira subida.
        EquipeDeTeste.Usuario(db, null, "Administrador", null, "+5583991734606");
        await db.SaveChangesAsync();
        return db;
    }

    // Quem recebe vem de Envios automáticos; a primeira subida traz os destinatários dos perfis (como em produção).
    private static EnviarAuditoriaAssinaturasCommandHandler Handler(SstDbContext db, WhatsAppSimulado wa, ImagemSimulada img)
    {
        AAHBRANT.SST.Application.Relatorios.DestinatariosEnvio.SemearIniciaisAsync(db, "+5583991734606", default).GetAwaiter().GetResult();
        return new(db, img, wa, Options.Create(new AuditoriaAssinaturasOpcoes()),
            NullLogger<EnviarAuditoriaAssinaturasCommandHandler>.Instance);
    }

    [Fact]
    public async Task Com_pendencia_envia_uma_vez_por_dia_so_ao_adm()
    {
        var db = await ComEntregaSemTecnico();
        var wa = new WhatsAppSimulado(); var img = new ImagemSimulada();
        Assert.Equal(1, await Handler(db, wa, img).Handle(new(Oito), default));
        Assert.Equal(0, await Handler(db, wa, img).Handle(new(Oito.AddHours(2)), default));

        var m = Assert.Single(wa.Mensagens);
        Assert.Equal("+5583991734606", m.Destino);
        Assert.Equal("relatorio_auditoria", m.Modelo);
        var p = Assert.Single(img.Ultimo!.Pendencias);
        Assert.Equal(("Entrega de EPI", "Técnico", "Beira Rio", 1), (p.Documento, p.FaltaDe, p.Obra, p.Quantidade));
    }

    [Fact]
    public async Task Antes_das_8_desligado_na_tela_ou_obra_de_teste_nao_envia()
    {
        var wa = new WhatsAppSimulado(); var img = new ImagemSimulada();
        Assert.Equal(0, await Handler(await ComEntregaSemTecnico(), wa, img).Handle(new(Oito.AddHours(-1)), default));
        Assert.Equal(0, await Handler(await ComEntregaSemTecnico(ligado: false), wa, img).Handle(new(Oito), default));
        Assert.Equal(0, await Handler(await ComEntregaSemTecnico("TESTE"), wa, img).Handle(new(Oito), default));
        Assert.Empty(wa.Mensagens);
    }

    [Fact]
    public async Task Tecnico_da_obra_recebe_so_a_obra_dele_e_o_adm_recebe_tudo()
    {
        var db = await ComEntregaSemTecnico();
        var obraBeira = db.Obras.Local.Single().Id;
        var outra = new Obra { Nome = "Cuiá", Codigo = "C" };
        var trab2 = new Trabalhador { Nome = "Maria", ObraId = outra.Id };
        db.Obras.Add(outra); db.Trabalhadores.Add(trab2);
        var entrega2 = new EntregaEpi { TrabalhadorId = trab2.Id, DataEntrega = new DateTime(2026, 11, 12) };
        db.EntregasEpi.Add(entrega2);
        var doc2 = new DocumentoAssinatura { EntidadeTipo = "EntregaEpi", EntidadeId = entrega2.Id };
        db.DocumentosAssinatura.Add(doc2);
        db.DocumentoSignatarios.Add(new DocumentoSignatario { DocumentoAssinaturaId = doc2.Id, TrabalhadorId = trab2.Id, MetodoAutenticacao = MetodoAutenticacaoAssinatura.Biometria });
        EquipeDeTeste.Usuario(db, obraBeira, "Gabriel", EquipeDeTeste.FuncaoTecnico, "+5583911110001");
        EquipeDeTeste.Usuario(db, obraBeira, "Sem Autorizacao", EquipeDeTeste.FuncaoTecnico, "+5583911110002", autorizado: false);
        await db.SaveChangesAsync();
        var wa = new WhatsAppSimulado(); var img = new ImagemSimulada();

        Assert.Equal(2, await Handler(db, wa, img).Handle(new(Oito), default));

        Assert.Equal(new[] { "+5583991734606", "+5583911110001" }, wa.Mensagens.Select(m => m.Destino));
        Assert.Equal(new[] { "10/12/2026", "2", "2" }, wa.Mensagens[0].ParametrosCorpo);
        Assert.Equal(new[] { "10/12/2026", "1", "1" }, wa.Mensagens[1].ParametrosCorpo);
    }

    [Fact]
    public async Task Em_pausa_nao_envia_e_volta_no_dia_seguinte()
    {
        var db = await ComEntregaSemTecnico();
        var c = db.ConfiguracoesEnvioAgendado.Local.Single();
        c.PausadoDe = new DateTime(2026, 12, 9); c.PausadoAte = new DateTime(2026, 12, 10);
        await db.SaveChangesAsync();
        var wa = new WhatsAppSimulado(); var img = new ImagemSimulada();

        Assert.Equal(0, await Handler(db, wa, img).Handle(new(Oito), default));
        Assert.Equal(1, await Handler(db, wa, img).Handle(new(Oito.AddDays(1)), default));
    }
}
