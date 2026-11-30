namespace AAHBRANT.SST.Application.Common.Interfaces;

// Resumos operacionais para o Telegram (por exemplo, o resumo do DDS ao encerrar). Por padrão vai para o
// mesmo grupo do Suporte IA (ITelegramSuporteService); Telegram:ResumoChatId permite separar. Sem
// token/chat configurado, simplesmente não envia.
public interface ITelegramResumoService
{
    Task EnviarAsync(string mensagem, CancellationToken ct = default);

    // Envia uma imagem (PNG) com legenda curta. Devolve false quando não enviou (sem configuração ou o
    // Telegram recusou), para o chamador cair para o texto.
    Task<bool> EnviarImagemAsync(byte[] imagemPng, string legenda, CancellationToken ct = default);

    // Envia uma foto JPEG com legenda (alerta de EPI das câmeras) SOMENTE para o grupo das câmeras (Telegram:CamerasChatId),
    // com tempo limite de 15 s. Devolve false quando não enviou (grupo das câmeras não configurado, recusa, falha ou tempo).
    Task<bool> EnviarFotoAsync(byte[] imagemJpeg, string legenda, CancellationToken ct = default);

    // true quando o bot e o grupo das câmeras (Telegram:CamerasChatId) estão configurados. Sem isso os alertas das câmeras
    // não são enviados a lugar nenhum.
    bool AlertasCameraConfigurados { get; }

    // Texto simples para o grupo das câmeras. Mesmas regras de EnviarFotoAsync: sem grupo configurado não envia; 15 s de limite.
    Task<bool> EnviarTextoCamerasAsync(string texto, CancellationToken ct);

    // Envia um arquivo (por exemplo, o PDF de detalhe do relatório). Devolve false quando não enviou.
    Task<bool> EnviarDocumentoAsync(byte[] arquivo, string nomeArquivo, string legenda, CancellationToken ct = default);
}
