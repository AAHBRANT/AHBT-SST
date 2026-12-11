using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Domain.Entidades;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AAHBRANT.SST.Application.Assinatura;

// Trilha de assinatura (09/12/2026): auditoria de cada aviso de assinatura enviado no WhatsApp —
// Enviado → Entregue → Lido → Abriu o link → Assinou. "Lido" depende da confirmação de leitura da pessoa.

public record StatusWhatsAppRecebido(string MensagemId, string Status, DateTime? EmUtc, string? Erro);

// Vem do webhook da Meta. Status fora de ordem não volta etapa (ex.: "delivered" depois de "read").
public record AtualizarStatusWhatsAppCommand(IReadOnlyList<StatusWhatsAppRecebido> Status) : IRequest<int>;

public class AtualizarStatusWhatsAppCommandHandler : IRequestHandler<AtualizarStatusWhatsAppCommand, int>
{
    private readonly IAppDbContext _db;
    private readonly Relatorios.IAvisoFalhaEnvio? _avisoFalha;
    public AtualizarStatusWhatsAppCommandHandler(IAppDbContext db, Relatorios.IAvisoFalhaEnvio? avisoFalha = null)
    {
        _db = db;
        _avisoFalha = avisoFalha;
    }

    public async Task<int> Handle(AtualizarStatusWhatsAppCommand request, CancellationToken ct)
    {
        var ids = request.Status.Select(s => s.MensagemId).Distinct().ToList();
        if (ids.Count == 0) return 0;
        var rastreios = await _db.RastreiosEnvioWhatsApp.IgnoreQueryFilters()
            .Where(r => r.Ativo && r.MensagemId != null && ids.Contains(r.MensagemId))
            .ToListAsync(ct);
        var alterados = 0;
        foreach (var s in request.Status)
        {
            var r = rastreios.FirstOrDefault(x => x.MensagemId == s.MensagemId);
            if (r is null) continue;
            var em = s.EmUtc ?? DateTime.UtcNow;
            switch (s.Status)
            {
                case "delivered":
                    r.EntregueEm ??= em; alterados++; break;
                case "read":
                    r.LidoEm ??= em; r.EntregueEm ??= em; alterados++; break;
                case "failed":
                    r.FalhouEm ??= em;
                    r.Erro ??= s.Erro is null ? null : (s.Erro.Length > 300 ? s.Erro[..300] : s.Erro);
                    alterados++; break;
            }
        }
        // Relatórios (lista de presença, assinaturas pendentes): mesmas confirmações, para a tela mostrar entregue / lido.
        var envios = await _db.RelatorioEnvios.IgnoreQueryFilters()
            .Where(e => e.Ativo && e.MensagemId != null && ids.Contains(e.MensagemId))
            .Include(e => e.RelatorioGerado)
            .ToListAsync(ct);
        var falhas = new List<(TipoRelatorio Tipo, string Texto)>();
        foreach (var s in request.Status)
        {
            var e = envios.FirstOrDefault(x => x.MensagemId == s.MensagemId);
            if (e is null) continue;
            var em = s.EmUtc ?? DateTime.UtcNow;
            switch (s.Status)
            {
                case "delivered": e.EntregueEm ??= em; alterados++; break;
                case "read": e.LidoEm ??= em; e.EntregueEm ??= em; alterados++; break;
                case "failed":
                    if (e.FalhouEm is null && e.RelatorioGerado is not null)
                        falhas.Add((e.RelatorioGerado.Tipo, $"{e.RelatorioGerado.Titulo}: não chegou ({s.Erro ?? "recusado pela Meta"})"));
                    e.FalhouEm ??= em;
                    e.Erro ??= s.Erro is null ? null : (s.Erro.Length > 500 ? s.Erro[..500] : s.Erro);
                    alterados++; break;
            }
        }
        foreach (var s in request.Status.Where(x => x.Status == "failed"))
        {
            var r = rastreios.FirstOrDefault(x => x.MensagemId == s.MensagemId);
            if (r is not null && _db.RastreiosEnvioWhatsApp.Entry(r).Property(x => x.FalhouEm).OriginalValue is null)
                falhas.Add((r.EntidadeTipo == Relatorios.ItensARegularizar.EntidadeTipo ? TipoRelatorio.AvisoDocumentosVencidos : TipoRelatorio.DocumentoParaAssinar,
                    $"{r.DestinatarioNome} ({r.Documento}): não chegou ({s.Erro ?? "recusado pela Meta"})"));
        }

        if (alterados > 0) await _db.SaveChangesAsync(ct);
        if (_avisoFalha is not null)
            foreach (var g in falhas.GroupBy(f => f.Tipo))
                await _avisoFalha.AvisarAsync(g.Key, g.Select(f => f.Texto).ToList(), ct);
        return alterados;
    }
}

// Clique no botão do aviso: o link do WhatsApp chega com ?wa={token}. Token desconhecido é ignorado.
public record RegistrarCliqueWhatsAppCommand(string Token) : IRequest<bool>;

public class RegistrarCliqueWhatsAppCommandHandler : IRequestHandler<RegistrarCliqueWhatsAppCommand, bool>
{
    private readonly IAppDbContext _db;
    public RegistrarCliqueWhatsAppCommandHandler(IAppDbContext db) => _db = db;

    public async Task<bool> Handle(RegistrarCliqueWhatsAppCommand request, CancellationToken ct)
    {
        var token = (request.Token ?? string.Empty).Trim().ToLowerInvariant();
        if (token.Length is < 8 or > 32) return false;
        var r = await _db.RastreiosEnvioWhatsApp.IgnoreQueryFilters()
            .FirstOrDefaultAsync(x => x.Ativo && x.Token == token, ct);
        if (r is null) return false;
        var agora = DateTime.UtcNow;
        r.AbriuLinkEm ??= agora;
        r.EntregueEm ??= agora; // se abriu, chegou
        await _db.SaveChangesAsync(ct);
        return true;
    }
}

public record EtapaTrilhaDto(DateTime EnviadoEm, DateTime? EntregueEm, DateTime? LidoEm, DateTime? FalhouEm, string? Erro,
    DateTime? AbriuLinkEm, DateTime? AssinouEm);

public record DestinatarioTrilhaDto(Guid RastreioId, Guid? UsuarioId, string Nome, string? Papel, string TelefoneFinal,
    EtapaTrilhaDto Etapas, string Situacao);

public record AssinaturaTrilhaDto(string Nome, DateTime AssinadoEm);

public record TrilhaAssinaturaDto(string EntidadeTipo, Guid EntidadeId, string? Documento, bool DocumentoAssinado,
    DateTime? DocumentoFinalizadoEm, List<DestinatarioTrilhaDto> Destinatarios, List<AssinaturaTrilhaDto> Assinaturas);

public record ObterTrilhaAssinaturaQuery(string EntidadeTipo, Guid EntidadeId) : IRequest<TrilhaAssinaturaDto>;

public class ObterTrilhaAssinaturaQueryHandler : IRequestHandler<ObterTrilhaAssinaturaQuery, TrilhaAssinaturaDto>
{
    private readonly IAppDbContext _db;
    public ObterTrilhaAssinaturaQueryHandler(IAppDbContext db) => _db = db;

    public async Task<TrilhaAssinaturaDto> Handle(ObterTrilhaAssinaturaQuery request, CancellationToken ct)
    {
        // Respeita o escopo por obra (filtro global): quem não vê a obra não vê a trilha.
        var rastreios = await _db.RastreiosEnvioWhatsApp.AsNoTracking()
            .Where(r => r.EntidadeTipo == request.EntidadeTipo && r.EntidadeId == request.EntidadeId)
            .OrderBy(r => r.EnviadoEm)
            .ToListAsync(ct);

        var documento = await _db.DocumentosAssinatura.AsNoTracking()
            .Where(d => d.EntidadeTipo == request.EntidadeTipo && d.EntidadeId == request.EntidadeId)
            .Select(d => new { d.Id, d.Status, d.FinalizadoEm })
            .FirstOrDefaultAsync(ct);

        var assinaturas = documento is null
            ? new List<(Guid TrabalhadorId, string Nome, DateTime Em)>()
            : (await _db.DocumentoSignatarios.AsNoTracking()
                .Where(s => s.DocumentoAssinaturaId == documento.Id)
                .Select(s => new { s.TrabalhadorId, Nome = s.Trabalhador!.Nome, s.AssinadoEm })
                .ToListAsync(ct))
              .Select(s => (s.TrabalhadorId, s.Nome, Em: s.AssinadoEm)).ToList();

        // Quem recebeu o aviso assinou? Liga pelo e-mail do contato → usuário → trabalhador.
        var emails = rastreios.Where(r => r.DestinatarioEmail != null).Select(r => r.DestinatarioEmail!.ToLower()).Distinct().ToList();
        var trabalhadorPorEmail = emails.Count == 0
            ? new Dictionary<string, Guid>()
            : (await _db.Usuarios.AsNoTracking().IgnoreQueryFilters()
                .Where(u => u.TrabalhadorId != null && emails.Contains(u.Email.ToLower()))
                .Select(u => new { Email = u.Email.ToLower(), u.TrabalhadorId })
                .ToListAsync(ct))
              .GroupBy(u => u.Email).ToDictionary(g => g.Key, g => g.First().TrabalhadorId!.Value);

        var finalizado = documento is not null && documento.FinalizadoEm is not null;
        var destinatarios = rastreios.Select(r =>
        {
            DateTime? assinou = null;
            if (r.DestinatarioEmail is not null && trabalhadorPorEmail.TryGetValue(r.DestinatarioEmail.ToLower(), out var tid))
                assinou = assinaturas.Where(a => a.TrabalhadorId == tid).Select(a => (DateTime?)a.Em).Min();
            var etapas = new EtapaTrilhaDto(r.EnviadoEm, r.EntregueEm, r.LidoEm, r.FalhouEm, r.Erro, r.AbriuLinkEm, assinou);
            return new DestinatarioTrilhaDto(r.Id, r.UsuarioId, r.DestinatarioNome, r.DestinatarioPapel, r.TelefoneFinal,
                etapas, Situacao(etapas, finalizado));
        }).ToList();

        return new TrilhaAssinaturaDto(request.EntidadeTipo, request.EntidadeId, rastreios.LastOrDefault()?.Documento,
            finalizado, documento?.FinalizadoEm, destinatarios,
            assinaturas.OrderBy(a => a.Em).Select(a => new AssinaturaTrilhaDto(a.Nome, a.Em)).ToList());
    }

    // assinado | documento_assinado | falhou | abriu | lido | entregue | enviado
    public static string Situacao(EtapaTrilhaDto e, bool documentoFinalizado) =>
        e.AssinouEm is not null ? "assinado"
        : e.FalhouEm is not null ? "falhou"
        : documentoFinalizado ? "documento_assinado"
        : e.AbriuLinkEm is not null ? "abriu"
        : e.LidoEm is not null ? "lido"
        : e.EntregueEm is not null ? "entregue"
        : "enviado";
}

// "Reenviar aviso" na trilha: manda de novo para o mesmo contato (nova linha na trilha).
public record ReenviarAvisoAssinaturaCommand(Guid RastreioId) : IRequest<int>;

public class ReenviarAvisoAssinaturaCommandHandler : IRequestHandler<ReenviarAvisoAssinaturaCommand, int>
{
    private readonly IAppDbContext _db;
    private readonly IWhatsAppService _whatsapp;
    private readonly ILogger<ReenviarAvisoAssinaturaCommandHandler> _logger;

    public ReenviarAvisoAssinaturaCommandHandler(IAppDbContext db, IWhatsAppService whatsapp, ILogger<ReenviarAvisoAssinaturaCommandHandler> logger)
    {
        _db = db;
        _whatsapp = whatsapp;
        _logger = logger;
    }

    public async Task<int> Handle(ReenviarAvisoAssinaturaCommand request, CancellationToken ct)
    {
        var r = await _db.RastreiosEnvioWhatsApp.AsNoTracking().FirstOrDefaultAsync(x => x.Id == request.RastreioId, ct)
            ?? throw new KeyNotFoundException("Envio não encontrado.");
        if (r.ObraId is null || r.UsuarioId is null)
            throw new InvalidOperationException("Este envio não tem usuário para reenviar.");
        if (!_whatsapp.Configurado)
            throw new InvalidOperationException("O WhatsApp não está configurado neste ambiente.");
        if (await AvisoAssinaturaWhatsApp.BloqueioAsync(_db, r.ObraId.Value, Relatorios.OpcoesDocumento.Lembrete, ct) is { } motivo)
            throw new InvalidOperationException(motivo);
        var n = await AvisoAssinaturaWhatsApp.AvisarAsync(_db, _whatsapp, _logger, r.ObraId.Value, r.EntidadeTipo, r.EntidadeId,
            r.Documento, r.CaminhoBotao, ct, r.UsuarioId, Relatorios.OpcoesDocumento.Lembrete);
        if (n == 0)
            throw new InvalidOperationException("Não foi possível reenviar: confira se a pessoa ainda tem WhatsApp e autorização LGPD no perfil.");
        return n;
    }
}
