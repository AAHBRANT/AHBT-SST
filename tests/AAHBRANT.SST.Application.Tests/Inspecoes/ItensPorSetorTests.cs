using AAHBRANT.SST.Application.Alertas.Motor;
using AAHBRANT.SST.Application.Inspecoes.Temas;
using AAHBRANT.SST.Application.Tests.TestSupport;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Infrastructure.Assinatura;
using AAHBRANT.SST.Infrastructure.Documentos;
using AAHBRANT.SST.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace AAHBRANT.SST.Application.Tests.Inspecoes;

// Rastreamento por setor e sala, dados do extintor e etiqueta (23/12/2026).
public class ItensPorSetorTests
{
    private static async Task<(SstDbContext Db, Obra Obra, TemaInspecao Extintores, TemaInspecao Escadas, Usuario Resp)> CenarioAsync()
    {
        var db = DbContextFactory.Criar();
        var obra = new Obra { Codigo = "1", Nome = "Obra" };
        var ext = new TemaInspecao { Nome = "Extintores" };
        var esc = new TemaInspecao { Nome = "Escadas" };
        var resp = new Usuario { Email = "r@teste.com", Nome = "Resp" };
        db.AddRange(obra, ext, esc, resp);
        await db.SaveChangesAsync();
        return (db, obra, ext, esc, resp);
    }

    [Fact]
    public async Task Cadastro_GuardaLocal_ReusaSetorESoExtintorTemValidade()
    {
        var (db, obra, ext, esc, _) = await CenarioAsync();
        var criar = new CriarItemInspecionavelCommandHandler(db);
        var dados = new DadosItemInspecionavel(" Almoxarifado ", "Sala 2", "C-99", "CO₂", "6 kg", new DateTime(2027, 1, 10), new DateTime(2030, 1, 1));
        await criar.Handle(new(ext.Id, obra.Id, "EXT-1", null, Dados: dados), default);
        await criar.Handle(new(esc.Id, obra.Id, "ESC-1", null, Dados: dados with { Setor = "ALMOXARIFADO" }), default);

        var e = await db.ItensInspecionaveis.SingleAsync(i => i.Identificacao == "EXT-1");
        var s = await db.ItensInspecionaveis.SingleAsync(i => i.Identificacao == "ESC-1");
        Assert.Equal(("Almoxarifado", "Sala 2", "C-99", new DateTime(2027, 1, 10)), (e.Setor, e.Local, e.NumeroCilindro, e.ValidadeCarga));
        Assert.Equal("Almoxarifado", s.Setor);
        Assert.Null(s.ValidadeCarga);

        // Tela antiga, sem os campos novos, não apaga o que já estava.
        await new AtualizarItemInspecionavelCommandHandler(db).Handle(new(e.Id, "x", null, null), default);
        Assert.Equal("Almoxarifado", (await db.ItensInspecionaveis.SingleAsync(i => i.Id == e.Id)).Setor);
        Assert.Equal("EXT-1 — Almoxarifado · Sala 2", LocalItem.Rotulo(e.Identificacao, e.Setor, e.Local));
    }

    [Fact]
    public async Task Alerta_CargaETesteVencemSeparadosEAvisamOResponsavel()
    {
        var (db, obra, ext, _, resp) = await CenarioAsync();
        await new CriarItemInspecionavelCommandHandler(db).Handle(new(ext.Id, obra.Id, "EXT-1", null, 30, resp.Id,
            new DadosItemInspecionavel("Almoxarifado", ValidadeCarga: new DateTime(2027, 1, 10), ValidadeTesteHidrostatico: new DateTime(2028, 2, 2))), default);

        var itens = await new ExtintorAlertaProvider(db).ObterItensAsync();

        Assert.Equal(new[] { "ExtintorCarga", "ExtintorTesteHidrostatico" }, itens.Select(i => i.EntidadeOrigemTipo).Order());
        Assert.All(itens, i => Assert.Equal(resp.Id, i.DestinatarioUsuarioId));
        Assert.Contains(itens, i => i.Titulo.Contains("Recarga do extintor EXT-1 — Almoxarifado") && i.DataVencimento == new DateTime(2027, 1, 10));
    }

    [Fact]
    public async Task Etiquetas_FiltramSetorEApontamParaOItem()
    {
        QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;
        var (db, obra, ext, _, _) = await CenarioAsync();
        for (var i = 1; i <= 13; i++)
            db.Add(new ItemInspecionavel { TemaInspecaoId = ext.Id, ObraId = obra.Id, Identificacao = $"EXT-{i}", Setor = i == 13 ? "Escritório" : "Almoxarifado" });
        await db.SaveChangesAsync();
        var pdf = new EtiquetaItemPdfService();
        var qr = new QrCodePerfilPublicoService(Options.Create(new AssinaturaOptions { UrlBaseValidacaoPublica = "https://sst.exemplo/" }));
        var h = new GerarEtiquetasItensQueryHandler(db, pdf, qr);

        Assert.NotEmpty(await h.Handle(new(ext.Id, obra.Id, null, null), default));
        Assert.NotEmpty(await h.Handle(new(ext.Id, null, "Escritório", null), default));
        await Assert.ThrowsAsync<InvalidOperationException>(() => h.Handle(new(ext.Id, obra.Id, "Não existe", null), default));
        // Um QR por item, reaproveitado a cada impressão.
        var tags = await db.TagsIdentificacao.ToListAsync();
        Assert.Equal(13, tags.Count);
        Assert.Equal(13, tags.Select(t => t.EntidadeVinculadaId).Distinct().Count());
        Assert.StartsWith("https://sst.exemplo/#/p/ITM-", qr.MontarUrl(tags[0].Uid));
    }
}
