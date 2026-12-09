namespace AAHBRANT.SST.Application.Common.Interfaces;

// API oficial do WhatsApp (Meta Cloud API), número da AAHBRANT. Fora da janela de 24 h só sai mensagem por
// modelo aprovado pela Meta. Sem WhatsApp:Token e WhatsApp:PhoneNumberId o canal fica desligado.
public interface IWhatsAppService
{
    bool Configurado { get; }

    // Sobe uma mídia (imagem ou PDF) e devolve o id para usar no cabeçalho do modelo.
    Task<string> EnviarMidiaAsync(byte[] arquivo, string tipoConteudo, string nomeArquivo, CancellationToken ct = default);

    // Envia um modelo. Devolve o id da mensagem (wamid). Lança exceção com a mensagem da Meta se recusar.
    Task<string> EnviarModeloAsync(MensagemModeloWhatsApp mensagem, CancellationToken ct = default);
}

public enum TipoCabecalhoWhatsApp { Nenhum, Imagem, Documento }

public record MensagemModeloWhatsApp(
    string Destino,
    string Modelo,
    IReadOnlyList<string> ParametrosCorpo,
    TipoCabecalhoWhatsApp Cabecalho = TipoCabecalhoWhatsApp.Nenhum,
    string? MidiaId = null,
    string? NomeDocumento = null,
    string? ParametroBotaoUrl = null);
