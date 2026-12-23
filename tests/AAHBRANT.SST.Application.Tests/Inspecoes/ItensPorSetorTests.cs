using AAHBRANT.SST.Application.Alertas.Motor;
using AAHBRANT.SST.Application.Inspecoes.Temas;
using AAHBRANT.SST.Application.Tests.TestSupport;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Infrastructure.Assinatura;
using AAHBRANT.SST.Infrastructure.Documentos;
using AAHBRANT.SST.Infrastructure.Persistencia;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace AAHBRANT.SST.Application.Tests.Inspecoes;

// Rastreamento por setor e sala, dados do extintor, planilha e etiqueta (23/12/2026).
public class ItensPorSetorTests
{
    private static readonly PlanilhaItensInspecao Planilha = new();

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

    private static byte[] Preencher(params object?[][] linhas)
    {
        using var livro = new XLWorkbook(new MemoryStream(Planilha.Modelo("Extintores", true)));
        var aba = livro.Worksheet("Itens");
        for (var l = 0; l < linhas.Length; l++)
            for (var c = 0; c < linhas[l].Length; c++)
                if (linhas[l][c] is DateTime d) aba.Cell(l + 2, c + 1).Value = d;
                else if (linhas[l][c] is { } v) aba.Cell(l + 2, c + 1).Value = v.ToString();
        using var ms = new MemoryStream();
        livro.SaveAs(ms);
        return ms.ToArray();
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
        Assert.Equal("EXT-1 — Almoxarifado · Sala 2", (await new ObterItemInspecionavelQueryHandler(db).Handle(new(e.Id), default))!.Rotulo);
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
    public async Task Planilha_CadastraTudo_PulaExistente_ERecusaInteiraComErro()
    {
        var (db, obra, ext, _, resp) = await CenarioAsync();
        var h = new ImportarItensInspecionaveisCommandHandler(db, Planilha);
        ImportarItensInspecionaveisCommand Cmd(byte[] p) => new(ext.Id, obra.Id, p, 30, resp.Id);

        // Com erro: nada entra, e a mensagem diz a linha.
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => h.Handle(Cmd(Preencher(
            new object?[] { "EXT-1", "Almoxarifado" },
            new object?[] { "EXT-1", "Almoxarifado" },
            new object?[] { null, "Escritório" },
            new object?[] { "EXT-4", null, null, null, null, null, null, "amanhã" })), default));
        Assert.Contains("Linha 3", ex.Message);
        Assert.Contains("repetido", ex.Message);
        Assert.Contains("Linha 4: falta a identificação", ex.Message);
        Assert.Contains("\"amanhã\" não é uma data", ex.Message);
        Assert.Empty(db.ItensInspecionaveis);

        var ok = Preencher(
            new object?[] { "001", "Almoxarifado", "Sala 2", null, "123", "Pó químico ABC", "6 kg", new DateTime(2027, 5, 20), "01/02/2030" },
            new object?[] { "002", "almoxarifado" });
        Assert.Equal(new ResultadoImportacaoItens(2, 0), await h.Handle(Cmd(ok), default));
        var um = await db.ItensInspecionaveis.SingleAsync(i => i.Identificacao == "001");
        Assert.Equal((new DateTime(2027, 5, 20), new DateTime(2030, 2, 1), 30, "123"),
            (um.ValidadeCarga, um.ValidadeTesteHidrostatico, um.PeriodicidadeInspecaoDias, um.NumeroCilindro));
        Assert.Single(await db.ItensInspecionaveis.Select(i => i.Setor).Distinct().ToListAsync());
        Assert.Equal(new ResultadoImportacaoItens(0, 2), await h.Handle(Cmd(ok), default));
    }

    [Fact]
    public void Planilha_ModeloVazioNaoTemItem_EArquivoErradoTemMensagem()
    {
        Assert.Empty(Planilha.Ler(Planilha.Modelo("Escadas", false)));
        Assert.Contains("Excel", Assert.Throws<InvalidOperationException>(() => Planilha.Ler(new byte[] { 1, 2 })).Message);
        using var livro = new XLWorkbook();
        livro.AddWorksheet("X").Cell(1, 1).Value = "Nome";
        using var ms = new MemoryStream();
        livro.SaveAs(ms);
        Assert.Contains("Identificação", Assert.Throws<InvalidOperationException>(() => Planilha.Ler(ms.ToArray())).Message);
    }

    [Fact]
    public async Task Etiquetas_FiltramSetorEApontamParaOItem()
    {
        QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;
        var (db, obra, ext, _, _) = await CenarioAsync();
        for (var i = 1; i <= 13; i++)
            db.Add(new ItemInspecionavel { TemaInspecaoId = ext.Id, ObraId = obra.Id, Identificacao = $"EXT-{i}", Setor = i == 13 ? "Escritório" : "Almoxarifado" });
        await db.SaveChangesAsync();
        var pdf = new EtiquetaItemPdfService(Options.Create(new AssinaturaOptions { UrlBaseValidacaoPublica = "https://sst.exemplo/" }));
        var h = new GerarEtiquetasItensQueryHandler(db, pdf);

        Assert.NotEmpty(await h.Handle(new(ext.Id, obra.Id, null, null), default));
        Assert.NotEmpty(await h.Handle(new(ext.Id, null, "Escritório", null), default));
        await Assert.ThrowsAsync<InvalidOperationException>(() => h.Handle(new(ext.Id, obra.Id, "Não existe", null), default));
        var id = Guid.NewGuid();
        Assert.Equal($"https://sst.exemplo/#/item/{id}", pdf.MontarUrl(id));
    }
}
