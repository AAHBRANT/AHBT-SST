using AAHBRANT.SST.Application.Acidentes;
using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Domain.Entidades;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AAHBRANT.SST.Application.Assinatura;

// Botão "Enviar para assinatura no WhatsApp" (10/12/2026, modelo docs/mockups/ocorrencia-enviar-whatsapp-assinatura-2026-12-10.html).
// A pessoa escolhe quem recebe entre o Técnico e o Engenheiro de segurança dos Contatos da obra. Vai pelo modelo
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

    public static string? MotivoNaoRecebe(ContatoObra c) =>
        string.IsNullOrWhiteSpace(c.WhatsApp) ? "sem WhatsApp cadastrado"
        : c.ConsentimentoWhatsAppEm is null ? "sem autorização LGPD"
        : c.CanalPreferido is not (CanalPreferidoContato.WhatsApp or CanalPreferidoContato.Ambos) ? "canal preferido é e-mail"
        : null;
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
        var contatos = await _db.ContatosObra.AsNoTracking().IgnoreQueryFilters()
            .Where(c => c.Ativo && c.ObraId == alvo.ObraId && AvisoAssinaturaWhatsApp.PapeisQueAssinam.Contains(c.Papel))
            .OrderBy(c => c.Papel).ThenBy(c => c.Nome)
            .ToListAsync(ct);
        var lista = contatos.Select(c =>
        {
            var motivo = AlvoAssinaturaWhatsApp.MotivoNaoRecebe(c);
            var final = string.IsNullOrWhiteSpace(c.WhatsApp) ? null : c.WhatsApp.Length >= 4 ? c.WhatsApp[^4..] : c.WhatsApp;
            return new ContatoAssinaturaWhatsAppDto(c.Id, c.Nome, AvisoAssinaturaWhatsApp.NomePapel(c.Papel), final, motivo is null, motivo);
        }).ToList();
        return new ContatosAssinaturaWhatsAppDto(alvo.ObraId, alvo.Obra, _whatsapp?.Configurado == true, lista);
    }
}

public class EnviarAssinaturaWhatsAppCommandHandler : IRequestHandler<EnviarAssinaturaWhatsAppCommand, int>
{
    private readonly IAppDbContext _db;
    private readonly IWhatsAppService _whatsapp;
    private readonly ILogger<EnviarAssinaturaWhatsAppCommandHandler> _logger;

    public EnviarAssinaturaWhatsAppCommandHandler(IAppDbContext db, IWhatsAppService whatsapp, ILogger<EnviarAssinaturaWhatsAppCommandHandler> logger)
    {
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
        var enviados = 0;
        foreach (var contatoId in request.ContatoIds.Distinct())
            enviados += await AvisoAssinaturaWhatsApp.AvisarAsync(_db, _whatsapp, _logger, alvo.ObraId,
                AlvoAssinaturaWhatsApp.Acidente, request.EntidadeId, alvo.Documento, alvo.Caminho, ct, contatoId);
        if (enviados == 0)
            throw new InvalidOperationException("Não foi possível enviar: confira se a pessoa tem WhatsApp, autorização LGPD e canal WhatsApp em Contatos da obra.");
        return enviados;
    }
}
