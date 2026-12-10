using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Domain.Entidades;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AAHBRANT.SST.Application.Relatorios.Auditoria;

public class AuditoriaAssinaturasOpcoes
{
    // Sem uso desde 10/12/2026: quem liga e desliga é a tela Envios agendados (Administração).
    public bool Habilitado { get; set; }
    // WhatsApp do administrador (E.164): recebe o total de todas as obras.
    public string? WhatsApp { get; set; }
    public TimeSpan Horario { get; set; } = new(8, 0, 0);
    public string[] ObrasIgnoradas { get; set; } = ConsultarPendenciasAssinatura.ObrasIgnoradasPadrao;
}

// Relatório de Auditoria (09/12/2026, decisão do usuário): todo dia às 08:00 (Brasília), uma vez por dia, varre os
// documentos assináveis e, SÓ SE HOUVER PENDÊNCIA, manda a imagem pelo WhatsApp. Sem pendência, nada.
// Desde 10/12/2026: liga/desliga e pausa na tela Envios agendados; o administrador recebe o total e cada técnico ou
// engenheiro de segurança (WhatsApp e autorização no perfil) recebe só as pendências das obras dele.
// Se o Worker estiver fora às 08:00, sai quando ele voltar, no mesmo dia. Devolve quantas mensagens saíram.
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
        if (!_whatsapp.Configurado) return 0;
        var agora = request.AgoraBrasilia ?? FusoBrasilia.Agora();
        if (agora.TimeOfDay < _opcoes.Horario) return 0;
        var hoje = agora.Date;
        if (!await EnviosAgendados.LiberadoHojeAsync(_db, TipoRelatorio.AuditoriaAssinaturas, hoje, ct)) return 0;
        if (await _db.ExecucoesRelatorioAgendado.AnyAsync(e => e.Tipo == TipoRelatorio.AuditoriaAssinaturas && e.Data == hoje, ct)) return 0;

        var pendencias = await ConsultarPendenciasAssinatura.ExecutarAsync(_db, hoje, _opcoes.ObrasIgnoradas, ct);
        var destinos = pendencias.Count == 0 ? new List<(string Nome, string Numero, List<PendenciaAssinatura> Itens)>()
            : await DestinosAsync(pendencias, ct);

        var enviados = 0;
        var falhas = 0;
        foreach (var (nome, numero, itens) in destinos)
        {
            try
            {
                var dados = new AuditoriaAssinaturasDados(hoje, itens, agora);
                var midia = await _whatsapp.EnviarMidiaAsync(_imagem.Gerar(dados), "image/png", $"auditoria-{hoje:yyyy-MM-dd}.png", ct);
                await _whatsapp.EnviarModeloAsync(new MensagemModeloWhatsApp(numero, Modelo,
                    new[] { $"{hoje:dd/MM/yyyy}", $"{dados.Total}", $"{dados.Obras}" }, TipoCabecalhoWhatsApp.Imagem, midia, null, null), ct);
                enviados++;
                _logger.LogInformation("Relatório de Auditoria para {Nome}: {Total} pendência(s) em {Obras} obra(s).", nome, dados.Total, dados.Obras);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                falhas++;
                _logger.LogError(ex, "Falha ao enviar o Relatório de Auditoria para {Nome}.", nome);
            }
        }

        // Todos falharam: não registra o dia, tenta na próxima rodada. Com ao menos um envio (ou sem pendência), registra.
        if (destinos.Count > 0 && enviados == 0)
            throw new InvalidOperationException($"Relatório de Auditoria: {falhas} envio(s) falharam.");

        _db.ExecucoesRelatorioAgendado.Add(new ExecucaoRelatorioAgendado
        {
            Tipo = TipoRelatorio.AuditoriaAssinaturas, Data = hoje, ExecutadoEm = DateTime.UtcNow, RelatoriosGerados = enviados,
        });
        await _db.SaveChangesAsync(ct);
        return enviados;
    }

    // Administrador (número da configuração): tudo. Técnico/engenheiro de segurança: só as obras a que tem acesso.
    private async Task<List<(string Nome, string Numero, List<PendenciaAssinatura> Itens)>> DestinosAsync(
        List<PendenciaAssinatura> pendencias, CancellationToken ct)
    {
        var destinos = new List<(string Nome, string Numero, List<PendenciaAssinatura> Itens)>();
        var admin = TelefoneWhatsApp.Normalizar(_opcoes.WhatsApp ?? "");
        if (admin is not null) destinos.Add(("Administrador", admin, pendencias));

        var porUsuario = new Dictionary<Guid, (string Nome, string Numero, List<PendenciaAssinatura> Itens)>();
        foreach (var obraId in pendencias.Where(p => p.ObraId is not null).Select(p => p.ObraId!.Value).Distinct())
        {
            var daObra = pendencias.Where(p => p.ObraId == obraId).ToList();
            foreach (var m in await Assinatura.EquipeWhatsApp.SegurancaDaObraAsync(_db, obraId, ct))
            {
                if (!m.PodeReceber || m.WhatsApp == admin) continue;
                if (!porUsuario.TryGetValue(m.UsuarioId, out var d))
                    porUsuario[m.UsuarioId] = d = (m.Nome, m.WhatsApp!, new List<PendenciaAssinatura>());
                d.Itens.AddRange(daObra);
            }
        }
        destinos.AddRange(porUsuario.Values);
        return destinos;
    }
}
