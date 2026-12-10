using AAHBRANT.SST.Application.Common;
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
    private readonly IAvisoFalhaEnvio? _avisoFalha;

    public EnviarAuditoriaAssinaturasCommandHandler(IAppDbContext db, IImagemAuditoriaAssinaturasService imagem, IWhatsAppService whatsapp,
        IOptions<AuditoriaAssinaturasOpcoes> opcoes, ILogger<EnviarAuditoriaAssinaturasCommandHandler> logger,
        IAvisoFalhaEnvio? avisoFalha = null)
    {
        _db = db; _imagem = imagem; _whatsapp = whatsapp; _opcoes = opcoes.Value; _logger = logger; _avisoFalha = avisoFalha;
    }

    public async Task<int> Handle(EnviarAuditoriaAssinaturasCommand request, CancellationToken ct)
    {
        if (!_whatsapp.Configurado) return 0;
        var agora = request.AgoraBrasilia ?? FusoBrasilia.Agora();
        // Dias e hora escolhidos na tela Envios agendados (padrão: todo dia, 08:00).
        if (!(await EnviosAgendados.ObterRegraAsync(_db, TipoRelatorio.AuditoriaAssinaturas, ct)).HoraDeRodar(agora)) return 0;
        var hoje = agora.Date;
        if (await _db.ExecucoesRelatorioAgendado.AnyAsync(e => e.Tipo == TipoRelatorio.AuditoriaAssinaturas && e.Data == hoje, ct)) return 0;

        // Obra em pausa neste envio fica de fora (Envios automáticos, 10/12/2026).
        var pausadas = await DestinatariosEnvio.ObrasPausadasAsync(_db, TipoRelatorio.AuditoriaAssinaturas, hoje, ct);
        var pendencias = (await ConsultarPendenciasAssinatura.ExecutarAsync(_db, hoje, _opcoes.ObrasIgnoradas, ct))
            .Where(p => p.ObraId is null || !pausadas.Contains(p.ObraId.Value)).ToList();
        var destinos = pendencias.Count == 0 ? new List<(Guid UsuarioId, string Nome, string Numero, List<PendenciaAssinatura> Itens)>()
            : await DestinosAsync(pendencias, ct);

        var enviados = 0;
        var registros = new List<RelatorioEnvio>();
        var falhas = new List<string>();
        foreach (var (usuarioId, nome, numero, itens) in destinos)
        {
            try
            {
                var dados = new AuditoriaAssinaturasDados(hoje, itens, agora);
                var midia = await _whatsapp.EnviarMidiaAsync(_imagem.Gerar(dados), "image/png", $"auditoria-{hoje:yyyy-MM-dd}.png", ct);
                var mensagemId = await _whatsapp.EnviarModeloAsync(new MensagemModeloWhatsApp(numero, Modelo,
                    new[] { $"{hoje:dd/MM/yyyy}", $"{dados.Total}", $"{dados.Obras}" }, TipoCabecalhoWhatsApp.Imagem, midia, null, null), ct);
                enviados++;
                registros.Add(new RelatorioEnvio { Canal = CanalEnvioRelatorio.WhatsApp, UsuarioId = usuarioId, Sucesso = true,
                    MensagemId = string.IsNullOrWhiteSpace(mensagemId) ? null : mensagemId });
                _logger.LogInformation("Relatório de Auditoria para {Nome}: {Total} pendência(s) em {Obras} obra(s).", nome, dados.Total, dados.Obras);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                falhas.Add($"{nome}: {ex.Message}");
                registros.Add(new RelatorioEnvio { Canal = CanalEnvioRelatorio.WhatsApp, UsuarioId = usuarioId, Sucesso = false,
                    Erro = ex.Message.Length > 500 ? ex.Message[..500] : ex.Message });
                _logger.LogError(ex, "Falha ao enviar o Relatório de Auditoria para {Nome}.", nome);
            }
        }

        if (falhas.Count > 0 && _avisoFalha is not null) await _avisoFalha.AvisarAsync(TipoRelatorio.AuditoriaAssinaturas, falhas, ct);

        // Todos falharam: não registra o dia, tenta na próxima rodada. Com ao menos um envio (ou sem pendência), registra.
        if (destinos.Count > 0 && enviados == 0)
            throw new InvalidOperationException($"Relatório de Auditoria: {falhas.Count} envio(s) falharam.");

        // Guarda o relatório do dia (imagem com todas as obras) e o resultado de cada pessoa, para a tela mostrar
        // entregue / lido pessoa por pessoa.
        if (registros.Count > 0)
        {
            var geral = new AuditoriaAssinaturasDados(hoje, pendencias, agora);
            var relatorio = new RelatorioGerado
            {
                Tipo = TipoRelatorio.AuditoriaAssinaturas, ChaveUnica = $"auditoria:{hoje:yyyyMMdd}",
                Titulo = "Assinaturas pendentes", Resumo = $"{geral.Total} assinatura(s) pendente(s) em {geral.Obras} obra(s).",
                Imagem = _imagem.Gerar(geral), PeriodoInicio = hoje, GeradoEm = DateTime.UtcNow,
            };
            _db.RelatoriosGerados.Add(relatorio);
            foreach (var r in registros) { r.RelatorioGeradoId = relatorio.Id; _db.RelatorioEnvios.Add(r); }
        }

        _db.ExecucoesRelatorioAgendado.Add(new ExecucaoRelatorioAgendado
        {
            Tipo = TipoRelatorio.AuditoriaAssinaturas, Data = hoje, ExecutadoEm = DateTime.UtcNow, RelatoriosGerados = enviados,
        });
        await _db.SaveChangesAsync(ct);
        return enviados;
    }

    // Quem recebe vem de Envios automáticos (10/12/2026): "Todas as obras" recebe tudo; quem está numa obra recebe
    // só as pendências daquela obra. Só sai para quem tem WhatsApp e autorização LGPD no perfil.
    private async Task<List<(Guid UsuarioId, string Nome, string Numero, List<PendenciaAssinatura> Itens)>> DestinosAsync(
        List<PendenciaAssinatura> pendencias, CancellationToken ct)
    {
        var linhas = await DestinatariosEnvio.LinhasAsync(_db, TipoRelatorio.AuditoriaAssinaturas, ct);
        var ids = linhas.Select(l => l.UsuarioId).Distinct().ToList();
        var usuarios = await _db.Usuarios.IgnoreQueryFilters().AsNoTracking()
            .Where(u => ids.Contains(u.Id) && u.WhatsApp != null && u.ConsentimentoWhatsAppEm != null)
            .Select(u => new { u.Id, u.Nome, u.WhatsApp })
            .ToListAsync(ct);

        var destinos = new List<(Guid UsuarioId, string Nome, string Numero, List<PendenciaAssinatura> Itens)>();
        foreach (var u in usuarios.DistinctBy(u => u.WhatsApp))
        {
            var obras = linhas.Where(l => l.UsuarioId == u.Id).Select(l => l.ObraId).ToList();
            var itens = obras.Contains(null)
                ? pendencias
                : pendencias.Where(p => p.ObraId is not null && obras.Contains(p.ObraId)).ToList();
            if (itens.Count > 0) destinos.Add((u.Id, u.Nome.Trim(), u.WhatsApp!, itens));
        }
        // Quem recebe tudo primeiro, depois por nome.
        return destinos.OrderByDescending(d => d.Itens.Count == pendencias.Count).ThenBy(d => d.Nome).ToList();
    }
}
