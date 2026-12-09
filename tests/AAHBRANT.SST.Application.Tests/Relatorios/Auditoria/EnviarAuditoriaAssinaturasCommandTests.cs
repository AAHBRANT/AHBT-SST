using AAHBRANT.SST.Application.Common.Interfaces;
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

    private static async Task<SstDbContext> ComEntregaSemTecnico(string obraNome = "Beira Rio")
    {
        var db = DbContextFactory.Criar();
        var obra = new Obra { Nome = obraNome, Codigo = "B" };
        var trab = new Trabalhador { Nome = "João", ObraId = obra.Id };
        db.Obras.Add(obra); db.Trabalhadores.Add(trab);
        var entrega = new EntregaEpi { TrabalhadorId = trab.Id, DataEntrega = new DateTime(2026, 11, 10) };
        db.EntregasEpi.Add(entrega);
        var doc = new DocumentoAssinatura { EntidadeTipo = "EntregaEpi", EntidadeId = entrega.Id };
        db.DocumentosAssinatura.Add(doc);
        db.DocumentoSignatarios.Add(new DocumentoSignatario { DocumentoAssinaturaId = doc.Id, TrabalhadorId = trab.Id, MetodoAutenticacao = MetodoAutenticacaoAssinatura.Biometria });
        await db.SaveChangesAsync();
        return db;
    }

    private static EnviarAuditoriaAssinaturasCommandHandler Handler(SstDbContext db, WhatsAppSimulado wa, ImagemSimulada img, bool habilitado = true) =>
        new(db, img, wa, Options.Create(new AuditoriaAssinaturasOpcoes { Habilitado = habilitado, WhatsApp = "+5583991734606" }),
            NullLogger<EnviarAuditoriaAssinaturasCommandHandler>.Instance);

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
    public async Task Antes_das_8_desligado_ou_obra_de_teste_nao_envia()
    {
        var wa = new WhatsAppSimulado(); var img = new ImagemSimulada();
        Assert.Equal(0, await Handler(await ComEntregaSemTecnico(), wa, img).Handle(new(Oito.AddHours(-1)), default));
        Assert.Equal(0, await Handler(await ComEntregaSemTecnico(), wa, img, habilitado: false).Handle(new(Oito), default));
        Assert.Equal(0, await Handler(await ComEntregaSemTecnico("TESTE"), wa, img).Handle(new(Oito), default));
        Assert.Empty(wa.Mensagens);
    }
}
