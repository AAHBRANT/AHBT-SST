using AAHBRANT.SST.Infrastructure.Imagens;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace AAHBRANT.SST.Infrastructure.Tests.Imagens;

public class ImagemSeguraTests
{
    private static byte[] Gerar(int largura, int altura, Action<Image, MemoryStream> salvar)
    {
        using var imagem = new Image<Rgba32>(largura, altura);
        using var ms = new MemoryStream();
        salvar(imagem, ms);
        return ms.ToArray();
    }

    [Fact]
    public void Jpeg_e_Png_normais_sao_aceitos()
    {
        using var jpeg = ImagemSegura.Carregar(Gerar(1600, 1200, (i, s) => i.SaveAsJpeg(s)));
        using var png = ImagemSegura.Carregar(Gerar(800, 600, (i, s) => i.SaveAsPng(s)));

        Assert.Equal(1600, jpeg.Width);
        Assert.Equal(600, png.Height);
    }

    [Fact]
    public void Formato_fora_da_lista_e_recusado()
    {
        var bmp = Gerar(100, 100, (i, s) => i.SaveAsBmp(s));

        var erro = Assert.Throws<InvalidOperationException>(() => ImagemSegura.Carregar(bmp));
        Assert.Contains("Formato de imagem não suportado", erro.Message);
        Assert.False(ImagemSegura.EhValida(bmp));
    }

    [Fact]
    public void Imagem_acima_do_limite_e_recusada_antes_de_decodificar()
    {
        var grande = Gerar(ImagemSegura.LadoMaximoPx + 1, 10, (i, s) => i.SaveAsPng(s));

        var erro = Assert.Throws<InvalidOperationException>(() => ImagemSegura.Validar(grande));
        Assert.Contains("grande demais", erro.Message);
    }

    [Fact]
    public void Bytes_que_nao_sao_imagem_sao_recusados()
    {
        Assert.False(ImagemSegura.EhValida(new byte[] { 1, 2, 3 }));
    }

    // Página de PDF escaneado (A3 a 600 dpi passa de 8000 px): limite maior, mas ainda com teto.
    [Fact]
    public void Limite_de_pagina_pdf_aceita_acima_do_padrao_e_recusa_acima_do_proprio_teto()
    {
        var a3 = Gerar(ImagemSegura.LadoMaximoPx + 1, 10, (i, s) => i.SaveAsPng(s));
        Assert.Throws<InvalidOperationException>(() => ImagemSegura.Carregar(a3));
        using (var aceita = ImagemSegura.Carregar(a3, ImagemSegura.LimitePaginaPdf))
            Assert.Equal(ImagemSegura.LadoMaximoPx + 1, aceita.Width);

        var absurda = Gerar(ImagemSegura.LadoMaximoPaginaPdfPx + 1, 10, (i, s) => i.SaveAsPng(s));
        Assert.Throws<InvalidOperationException>(() => ImagemSegura.Carregar(absurda, ImagemSegura.LimitePaginaPdf));
    }

    [Fact]
    public void Carregar_com_tipo_de_pixel_e_Identificar_usam_os_decodificadores_restritos()
    {
        var png = Gerar(300, 100, (i, s) => i.SaveAsPng(s));
        using var rgba = ImagemSegura.Carregar<Rgba32>(png);
        Assert.Equal(300, rgba.Width);
        Assert.Equal(100, ImagemSegura.Identificar(png).Height);

        var bmp = Gerar(100, 100, (i, s) => i.SaveAsBmp(s));
        Assert.Throws<InvalidOperationException>(() => ImagemSegura.Carregar<Rgba32>(bmp));
        Assert.Throws<InvalidOperationException>(() => ImagemSegura.Identificar(bmp));
    }
}
