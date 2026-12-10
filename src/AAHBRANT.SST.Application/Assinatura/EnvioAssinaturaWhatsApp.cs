using AAHBRANT.SST.Application.Acidentes;
using AAHBRANT.SST.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AAHBRANT.SST.Application.Assinatura;

// Botão "Enviar para assinatura no WhatsApp" (10/12/2026, modelo docs/mockups/ocorrencia-enviar-whatsapp-assinatura-2026-12-10.html).
// A pessoa escolhe quem recebe entre o Técnico e o Engenheiro de segurança da obra (perfil de usuário). Vai pelo modelo
// aprovado documento_para_assinar e cada envio entra na trilha de assinatura. Por enquanto: ocorrências.

public record ContatoAssinaturaWhatsAppDto(Guid Id, string Nome, string Papel, string? TelefoneFinal, bool PodeReceber, string? Motivo);

public record ContatosAssinaturaWhatsAppDto(Guid ObraId, string Obra, bool WhatsAppConfigurado, List<ContatoAssinaturaWhatsAppDto> Contatos);

public record ListarContatosAssinaturaWhatsAppQuery(string EntidadeTipo, Guid EntidadeId) : IRequest<ContatosAssinaturaWhatsAppDto>;

public record EnviarAssinaturaWhatsAppCommand(string EntidadeTipo, Guid EntidadeId, IReadOnlyList<Guid> ContatoIds) : IRequest<int>;

internal static class AlvoAssinaturaWhatsApp
{
    public const string Acidente = "Acidente";

    public record Alvo(Guid ObraId, string Obra, string Documento, string Caminho);

    // Respeita o escopo por obra (filtro global): quem não vê a ocorrência não envia.
    public static async Task<Alvo> ResolverAsync(IAppDbContext db, string entidadeTipo, Guid entidadeId, CancellationToken ct)
    {
        if (!string.Equals(entidadeTipo, Acidente, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Envio para assinatura no WhatsApp disponível só para ocorrências por enquanto.");
        var a = await db.Acidentes.AsNoTracking()
            .Where(x => x.Id == entidadeId)
            .Select(x => new { x.Id, x.ObraId, x.Tipo, Obra = x.Obra!.Nome })
            .FirstOrDefaultAsync(ct)
            ?? throw new KeyNotFoundException("Ocorrência não encontrada.");
        return new Alvo(a.ObraId, a.Obra, $"{TipoOcorrenciaRotulo.Descrever(a.Tipo)} – {a.Obra}", $"acidentes/{a.Id}");
    }
}

public class ListarContatosAssinaturaWhatsAppQueryHandler : IRequestHandler<ListarContatosAssinaturaWhatsAppQuery, ContatosAssinaturaWhatsAppDto>
{
    private readonly IAppDbContext _db;
    private readonly IWhatsAppService? _whatsapp;

    public ListarContatosAssinaturaWhatsAppQueryHandler(IAppDbContext db, IWhatsAppService? whatsapp = null)
    {
        _db = db;
        _whatsapp = whatsapp;
    }

    public async Task<ContatosAssinaturaWhatsAppDto> Handle(ListarContatosAssinaturaWhatsAppQuery request, CancellationToken ct)
    {
        var alvo = await AlvoAssinaturaWhatsApp.ResolverAsync(_db, request.EntidadeTipo, request.EntidadeId, ct);
        // Quem aparece para escolher: Envios automáticos › Documento para assinar (pessoas da obra e de "Todas as obras").
        var ids = await Relatorios.DestinatariosEnvio.DaObraAsync(_db, Domain.Entidades.TipoRelatorio.DocumentoParaAssinar, alvo.ObraId, ct);
        var lista = (await EquipeWhatsApp.UsuariosAsync(_db, alvo.ObraId, ids, ct))
            .Select(m => new ContatoAssinaturaWhatsAppDto(m.UsuarioId, m.Nome, m.Papel,
                m.WhatsApp is null ? null : m.TelefoneFinal, m.PodeReceber, m.MotivoNaoRecebe))
            .ToList();
        return new ContatosAssinaturaWhatsAppDto(alvo.ObraId, alvo.Obra, _whatsapp?.Configurado == true, lista);
    }
}

public class EnviarAssinaturaWhatsAppCommandHandler : IRequestHandler<EnviarAssinaturaWhatsAppCommand, int>
{
    private readonly IAppDbContext _db;
    private readonly IWhatsAppService _whatsapp;
    private readonly ILogger<EnviarAssinaturaWhatsAppCommandHandler> _logger;
    private readonly Relatorios.IAvisoFalhaEnvio? _avisoFalha;

    public EnviarAssinaturaWhatsAppCommandHandler(IAppDbContext db, IWhatsAppService whatsapp, ILogger<EnviarAssinaturaWhatsAppCommandHandler> logger,
        Relatorios.IAvisoFalhaEnvio? avisoFalha = null)
    {
        _avisoFalha = avisoFalha;
        _db = db;
        _whatsapp = whatsapp;
        _logger = logger;
    }

    public async Task<int> Handle(EnviarAssinaturaWhatsAppCommand request, CancellationToken ct)
    {
        if (request.ContatoIds is null || request.ContatoIds.Count == 0)
            throw new InvalidOperationException("Escolha pelo menos uma pessoa para receber.");
        if (!_whatsapp.Configurado)
            throw new InvalidOperationException("O WhatsApp não está configurado neste ambiente.");
        var alvo = await AlvoAssinaturaWhatsApp.ResolverAsync(_db, request.EntidadeTipo, request.EntidadeId, ct);
        if (await AvisoAssinaturaWhatsApp.BloqueioAsync(_db, alvo.ObraId, Relatorios.OpcoesDocumento.Ocorrencia, ct) is { } motivo)
            throw new InvalidOperationException(motivo);
        var enviados = 0;
        foreach (var contatoId in request.ContatoIds.Distinct())
            enviados += await AvisoAssinaturaWhatsApp.AvisarAsync(_db, _whatsapp, _logger, alvo.ObraId,
                AlvoAssinaturaWhatsApp.Acidente, request.EntidadeId, alvo.Documento, alvo.Caminho, ct, contatoId,
                Relatorios.OpcoesDocumento.Ocorrencia, _avisoFalha);
        if (enviados == 0)
            throw new InvalidOperationException("Não foi possível enviar: confira se a pessoa tem WhatsApp e autorização LGPD no perfil de usuário.");
        return enviados;
    }
}
