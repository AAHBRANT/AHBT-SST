using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Domain.Entidades;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.Relatorios;

// Envios agendados (10/12/2026, pedido do usuário): o Administrador liga, desliga e pausa (feriado, recesso) cada envio
// automático pela tela, sem depender de configuração no Azure. Cada envio consulta LiberadoHojeAsync antes de sair.
public static class EnviosAgendados
{
    // Os envios que de fato existem hoje. Boletim semanal e aviso de ocorrência ainda não têm disparo automático.
    public static readonly TipoRelatorio[] Tipos =
    {
        TipoRelatorio.ListaPresencaDds,
        TipoRelatorio.AvisoDocumentosVencidos,
        TipoRelatorio.AuditoriaAssinaturas,
    };

    // Sem linha na tabela: lista e aviso continuam como estavam (ligados). Assinaturas pendentes nasce desligado,
    // porque o modelo do WhatsApp ainda depende da aprovação da Meta.
    public static bool PadraoLigado(TipoRelatorio tipo) => tipo != TipoRelatorio.AuditoriaAssinaturas;

    public static bool EmPausa(ConfiguracaoEnvioAgendado? c, DateTime hoje) =>
        c?.PausadoAte is { } ate && hoje.Date <= ate.Date && hoje.Date >= (c.PausadoDe?.Date ?? DateTime.MinValue);

    public static async Task<bool> LiberadoHojeAsync(IAppDbContext db, TipoRelatorio tipo, DateTime hoje, CancellationToken ct)
    {
        var c = await db.ConfiguracoesEnvioAgendado.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(x => x.Tipo == tipo, ct);
        var ligado = c?.Ligado ?? PadraoLigado(tipo);
        return ligado && !EmPausa(c, hoje);
    }
}

public record EnvioAgendadoDto(
    TipoRelatorio Tipo,
    bool Ligado,
    DateTime? PausadoDe,
    DateTime? PausadoAte,
    bool EmPausaHoje,
    DateTime? UltimaExecucaoEm,
    int? UltimaQuantidade,
    string? AlteradoPorNome,
    DateTime? AlteradoEm);

public record ListarEnviosAgendadosQuery(DateTime? HojeBrasilia = null) : IRequest<List<EnvioAgendadoDto>>;

public class ListarEnviosAgendadosQueryHandler : IRequestHandler<ListarEnviosAgendadosQuery, List<EnvioAgendadoDto>>
{
    private readonly IAppDbContext _db;
    public ListarEnviosAgendadosQueryHandler(IAppDbContext db) => _db = db;

    public async Task<List<EnvioAgendadoDto>> Handle(ListarEnviosAgendadosQuery request, CancellationToken ct)
    {
        var hoje = (request.HojeBrasilia ?? FusoBrasilia.Agora()).Date;
        var configs = await _db.ConfiguracoesEnvioAgendado.IgnoreQueryFilters().AsNoTracking().ToListAsync(ct);
        var execucoes = await _db.ExecucoesRelatorioAgendado.IgnoreQueryFilters().AsNoTracking()
            .Where(e => EnviosAgendados.Tipos.Contains(e.Tipo))
            .GroupBy(e => e.Tipo)
            .Select(g => g.OrderByDescending(e => e.ExecutadoEm).First())
            .ToListAsync(ct);

        return EnviosAgendados.Tipos.Select(t =>
        {
            var c = configs.FirstOrDefault(x => x.Tipo == t);
            var ultima = execucoes.FirstOrDefault(e => e.Tipo == t);
            return new EnvioAgendadoDto(t, c?.Ligado ?? EnviosAgendados.PadraoLigado(t), c?.PausadoDe, c?.PausadoAte,
                EnviosAgendados.EmPausa(c, hoje), ultima?.ExecutadoEm, ultima?.RelatoriosGerados, c?.AlteradoPorNome, c?.AlteradoEm);
        }).ToList();
    }
}

// Liga/desliga e pausa um envio. Pausa sem início começa hoje; sem fim, não há pausa.
public record SalvarEnvioAgendadoCommand(TipoRelatorio Tipo, bool Ligado, DateTime? PausadoDe, DateTime? PausadoAte, string? Nome)
    : IRequest<Unit>;

public class SalvarEnvioAgendadoCommandHandler : IRequestHandler<SalvarEnvioAgendadoCommand, Unit>
{
    private readonly IAppDbContext _db;
    public SalvarEnvioAgendadoCommandHandler(IAppDbContext db) => _db = db;

    public async Task<Unit> Handle(SalvarEnvioAgendadoCommand r, CancellationToken ct)
    {
        await AplicarAsync(_db, r.Tipo, r.Ligado, r.PausadoDe, r.PausadoAte, r.Nome, ct);
        await _db.SaveChangesAsync(ct);
        return Unit.Value;
    }

    internal static async Task AplicarAsync(IAppDbContext db, TipoRelatorio tipo, bool ligado, DateTime? de, DateTime? ate,
        string? nome, CancellationToken ct)
    {
        if (!EnviosAgendados.Tipos.Contains(tipo))
            throw new InvalidOperationException("Este envio não é agendado.");
        if (ate is null) de = null;
        else
        {
            de ??= FusoBrasilia.Agora().Date;
            if (ate.Value.Date < de.Value.Date)
                throw new InvalidOperationException("A data final da pausa não pode ser antes da inicial.");
        }

        var c = await db.ConfiguracoesEnvioAgendado.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.Tipo == tipo, ct);
        if (c is null)
        {
            c = new ConfiguracaoEnvioAgendado { Tipo = tipo };
            db.ConfiguracoesEnvioAgendado.Add(c);
        }
        c.Ligado = ligado;
        c.PausadoDe = de?.Date;
        c.PausadoAte = ate?.Date;
        c.AlteradoPorNome = string.IsNullOrWhiteSpace(nome) ? "Administração" : nome.Trim();
        c.AlteradoEm = DateTime.UtcNow;
    }
}

// Recesso ou feriado: a mesma pausa para todos os envios, sem mexer no liga/desliga de cada um.
public record PausarTodosEnviosCommand(DateTime De, DateTime Ate, string? Nome) : IRequest<Unit>;

public class PausarTodosEnviosCommandHandler : IRequestHandler<PausarTodosEnviosCommand, Unit>
{
    private readonly IAppDbContext _db;
    public PausarTodosEnviosCommandHandler(IAppDbContext db) => _db = db;

    public async Task<Unit> Handle(PausarTodosEnviosCommand r, CancellationToken ct)
    {
        var configs = await _db.ConfiguracoesEnvioAgendado.IgnoreQueryFilters().AsNoTracking().ToListAsync(ct);
        foreach (var t in EnviosAgendados.Tipos)
        {
            var ligado = configs.FirstOrDefault(c => c.Tipo == t)?.Ligado ?? EnviosAgendados.PadraoLigado(t);
            await SalvarEnvioAgendadoCommandHandler.AplicarAsync(_db, t, ligado, r.De, r.Ate, r.Nome, ct);
        }
        await _db.SaveChangesAsync(ct);
        return Unit.Value;
    }
}

// Enviar teste (10/12/2026): manda na hora, só para a pessoa escolhida, o último relatório do envio (lista de
// presença) ou a situação de agora (assinaturas pendentes). Não muda destinatários nem entra no histórico de envios.
// Serve para conferir se o WhatsApp de alguém está chegando. Devolve o texto para a tela.
public record EnviarTesteEnvioAgendadoCommand(TipoRelatorio Tipo, Guid UsuarioId) : IRequest<string>;

public class EnviarTesteEnvioAgendadoCommandHandler : IRequestHandler<EnviarTesteEnvioAgendadoCommand, string>
{
    private readonly IAppDbContext _db;
    private readonly IWhatsAppService _whatsapp;
    private readonly Auditoria.IImagemAuditoriaAssinaturasService _imagemAuditoria;
    private readonly Microsoft.Extensions.Options.IOptions<Auditoria.AuditoriaAssinaturasOpcoes> _auditoria;

    public EnviarTesteEnvioAgendadoCommandHandler(IAppDbContext db, IWhatsAppService whatsapp,
        Auditoria.IImagemAuditoriaAssinaturasService imagemAuditoria,
        Microsoft.Extensions.Options.IOptions<Auditoria.AuditoriaAssinaturasOpcoes> auditoria)
    {
        _db = db; _whatsapp = whatsapp; _imagemAuditoria = imagemAuditoria; _auditoria = auditoria;
    }

    public async Task<string> Handle(EnviarTesteEnvioAgendadoCommand r, CancellationToken ct)
    {
        if (r.Tipo is not (TipoRelatorio.ListaPresencaDds or TipoRelatorio.AuditoriaAssinaturas))
            throw new InvalidOperationException("O teste é só para os envios de WhatsApp.");
        if (!_whatsapp.Configurado)
            throw new InvalidOperationException("O WhatsApp não está configurado neste ambiente.");

        var u = await _db.Usuarios.IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.Id == r.UsuarioId && x.Ativo)
            .Select(x => new { x.Nome, x.WhatsApp, x.ConsentimentoWhatsAppEm })
            .FirstOrDefaultAsync(ct) ?? throw new InvalidOperationException("Usuário não encontrado.");
        if (u.WhatsApp is null || u.ConsentimentoWhatsAppEm is null)
            throw new InvalidOperationException($"{u.Nome.Trim()} não tem WhatsApp com autorização LGPD no perfil.");
        var para = $"{u.Nome.Trim()} (****{u.WhatsApp[^4..]})";

        try
        {
            if (r.Tipo == TipoRelatorio.ListaPresencaDds)
            {
                var rel = await _db.RelatoriosGerados.IgnoreQueryFilters().AsNoTracking()
                    .Where(x => x.Tipo == TipoRelatorio.ListaPresencaDds)
                    .OrderByDescending(x => x.GeradoEm).FirstOrDefaultAsync(ct)
                    ?? throw new InvalidOperationException("Ainda não há lista de presença gerada para enviar.");
                var obra = rel.ObraId is { } oid
                    ? await _db.Obras.IgnoreQueryFilters().Where(o => o.Id == oid).Select(o => o.Nome).FirstOrDefaultAsync(ct) ?? "Obra"
                    : "Todas as obras";
                var imagem = await _whatsapp.EnviarMidiaAsync(rel.Imagem, "image/png", "relatorio.png", ct);
                var data = (rel.PeriodoInicio ?? rel.GeradoEm).ToString("dd/MM/yyyy", System.Globalization.CultureInfo.InvariantCulture);
                await _whatsapp.EnviarModeloAsync(new MensagemModeloWhatsApp(u.WhatsApp, PublicadorRelatorioService.ModeloWhatsAppListaPresenca,
                    new[] { obra, data, PublicadorRelatorioService.ResumoParaWhatsApp(rel.Resumo) }, TipoCabecalhoWhatsApp.Imagem, imagem), ct);
                if (rel.Pdf is { Length: > 0 } pdf)
                {
                    var pdfId = await _whatsapp.EnviarMidiaAsync(pdf, "application/pdf", rel.PdfNome ?? "relatorio.pdf", ct);
                    await _whatsapp.EnviarModeloAsync(new MensagemModeloWhatsApp(u.WhatsApp, PublicadorRelatorioService.ModeloWhatsAppPdf,
                        new[] { rel.Titulo }, TipoCabecalhoWhatsApp.Documento, pdfId, rel.PdfNome ?? "relatorio.pdf"), ct);
                }
                return $"Teste enviado para {para}: {rel.Titulo}.";
            }

            var hoje = FusoBrasilia.Agora();
            var pendencias = await Auditoria.ConsultarPendenciasAssinatura.ExecutarAsync(_db, hoje.Date, _auditoria.Value.ObrasIgnoradas, ct);
            if (pendencias.Count == 0) return "Nenhuma assinatura pendente agora: não há o que enviar no teste.";
            var dados = new Auditoria.AuditoriaAssinaturasDados(hoje.Date, pendencias, hoje);
            var midia = await _whatsapp.EnviarMidiaAsync(_imagemAuditoria.Gerar(dados), "image/png", $"auditoria-{hoje:yyyy-MM-dd}.png", ct);
            await _whatsapp.EnviarModeloAsync(new MensagemModeloWhatsApp(u.WhatsApp, Auditoria.EnviarAuditoriaAssinaturasCommandHandler.Modelo,
                new[] { $"{hoje:dd/MM/yyyy}", $"{dados.Total}", $"{dados.Obras}" }, TipoCabecalhoWhatsApp.Imagem, midia, null, null), ct);
            return $"Teste enviado para {para}: {dados.Total} assinatura(s) pendente(s) em {dados.Obras} obra(s).";
        }
        catch (InvalidOperationException) { throw; }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            throw new InvalidOperationException($"O WhatsApp recusou o teste para {para}: {ex.Message}");
        }
    }
}
