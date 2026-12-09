using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Domain.Entidades;

namespace AAHBRANT.SST.Application.EnviosDocumento;

// Mensagem já montada para um destinatário. CorpoHtml vai no e-mail; TextoCurto é o que iria no
// WhatsApp (sem HTML). Anexos: PDF do documento.
public record MensagemDocumento(
    string DestinatarioNome,
    string Destino,
    string Assunto,
    string CorpoHtml,
    string TextoCurto,
    IReadOnlyList<AnexoEmail> Anexos);

public record ResultadoEnvioCanal(StatusEnvioDocumento Status, string? Erro = null)
{
    public static ResultadoEnvioCanal Ok() => new(StatusEnvioDocumento.Enviado);
}

// Um canal de entrega (e-mail, WhatsApp...). Não lança em falha de entrega: devolve o status para o
// histórico; só OperationCanceledException sobe.
public interface ICanalEnvio
{
    CanalEnvio Canal { get; }
    Task<ResultadoEnvioCanal> EnviarAsync(MensagemDocumento mensagem, CancellationToken ct);
}

// E-mail pela caixa institucional (IEmailService → Microsoft Graph, Graph:RemetenteEmail).
public class CanalEnvioEmail : ICanalEnvio
{
    private readonly IEmailService _email;

    public CanalEnvioEmail(IEmailService email) => _email = email;

    public CanalEnvio Canal => CanalEnvio.Email;

    public async Task<ResultadoEnvioCanal> EnviarAsync(MensagemDocumento mensagem, CancellationToken ct)
    {
        try
        {
            await _email.EnviarAsync(mensagem.Destino, mensagem.Assunto, mensagem.CorpoHtml, mensagem.Anexos, ct);
            return ResultadoEnvioCanal.Ok();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            var erro = ex.Message.Length > 900 ? ex.Message[..900] : ex.Message;
            return new ResultadoEnvioCanal(StatusEnvioDocumento.Falhou, erro);
        }
    }
}

// WhatsApp ainda sem API contratada: registra "Indisponível". Trocar por uma implementação real
// (ex.: WhatsApp Business Cloud API) sem mexer em quem chama.
public class CanalEnvioWhatsAppIndisponivel : ICanalEnvio
{
    public const string MensagemIndisponivel = "WhatsApp em breve: integração ainda não contratada.";

    public CanalEnvio Canal => CanalEnvio.WhatsApp;

    public Task<ResultadoEnvioCanal> EnviarAsync(MensagemDocumento mensagem, CancellationToken ct) =>
        Task.FromResult(new ResultadoEnvioCanal(StatusEnvioDocumento.Indisponivel, MensagemIndisponivel));
}
