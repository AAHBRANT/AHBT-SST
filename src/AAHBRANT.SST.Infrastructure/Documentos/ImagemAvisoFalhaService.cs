using System.Globalization;
using AAHBRANT.SST.Application.Relatorios;
using QuestPDF.Fluent;
using static AAHBRANT.SST.Infrastructure.Documentos.RelatorioImagemEstilo;

namespace AAHBRANT.SST.Infrastructure.Documentos;

// Imagem do aviso de falha de envio (10/12/2026): vai no cabeçalho do modelo de WhatsApp para o Administrador.
public class ImagemAvisoFalhaService : IImagemAvisoFalhaService
{
    public byte[] Gerar(string titulo, IReadOnlyList<string> linhas, DateTime geradoEm) => RenderizarPng(pagina =>
    {
        pagina.Header().Element(c => Cabecalho(c, "SST  ·  AVISO", "Falha no envio",
            string.Create(CultureInfo.InvariantCulture, $"{titulo}  ·  {geradoEm:dd/MM/yyyy HH:mm}")));
        pagina.Content().Padding(24).Column(col =>
        {
            col.Spacing(8);
            foreach (var l in linhas)
                col.Item().Border(1).BorderColor(Linha).CornerRadius(6).Padding(10).Text(l).FontSize(12).FontColor(Tinta);
            col.Item().PaddingTop(6).Text("Confira em Administração › Relatórios & Pendências › Envios automáticos.")
                .FontSize(10).FontColor(Cinza);
        });
        pagina.Footer().Element(c => Rodape(c, geradoEm));
    });
}
