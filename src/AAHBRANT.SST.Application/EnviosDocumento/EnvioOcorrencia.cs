using System.Net;
using System.Text;
using AAHBRANT.SST.Application.Acidentes.Queries;
using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Domain.Enums;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.EnviosDocumento;

// Envio MANUAL da ocorrência concluída aos contatos da obra (09/12/2026): o técnico/engenheiro abre a
// prévia, confere os contatos marcados (os que recebem ocorrências) e envia. Cada destinatário × canal
// vira uma linha em EnviosDocumento. WhatsApp fica "Indisponível" até a API ser contratada.

public record EnvioDocumentoDto(
    Guid Id,
    DateTime EnviadoEmUtc,
    string EnviadoPorNome,
    string DestinatarioNome,
    PapelContatoObra? Papel,
    string Destino,
    CanalEnvio Canal,
    StatusEnvioDocumento Status,
    string? Erro);

public record EnvioOcorrenciaPainelDto(
    bool PodeEnviar,
    string? MotivoBloqueio,
    string ObraNome,
    string Resumo,
    List<ContatoObraDto> Contatos,
    List<EnvioDocumentoDto> Envios);

// PDF da ocorrência: o mesmo do botão "PDF" da tela (ExportarInvestigacaoOcorrenciaPdfQuery).
public interface IGeradorPdfOcorrencia
{
    Task<byte[]> GerarAsync(Guid acidenteId, CancellationToken ct);
}

public class GeradorPdfOcorrencia : IGeradorPdfOcorrencia
{
    private readonly IMediator _mediator;

    public GeradorPdfOcorrencia(IMediator mediator) => _mediator = mediator;

    public Task<byte[]> GerarAsync(Guid acidenteId, CancellationToken ct) =>
        _mediator.Send(new ExportarInvestigacaoOcorrenciaPdfQuery(acidenteId), ct);
}

internal static class OcorrenciaEnvioTexto
{
    public static string Numero(Acidente a) => a.Id.ToString()[..8].ToUpperInvariant();

    public static string TipoLegivel(TipoOcorrencia tipo) => tipo switch
    {
        TipoOcorrencia.Acidente => "Acidente",
        TipoOcorrencia.Incidente => "Incidente",
        TipoOcorrencia.QuaseAcidente => "Quase acidente",
        TipoOcorrencia.CondicaoInsegura => "Condição insegura",
        TipoOcorrencia.AtoInseguro => "Ato inseguro",
        TipoOcorrencia.DoencaOcupacional => "Doença ocupacional",
        TipoOcorrencia.OcorrenciaComPessoaExterna => "Ocorrência com pessoa externa",
        _ => "Ocorrência",
    };

    public static string Resumo(Acidente a)
    {
        var descricao = a.Descricao.Length > 280 ? a.Descricao[..280].TrimEnd() + "…" : a.Descricao;
        return $"{TipoLegivel(a.Tipo)} em {a.Data:dd/MM/yyyy} — {a.Local}. {descricao}".Trim();
    }
}

public record ObterEnvioOcorrenciaQuery(Guid AcidenteId) : IRequest<EnvioOcorrenciaPainelDto?>;

public class ObterEnvioOcorrenciaQueryHandler : IRequestHandler<ObterEnvioOcorrenciaQuery, EnvioOcorrenciaPainelDto?>
{
    private readonly IAppDbContext _db;

    public ObterEnvioOcorrenciaQueryHandler(IAppDbContext db) => _db = db;

    public async Task<EnvioOcorrenciaPainelDto?> Handle(ObterEnvioOcorrenciaQuery request, CancellationToken ct)
    {
        var acidente = await _db.Acidentes.AsNoTracking().Include(a => a.Obra)
            .FirstOrDefaultAsync(a => a.Id == request.AcidenteId, ct);
        if (acidente is null) return null;

        // Destinatários pelo perfil de usuário (10/12/2026): equipe de segurança e quem tem perfil nesta obra.
        var contatos = (await EquipeOcorrencia.ListarAsync(_db, acidente.ObraId, ct))
            .Select(m => EquipeOcorrencia.ParaDto(m, acidente.ObraId)).ToList();

        var envios = await HistoricoEnvios.ListarAsync(_db, TipoDocumentoEnvio.Ocorrencia, acidente.Id, ct);
        var concluida = acidente.Status == StatusAcidente.Concluido;
        return new EnvioOcorrenciaPainelDto(
            concluida,
            concluida ? null : "Conclua a ocorrência para enviá-la à equipe da obra.",
            acidente.Obra?.Nome ?? "—",
            OcorrenciaEnvioTexto.Resumo(acidente),
            contatos,
            envios);
    }
}

internal static class HistoricoEnvios
{
    public static async Task<List<EnvioDocumentoDto>> ListarAsync(IAppDbContext db, TipoDocumentoEnvio tipo, Guid documentoId, CancellationToken ct) =>
        await db.EnviosDocumento.AsNoTracking()
            .Where(e => e.TipoDocumento == tipo && e.DocumentoId == documentoId)
            .OrderByDescending(e => e.EnviadoEmUtc).ThenBy(e => e.DestinatarioNome)
            .Select(e => new EnvioDocumentoDto(e.Id, e.EnviadoEmUtc, e.EnviadoPorNome, e.DestinatarioNome, e.Papel, e.Destino, e.Canal, e.Status, e.Erro))
            .ToListAsync(ct);
}

public record EnviarOcorrenciaCommand(
    Guid AcidenteId,
    List<Guid> ContatoIds,
    string? Mensagem,
    string? AzureAdObjectId,
    string? NomeRemetente) : IRequest<List<EnvioDocumentoDto>>;

public class EnviarOcorrenciaCommandValidator : AbstractValidator<EnviarOcorrenciaCommand>
{
    public EnviarOcorrenciaCommandValidator()
    {
        RuleFor(x => x.AcidenteId).NotEmpty();
        RuleFor(x => x.ContatoIds).NotEmpty().WithMessage("Selecione ao menos um contato.");
        RuleFor(x => x.Mensagem).MaximumLength(2000);
    }
}

public class EnviarOcorrenciaCommandHandler : IRequestHandler<EnviarOcorrenciaCommand, List<EnvioDocumentoDto>>
{
    private readonly IAppDbContext _db;
    private readonly IGeradorPdfOcorrencia _pdf;
    private readonly IEnumerable<ICanalEnvio> _canais;

    public EnviarOcorrenciaCommandHandler(IAppDbContext db, IGeradorPdfOcorrencia pdf, IEnumerable<ICanalEnvio> canais)
    {
        _db = db;
        _pdf = pdf;
        _canais = canais;
    }

    public async Task<List<EnvioDocumentoDto>> Handle(EnviarOcorrenciaCommand request, CancellationToken ct)
    {
        var acidente = await _db.Acidentes.Include(a => a.Obra)
            .FirstOrDefaultAsync(a => a.Id == request.AcidenteId, ct)
            ?? throw new KeyNotFoundException($"Ocorrência {request.AcidenteId} não encontrada.");
        if (acidente.Status != StatusAcidente.Concluido)
            throw new InvalidOperationException("Só é possível enviar uma ocorrência concluída.");

        var ids = request.ContatoIds.Distinct().ToList();
        var contatos = (await EquipeOcorrencia.ListarAsync(_db, acidente.ObraId, ct))
            .Where(m => ids.Contains(m.UsuarioId)).ToList();
        if (contatos.Count == 0)
            throw new InvalidOperationException("Nenhuma das pessoas selecionadas é da equipe desta obra.");

        Usuario? usuario = string.IsNullOrEmpty(request.AzureAdObjectId)
            ? null
            : await _db.Usuarios.FirstOrDefaultAsync(u => u.AzureAdObjectId == request.AzureAdObjectId, ct);
        var remetente = usuario?.Nome ?? request.NomeRemetente ?? "Equipe de SST";

        var pdf = await _pdf.GerarAsync(acidente.Id, ct);
        var numero = OcorrenciaEnvioTexto.Numero(acidente);
        var obraNome = acidente.Obra?.Nome ?? "—";
        var tipo = OcorrenciaEnvioTexto.TipoLegivel(acidente.Tipo);
        var assunto = $"{tipo} {numero} — Obra {obraNome}";
        var anexos = new[] { new AnexoEmail($"Ocorrencia-{numero}.pdf", "application/pdf", pdf) };
        var mensagem = string.IsNullOrWhiteSpace(request.Mensagem) ? null : request.Mensagem.Trim();

        var agora = DateTime.UtcNow;
        var registros = new List<EnvioDocumento>();
        foreach (var contato in contatos)
        {
            foreach (var canal in EquipeOcorrencia.Canais(contato))
            {
                var destino = canal == CanalEnvio.Email ? contato.Email : contato.WhatsApp;
                var envio = new EnvioDocumento
                {
                    TipoDocumento = TipoDocumentoEnvio.Ocorrencia,
                    DocumentoId = acidente.Id,
                    ObraId = acidente.ObraId,
                    UsuarioDestinoId = contato.UsuarioId,
                    Papel = EquipeOcorrencia.PapelDe(contato),
                    DestinatarioNome = contato.Nome,
                    Destino = destino ?? "—",
                    Canal = canal,
                    EnviadoPorUsuarioId = usuario?.Id,
                    EnviadoPorNome = remetente,
                    EnviadoEmUtc = agora,
                };

                if (destino is null)
                {
                    envio.Status = StatusEnvioDocumento.Falhou;
                    envio.Erro = canal == CanalEnvio.Email ? "Usuário sem e-mail." : "Sem WhatsApp no perfil.";
                }
                else if (canal == CanalEnvio.WhatsApp && !contato.Autorizado)
                {
                    envio.Status = StatusEnvioDocumento.Falhou;
                    envio.Erro = "Sem consentimento (LGPD) registrado para WhatsApp.";
                }
                else if (_canais.FirstOrDefault(c => c.Canal == canal) is not { } implementacao)
                {
                    envio.Status = StatusEnvioDocumento.Indisponivel;
                    envio.Erro = "Canal não configurado.";
                }
                else
                {
                    var corpo = CorpoEmail(tipo, numero, obraNome, acidente, contato.Nome, remetente, mensagem);
                    var texto = $"{tipo} {numero} — Obra {obraNome}, {acidente.Data:dd/MM/yyyy}. Relatório em PDF anexo. Enviado por {remetente}.";
                    var resultado = await implementacao.EnviarAsync(
                        new MensagemDocumento(contato.Nome, destino, assunto, corpo, texto, anexos), ct);
                    envio.Status = resultado.Status;
                    envio.Erro = resultado.Erro;
                }
                registros.Add(envio);
            }
        }

        _db.EnviosDocumento.AddRange(registros);
        await _db.SaveChangesAsync(ct);

        return registros
            .Select(e => new EnvioDocumentoDto(e.Id, e.EnviadoEmUtc, e.EnviadoPorNome, e.DestinatarioNome, e.Papel, e.Destino, e.Canal, e.Status, e.Erro))
            .ToList();
    }

    private static string CorpoEmail(string tipo, string numero, string obraNome, Acidente a, string destinatario, string remetente, string? mensagem)
    {
        static string H(string? s) => WebUtility.HtmlEncode(s ?? string.Empty);
        const string Just = "text-align:justify;";
        var sb = new StringBuilder();
        sb.Append("<!doctype html><html lang=\"pt-BR\"><head><meta charset=\"utf-8\"></head>");
        sb.Append("<body style=\"margin:0;background:#f4f3ef;font-family:'Segoe UI',Roboto,Arial,sans-serif;color:#1c1c1c;\">");
        sb.Append("<table role=\"presentation\" width=\"100%\" cellspacing=\"0\" cellpadding=\"0\" style=\"background:#f4f3ef;padding:24px 0;\"><tr><td align=\"center\">");
        sb.Append("<table role=\"presentation\" width=\"640\" cellspacing=\"0\" cellpadding=\"0\" style=\"max-width:640px;width:100%;background:#ffffff;border:1px solid #e2ded6;\">");
        sb.Append($"<tr><td style=\"padding:18px 28px;border-bottom:1px solid #e2ded6;\"><img src=\"cid:{IEmailService.ContentIdLogo}\" alt=\"AAHBRANT Engenharia &amp; Construções\" height=\"38\" style=\"display:block;height:38px;\"></td></tr>");
        sb.Append("<tr><td style=\"background:#670000;color:#ffffff;padding:20px 28px;\">");
        sb.Append("<div style=\"font-size:12px;letter-spacing:.06em;text-transform:uppercase;opacity:.85;\">SST · Ocorrências</div>");
        sb.Append($"<div style=\"font-size:20px;font-weight:600;margin-top:6px;\">{H(tipo)} {H(numero)}</div></td></tr>");
        sb.Append($"<tr><td style=\"padding:24px 28px;font-size:14px;line-height:1.55;{Just}\">");
        sb.Append($"<p style=\"margin:0 0 16px;{Just}\">Prezado(a) {H(destinatario)},</p>");
        sb.Append($"<p style=\"margin:0 0 16px;{Just}\">Encaminhamos o relatório da ocorrência registrada na obra {H(obraNome)} em {a.Data:dd/MM/yyyy}, local {H(a.Local)}, com a investigação concluída. O documento completo, com a validação por QR Code, segue em anexo.</p>");
        if (mensagem is not null)
            sb.Append($"<p style=\"margin:0 0 16px;white-space:pre-line;{Just}\">{H(mensagem)}</p>");
        sb.Append($"<p style=\"margin:0;{Just}\">Atenciosamente,<br>{H(remetente)}<br>AAHBRANT Engenharia &amp; Construções</p>");
        sb.Append("</td></tr></table></td></tr></table></body></html>");
        return sb.ToString();
    }
}

// Equipe que recebe a ocorrência (10/12/2026): usuários do sistema, nunca funcionário de campo. Técnico e engenheiro
// de segurança com acesso à obra, mais quem tem perfil específico nesta obra. WhatsApp e e-mail vêm do perfil.
internal static class EquipeOcorrencia
{
    public static async Task<List<AAHBRANT.SST.Application.Assinatura.MembroEquipeWhatsApp>> ListarAsync(IAppDbContext db, Guid obraId, CancellationToken ct) =>
        (await AAHBRANT.SST.Application.Assinatura.EquipeWhatsApp.DaObraAsync(db, obraId, ct))
            .Where(m => m.EhSeguranca || m.PerfilNestaObra).ToList();

    public static PapelContatoObra PapelDe(AAHBRANT.SST.Application.Assinatura.MembroEquipeWhatsApp m) =>
        m.EhEngenheiro ? PapelContatoObra.EngenheiroSeguranca : m.EhSeguranca ? PapelContatoObra.TecnicoSeguranca : PapelContatoObra.Gestor;

    // WhatsApp é o canal principal: vai sempre que o perfil tem número e autorização; o e-mail leva o PDF anexo.
    public static IEnumerable<CanalEnvio> Canais(AAHBRANT.SST.Application.Assinatura.MembroEquipeWhatsApp m) =>
        m.PodeReceber ? new[] { CanalEnvio.WhatsApp, CanalEnvio.Email } : new[] { CanalEnvio.Email };

    public static ContatoObraDto ParaDto(AAHBRANT.SST.Application.Assinatura.MembroEquipeWhatsApp m, Guid obraId) => new(
        m.UsuarioId, obraId, PapelDe(m), m.Nome, m.Papel, m.WhatsApp, m.Email,
        true, true, false, false,
        m.PodeReceber ? CanalPreferidoContato.Ambos : CanalPreferidoContato.Email,
        null, null, null, m.AutorizadoEm, null);
}
