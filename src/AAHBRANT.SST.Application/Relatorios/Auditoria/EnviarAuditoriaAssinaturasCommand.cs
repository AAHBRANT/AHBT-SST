using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Domain.Entidades;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AAHBRANT.SST.Application.Relatorios.Auditoria;

public class AuditoriaAssinaturasOpcoes
{
    public bool Habilitado { get; set; }
    // Único destinatário: o WhatsApp do administrador (E.164). Ninguém mais recebe.
    public string? WhatsApp { get; set; }
    public TimeSpan Horario { get; set; } = new(8, 0, 0);
    public string[] ObrasIgnoradas { get; set; } = ConsultarPendenciasAssinatura.ObrasIgnoradasPadrao;
}

// Relatório de Auditoria (09/12/2026, decisão do usuário): todo dia às 08:00 (Brasília), uma vez por dia, varre os
// documentos assináveis e, SÓ SE HOUVER PENDÊNCIA, manda a imagem ao WhatsApp do administrador. Sem pendência, nada.
// Se o Worker estiver fora às 08:00, sai quando ele voltar, no mesmo dia. Devolve 1 se enviou.
public record EnviarAuditoriaAssinaturasCommand(DateTime? AgoraBrasilia = null) : IRequest<int>;

public class EnviarAuditoriaAssinaturasCommandHandler : IRequestHandler<EnviarAuditoriaAssinaturasCommand, int>
{
    public const string Modelo = "relatorio_auditoria";

    private readonly IAppDbContext _db;
    private readonly IImagemAuditoriaAssinaturasService _imagem;
    private readonly IWhatsAppService _whatsapp;
    private readonly AuditoriaAssinaturasOpcoes _opcoes;
    private readonly ILogger<EnviarAuditoriaAssinaturasCommandHandler> _logger;

    public EnviarAuditoriaAssinaturasCommandHandler(IAppDbContext db, IImagemAuditoriaAssinaturasService imagem, IWhatsAppService whatsapp,
        IOptions<AuditoriaAssinaturasOpcoes> opcoes, ILogger<EnviarAuditoriaAssinaturasCommandHandler> logger)
    {
        _db = db; _imagem = imagem; _whatsapp = whatsapp; _opcoes = opcoes.Value; _logger = logger;
    }

    public async Task<int> Handle(EnviarAuditoriaAssinaturasCommand request, CancellationToken ct)
    {
        if (!_opcoes.Habilitado || string.IsNullOrWhiteSpace(_opcoes.WhatsApp) || !_whatsapp.Configurado) return 0;
        var agora = request.AgoraBrasilia ?? FusoBrasilia.Agora();
        if (agora.TimeOfDay < _opcoes.Horario) return 0;
        var hoje = agora.Date;
        if (await _db.ExecucoesRelatorioAgendado.AnyAsync(e => e.Tipo == TipoRelatorio.AuditoriaAssinaturas && e.Data == hoje, ct)) return 0;

        var pendencias = await ConsultarPendenciasAssinatura.ExecutarAsync(_db, hoje, _opcoes.ObrasIgnoradas, ct);
        var enviados = 0;
        if (pendencias.Count > 0)
        {
            var dados = new AuditoriaAssinaturasDados(hoje, pendencias, agora);
            var midia = await _whatsapp.EnviarMidiaAsync(_imagem.Gerar(dados), "image/png", $"auditoria-{hoje:yyyy-MM-dd}.png", ct);
            await _whatsapp.EnviarModeloAsync(new MensagemModeloWhatsApp(_opcoes.WhatsApp!, Modelo,
                new[] { $"{hoje:dd/MM/yyyy}", $"{dados.Total}", $"{dados.Obras}" }, TipoCabecalhoWhatsApp.Imagem, midia, null, null), ct);
            enviados = 1;
            _logger.LogInformation("Relatório de Auditoria enviado: {Total} pendência(s) em {Obras} obra(s).", dados.Total, dados.Obras);
        }

        // Registra o dia mesmo sem pendência (não varre de novo). Falha no envio NÃO registra: tenta na próxima rodada.
        _db.ExecucoesRelatorioAgendado.Add(new ExecucaoRelatorioAgendado
        {
            Tipo = TipoRelatorio.AuditoriaAssinaturas, Data = hoje, ExecutadoEm = DateTime.UtcNow, RelatoriosGerados = enviados,
        });
        await _db.SaveChangesAsync(ct);
        return enviados;
    }
}
