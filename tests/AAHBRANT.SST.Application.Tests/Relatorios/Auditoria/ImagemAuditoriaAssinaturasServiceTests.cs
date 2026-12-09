using System.Text.Json;
using AAHBRANT.SST.Application.Relatorios.Auditoria;
using AAHBRANT.SST.Infrastructure.Documentos;

namespace AAHBRANT.SST.Application.Tests.Relatorios.Auditoria;

public class ImagemAuditoriaAssinaturasServiceTests
{
    static ImagemAuditoriaAssinaturasServiceTests() => QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;

    private static AuditoriaAssinaturasDados Exemplo() => new(new DateTime(2026, 12, 9), new[]
    {
        new PendenciaAssinatura("Entrega de EPI", "Técnico", "Beira Rio", "Gilton Pereira Miranda", 24, new DateTime(2026, 11, 10)),
        new PendenciaAssinatura("Turma de treinamento", "Instrutor", "Beira Rio", null, 2, new DateTime(2026, 11, 3)),
        new PendenciaAssinatura("DDS semanal", "Responsável", "Parque Roger", null, 4, new DateTime(2026, 11, 9)),
    }, new DateTime(2026, 12, 9, 8, 0, 0));

    [Fact]
    public void Gera_png_com_totais()
    {
        var d = Exemplo();
        Assert.Equal(30, d.Total);
        Assert.Equal(2, d.Obras);
        Assert.Equal(1, d.Responsaveis);
        var png = new ImagemAuditoriaAssinaturasService().Gerar(d);
        Assert.True(png.Length > 1000);
        Assert.Equal(0x89, png[0]);
    }

    // Prévia manual: AUDITORIA_JSON=dados.json AUDITORIA_PNG=saida.png dotnet test --filter Previa
    [Fact]
    public void Previa_com_dados_reais_quando_configurado()
    {
        var entrada = Environment.GetEnvironmentVariable("AUDITORIA_JSON");
        var saida = Environment.GetEnvironmentVariable("AUDITORIA_PNG");
        if (string.IsNullOrEmpty(entrada) || string.IsNullOrEmpty(saida)) return;
        var itens = JsonSerializer.Deserialize<List<JsonElement>>(File.ReadAllText(entrada))!;
        var pend = itens.Select(i => new PendenciaAssinatura(i.GetProperty("tipo").GetString()!, i.GetProperty("falta").GetString()!,
            i.GetProperty("obra").GetString()!, i.GetProperty("resp").GetString() is { } r && !r.StartsWith("(") ? r : null,
            i.GetProperty("qtd").GetInt32(), DateTime.Parse(i.GetProperty("desde").GetString()!))).ToList();
        File.WriteAllBytes(saida, new ImagemAuditoriaAssinaturasService().Gerar(new AuditoriaAssinaturasDados(DateTime.Today, pend, DateTime.Now)));
    }
}
