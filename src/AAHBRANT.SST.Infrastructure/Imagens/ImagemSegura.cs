using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.Formats.Webp;
using SixLabors.ImageSharp.PixelFormats;

namespace AAHBRANT.SST.Infrastructure.Imagens;

// Porta única para abrir imagem com ImageSharp (auditoria 19/10, A13). As versões em uso têm avisos de
// segurança nos decodificadores (TIFF, BMP, imagens com dimensões absurdas que estouram a memória).
// Aqui:
// - só JPEG, PNG e WebP são reconhecidos: os outros decodificadores nem ficam registrados;
// - o cabeçalho é lido primeiro (Identify, sem decodificar os pixels) e a imagem é recusada se passar
//   do limite de tamanho, antes de alocar memória;
// - só o primeiro quadro é decodificado (PNG/WebP animado).
// O app já reduz as fotos para no máximo 1600 px antes de enviar, então o limite tem folga grande.
// Imagem interna grande e legítima (a página de um PDF escaneado, que pode vir em A3 a 600 dpi) usa o
// limite maior de LimitePaginaPdf — maior, mas ainda finito: a proteção contra dimensões absurdas continua.
public static class ImagemSegura
{
    public const int LadoMaximoPx = 8000;
    public const long PixelsMaximos = 40_000_000;

    // Página de PDF escaneado: A3 a 600 dpi tem 7016×9921 px (~70 MP). Teto com folga, sem chegar a
    // valores que derrubem o contêiner (100 MP em RGB ~300 MB).
    public const int LadoMaximoPaginaPdfPx = 16000;
    public const long PixelsMaximosPaginaPdf = 100_000_000;

    public readonly record struct Limite(int LadoMaximoPx, long PixelsMaximos);

    public static readonly Limite LimitePadrao = new(LadoMaximoPx, PixelsMaximos);
    public static readonly Limite LimitePaginaPdf = new(LadoMaximoPaginaPdfPx, PixelsMaximosPaginaPdf);

    private static readonly Configuration Configuracao = new(
        new JpegConfigurationModule(), new PngConfigurationModule(), new WebpConfigurationModule());

    private static readonly DecoderOptions Opcoes = new() { Configuration = Configuracao, MaxFrames = 1 };

    public static Image Carregar(byte[] bytes) => Carregar(bytes, LimitePadrao);

    public static Image Carregar(byte[] bytes, Limite limite)
    {
        Validar(bytes, limite);
        return Image.Load(Opcoes, bytes);
    }

    public static Image<TPixel> Carregar<TPixel>(byte[] bytes) where TPixel : unmanaged, IPixel<TPixel>
        => Carregar<TPixel>(bytes, LimitePadrao);

    public static Image<TPixel> Carregar<TPixel>(byte[] bytes, Limite limite) where TPixel : unmanaged, IPixel<TPixel>
    {
        Validar(bytes, limite);
        return Image.Load<TPixel>(Opcoes, bytes);
    }

    // Só o cabeçalho (largura/altura), com os mesmos decodificadores restritos. Lança
    // InvalidOperationException quando o formato não é aceito.
    public static ImageInfo Identificar(byte[] bytes)
    {
        try
        {
            return Image.Identify(Opcoes, bytes);
        }
        catch (Exception ex) when (ex is UnknownImageFormatException or InvalidImageContentException or NotSupportedException)
        {
            throw new InvalidOperationException("Formato de imagem não suportado. Envie uma foto JPEG ou PNG.", ex);
        }
    }

    // Lança InvalidOperationException com mensagem para o usuário quando a imagem não é aceita.
    public static void Validar(byte[] bytes) => Validar(bytes, LimitePadrao);

    public static void Validar(byte[] bytes, Limite limite)
    {
        var info = Identificar(bytes);

        if (info.Width <= 0 || info.Height <= 0
            || info.Width > limite.LadoMaximoPx || info.Height > limite.LadoMaximoPx
            || (long)info.Width * info.Height > limite.PixelsMaximos)
            throw new InvalidOperationException(
                $"Imagem grande demais ({info.Width}x{info.Height}). O limite é {limite.LadoMaximoPx} pixels por lado.");
    }

    // Para checagens "é uma imagem que dá para usar?" que não devem lançar.
    public static bool EhValida(byte[] bytes)
    {
        try
        {
            Validar(bytes);
            return true;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }
}
