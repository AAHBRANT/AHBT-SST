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

    // Envia uma foto JPEG com legenda (alerta de EPI das câmeras). Devolve false quando não enviou.
    Task<bool> EnviarFotoAsync(byte[] imagemJpeg, string legenda, CancellationToken ct = default);

    // Envia um arquivo (por exemplo, o PDF de detalhe do relatório). Devolve false quando não enviou.
    Task<bool> EnviarDocumentoAsync(byte[] arquivo, string nomeArquivo, string legenda, CancellationToken ct = default);

    // true só quando os resumos vão para um grupo PRÓPRIO (Telegram:ResumoChatId preenchido e diferente dos
    // grupos do Suporte IA e de alertas técnicos). Conteúdo com listas nominais (confronto do ponto na Lista de Presença) só é gerado
    // quando o destino é dedicado. Padrão false: implementação que não sabe dizer é tratada como não dedicada.
    bool DestinoDedicadoParaResumo => false;
}
