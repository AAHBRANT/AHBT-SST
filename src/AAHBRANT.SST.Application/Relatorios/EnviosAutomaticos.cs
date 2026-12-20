using AAHBRANT.SST.Application.Common;
using AAHBRANT.SST.Application.Assinatura;
using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Domain.Enums;
using AAHBRANT.SST.Domain.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AAHBRANT.SST.Application.Relatorios;

// Envios automáticos (10/12/2026, tela unificada aprovada pelo usuário): uma aba só em Administração › Relatórios &
// Pendências junta "Destinatários dos relatórios" e "Envios agendados". Cada envio tem liga/desliga, hora, dias,
// canais, pausa (geral, do envio e por obra), quem recebe em cada obra, aviso de falha, prévia e teste.

// Canais de cada envio (bits). Só aparecem na tela os canais que o envio de fato usa.
public static class CanaisEnvio
{
    public const int WhatsApp = 1;
    public const int Sininho = 2;
    public const int Telegram = 4;
    public const int Email = 8;
    public const int Todos = WhatsApp | Sininho | Telegram | Email;

    public static int Disponiveis(TipoRelatorio tipo) => tipo switch
    {
        TipoRelatorio.ListaPresencaDds => WhatsApp | Sininho | Telegram,
        TipoRelatorio.AvisoDocumentosVencidos => Email | Sininho,
        TipoRelatorio.AuditoriaAssinaturas => WhatsApp,
        TipoRelatorio.DocumentoParaAssinar => WhatsApp,
        _ => WhatsApp | Sininho | Telegram,
    };
}

// Documento para assinar: quais disparos valem.
public static class OpcoesDocumento
{
    public const int Inspecao = 1;   // automático ao encerrar a inspeção
    public const int Ocorrencia = 2; // no clique em "Enviar para assinatura"
    public const int Lembrete = 4;   // reenvio no clique, pela trilha de assinatura
    public const int Todas = Inspecao | Ocorrencia | Lembrete;
}

public static class DestinatariosEnvio
{
    public static bool Tem(DestinatarioRelatorio d, TipoRelatorio tipo) => tipo switch
    {
        TipoRelatorio.ListaPresencaDds => d.ListaPresenca,
        TipoRelatorio.BoletimSemanal => d.BoletimSemanal,
        TipoRelatorio.Ocorrencia => d.Ocorrencia,
        TipoRelatorio.AvisoDocumentosVencidos => d.ItensVencidos,
        TipoRelatorio.AuditoriaAssinaturas => d.AuditoriaAssinaturas,
        TipoRelatorio.DocumentoParaAssinar => d.DocumentoParaAssinar,
        _ => false,
    };

    public static void Marcar(DestinatarioRelatorio d, TipoRelatorio tipo, bool valor)
    {
        switch (tipo)
        {
            case TipoRelatorio.ListaPresencaDds: d.ListaPresenca = valor; break;
            case TipoRelatorio.BoletimSemanal: d.BoletimSemanal = valor; break;
            case TipoRelatorio.Ocorrencia: d.Ocorrencia = valor; break;
            case TipoRelatorio.AvisoDocumentosVencidos: d.ItensVencidos = valor; break;
            case TipoRelatorio.AuditoriaAssinaturas: d.AuditoriaAssinaturas = valor; break;
            case TipoRelatorio.DocumentoParaAssinar: d.DocumentoParaAssinar = valor; break;
        }
    }

    public static bool Vazio(DestinatarioRelatorio d) =>
        !(d.ListaPresenca || d.BoletimSemanal || d.Ocorrencia || d.ItensVencidos || d.AuditoriaAssinaturas || d.DocumentoParaAssinar);

    public static IQueryable<DestinatarioRelatorio> Filtrar(IQueryable<DestinatarioRelatorio> q, TipoRelatorio tipo) => tipo switch
    {
        TipoRelatorio.ListaPresencaDds => q.Where(d => d.ListaPresenca),
        TipoRelatorio.BoletimSemanal => q.Where(d => d.BoletimSemanal),
        TipoRelatorio.Ocorrencia => q.Where(d => d.Ocorrencia),
        TipoRelatorio.AvisoDocumentosVencidos => q.Where(d => d.ItensVencidos),
        TipoRelatorio.AuditoriaAssinaturas => q.Where(d => d.AuditoriaAssinaturas),
        TipoRelatorio.DocumentoParaAssinar => q.Where(d => d.DocumentoParaAssinar),
        _ => q.Where(_ => false),
    };

    // Linhas ativas do envio (todas as obras e por obra). Roda também no Worker: ignora o filtro de escopo.
    public static async Task<List<(Guid UsuarioId, Guid? ObraId)>> LinhasAsync(IAppDbContext db, TipoRelatorio tipo, CancellationToken ct) =>
        (await Filtrar(db.DestinatariosRelatorio.IgnoreQueryFilters().AsNoTracking().Where(d => d.Ativo), tipo)
            .Where(d => d.Usuario!.Ativo && d.Usuario.Status == StatusUsuario.Ativo)
            .Select(d => new { d.UsuarioId, d.ObraId })
            .ToListAsync(ct))
        .Select(d => (d.UsuarioId, d.ObraId)).Distinct().ToList();

    // Quem recebe o envio de uma obra: as pessoas da obra e as de "Todas as obras".
    public static async Task<List<Guid>> DaObraAsync(IAppDbContext db, TipoRelatorio tipo, Guid? obraId, CancellationToken ct) =>
        (await LinhasAsync(db, tipo, ct)).Where(l => l.ObraId == null || l.ObraId == obraId).Select(l => l.UsuarioId).Distinct().ToList();

    // Pausa do envio na obra + obra paralisada hoje (20/12/2026): obra parada não recebe envio automático.
    public static async Task<HashSet<Guid>> ObrasPausadasAsync(IAppDbContext db, TipoRelatorio tipo, DateTime hoje, CancellationToken ct)
    {
        var pausadas = (await db.PausasEnvioObra.IgnoreQueryFilters().AsNoTracking()
            .Where(p => p.Ativo && p.Tipo == tipo && p.PausadoDe <= hoje.Date && p.PausadoAte >= hoje.Date)
            .Select(p => p.ObraId).ToListAsync(ct)).ToHashSet();
        pausadas.UnionWith(await Obras.Paralisacao.CalendarioObraAtiva.ObrasParalisadasEmAsync(db, hoje, ct));
        return pausadas;
    }

    public static async Task<bool> ObraPausadaAsync(IAppDbContext db, TipoRelatorio tipo, Guid? obraId, DateTime hoje, CancellationToken ct) =>
        obraId is { } id && (await ObrasPausadasAsync(db, tipo, hoje, ct)).Contains(id);

    // Liga o envio para a pessoa na obra (ou em todas). Um cadastro por pessoa e obra.
    public static async Task<bool> AdicionarAsync(IAppDbContext db, TipoRelatorio tipo, Guid usuarioId, Guid? obraId, CancellationToken ct)
    {
        var d = db.DestinatariosRelatorio.Local.FirstOrDefault(x => x.Ativo && x.UsuarioId == usuarioId && x.ObraId == obraId)
            ?? await db.DestinatariosRelatorio.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.Ativo && x.UsuarioId == usuarioId && x.ObraId == obraId, ct);
        if (d is null)
        {
            d = new DestinatarioRelatorio { UsuarioId = usuarioId, ObraId = obraId };
            db.DestinatariosRelatorio.Add(d);
        }
        if (Tem(d, tipo)) return false;
        Marcar(d, tipo, true);
        return true;
    }

    // Sugestão pelos perfis, por envio:
    // lista de presença, assinaturas e documento para assinar: técnico e engenheiro de segurança de cada obra;
    // itens vencidos: técnico, engenheiro e gestor de obra de cada obra, mais o engenheiro de segurança da empresa.
    // Perfil sem obra (global) vai para "Todas as obras".
    public static async Task<List<(Guid UsuarioId, Guid? ObraId)>> SugestaoAsync(IAppDbContext db, TipoRelatorio tipo, CancellationToken ct)
    {
        var perfisObra = tipo == TipoRelatorio.AvisoDocumentosVencidos
            ? new TipoPerfilAcesso?[] { TipoPerfilAcesso.TecnicoSeguranca, TipoPerfilAcesso.EngenheiroSeguranca, TipoPerfilAcesso.GestorDeObra }
            : new TipoPerfilAcesso?[] { TipoPerfilAcesso.TecnicoSeguranca, TipoPerfilAcesso.EngenheiroSeguranca };
        var perfisGlobais = tipo == TipoRelatorio.AvisoDocumentosVencidos
            ? new TipoPerfilAcesso?[] { TipoPerfilAcesso.EngenheiroSeguranca }
            : perfisObra;
        var vinculos = await db.UsuariosPerfilObra.IgnoreQueryFilters().AsNoTracking()
            .Where(v => v.Ativo && v.Usuario!.Ativo && v.Usuario.Status == StatusUsuario.Ativo)
            .Where(v => (v.ObraId != null && perfisObra.Contains(v.PerfilAcesso!.Tipo))
                || (v.ObraId == null && perfisGlobais.Contains(v.PerfilAcesso!.Tipo)))
            .Select(v => new { v.UsuarioId, v.ObraId })
            .Distinct()
            .ToListAsync(ct);
        return vinculos.Select(v => (v.UsuarioId, v.ObraId)).ToList();
    }

    // Primeira subida da tela unificada: quem recebia pelos perfis continua recebendo, agora visível e editável.
    // Roda uma vez por envio (marca DestinatariosIniciaisEm). A lista de presença já usava a tabela.
    public static async Task<int> SemearIniciaisAsync(IAppDbContext db, string? whatsAppAdministrador, CancellationToken ct)
    {
        var criados = 0;
        foreach (var tipo in new[] { TipoRelatorio.AvisoDocumentosVencidos, TipoRelatorio.AuditoriaAssinaturas, TipoRelatorio.DocumentoParaAssinar })
        {
            var c = await db.ConfiguracoesEnvioAgendado.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.Tipo == tipo, ct);
            if (c?.DestinatariosIniciaisEm is not null) continue;
            if (c is null)
            {
                c = new ConfiguracaoEnvioAgendado { Tipo = tipo, Ligado = EnviosAgendados.PadraoLigado(tipo) };
                db.ConfiguracoesEnvioAgendado.Add(c);
            }

            var linhas = await SugestaoAsync(db, tipo, ct);
            if (tipo != TipoRelatorio.AvisoDocumentosVencidos)
            {
                // Quem assina é escolhido pela função (técnico/engenheiro de segurança), como o aviso fazia até hoje.
                var obras = await db.Obras.IgnoreQueryFilters().AsNoTracking()
                    .Where(o => o.Ativo && o.Status != StatusObra.Concluida && o.Status != StatusObra.Encerrada)
                    .Select(o => o.Id).ToListAsync(ct);
                foreach (var obraId in obras)
                    foreach (var m in await EquipeWhatsApp.SegurancaDaObraAsync(db, obraId, ct))
                        linhas.Add((m.UsuarioId, m.PerfilNestaObra ? obraId : null));
            }
            if (tipo == TipoRelatorio.AuditoriaAssinaturas && TelefoneWhatsApp.Normalizar(whatsAppAdministrador ?? "") is { } admin)
            {
                var ids = await db.Usuarios.IgnoreQueryFilters().AsNoTracking()
                    .Where(u => u.Ativo && u.WhatsApp == admin).Select(u => u.Id).ToListAsync(ct);
                linhas.AddRange(ids.Select(id => (id, (Guid?)null)));
            }
            foreach (var (usuarioId, obraId) in linhas.Distinct())
                if (await AdicionarAsync(db, tipo, usuarioId, obraId, ct)) criados++;
            c.DestinatariosIniciaisEm = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
        }
        return criados;
    }
}

// ---- Comandos da tela ----

public record AdicionarDestinatarioEnvioCommand(TipoRelatorio Tipo, Guid UsuarioId, Guid? ObraId) : IRequest<Unit>;

public class AdicionarDestinatarioEnvioCommandHandler : IRequestHandler<AdicionarDestinatarioEnvioCommand, Unit>
{
    private readonly IAppDbContext _db;
    public AdicionarDestinatarioEnvioCommandHandler(IAppDbContext db) => _db = db;

    public async Task<Unit> Handle(AdicionarDestinatarioEnvioCommand r, CancellationToken ct)
    {
        if (!EnviosAgendados.Tipos.Contains(r.Tipo)) throw new InvalidOperationException("Este envio não existe.");
        if (!await _db.Usuarios.IgnoreQueryFilters().AnyAsync(u => u.Id == r.UsuarioId && u.Ativo && u.Status == StatusUsuario.Ativo, ct))
            throw new InvalidOperationException("Usuário não encontrado ou inativo.");
        if (r.ObraId is { } obraId && !await _db.Obras.IgnoreQueryFilters().AnyAsync(o => o.Id == obraId && o.Ativo, ct))
            throw new InvalidOperationException("Obra não encontrada.");
        await DestinatariosEnvio.AdicionarAsync(_db, r.Tipo, r.UsuarioId, r.ObraId, ct);
        await _db.SaveChangesAsync(ct);
        return Unit.Value;
    }
}

public record RemoverDestinatarioEnvioCommand(TipoRelatorio Tipo, Guid UsuarioId, Guid? ObraId) : IRequest<Unit>;

public class RemoverDestinatarioEnvioCommandHandler : IRequestHandler<RemoverDestinatarioEnvioCommand, Unit>
{
    private readonly IAppDbContext _db;
    public RemoverDestinatarioEnvioCommandHandler(IAppDbContext db) => _db = db;

    public async Task<Unit> Handle(RemoverDestinatarioEnvioCommand r, CancellationToken ct)
    {
        var linhas = await _db.DestinatariosRelatorio.IgnoreQueryFilters()
            .Where(x => x.Ativo && x.UsuarioId == r.UsuarioId && x.ObraId == r.ObraId).ToListAsync(ct);
        foreach (var d in linhas)
        {
            DestinatariosEnvio.Marcar(d, r.Tipo, false);
            if (DestinatariosEnvio.Vazio(d)) _db.DestinatariosRelatorio.Remove(d);
        }
        await _db.SaveChangesAsync(ct);
        return Unit.Value;
    }
}

public record SugerirDestinatariosEnvioCommand(TipoRelatorio Tipo) : IRequest<int>;

public class SugerirDestinatariosEnvioCommandHandler : IRequestHandler<SugerirDestinatariosEnvioCommand, int>
{
    private readonly IAppDbContext _db;
    public SugerirDestinatariosEnvioCommandHandler(IAppDbContext db) => _db = db;

    public async Task<int> Handle(SugerirDestinatariosEnvioCommand r, CancellationToken ct)
    {
        var criados = 0;
        foreach (var (usuarioId, obraId) in await DestinatariosEnvio.SugestaoAsync(_db, r.Tipo, ct))
            if (await DestinatariosEnvio.AdicionarAsync(_db, r.Tipo, usuarioId, obraId, ct)) criados++;
        if (criados > 0) await _db.SaveChangesAsync(ct);
        return criados;
    }
}

// Copiar de outro envio: soma as pessoas do outro envio, sem tirar ninguém.
public record CopiarDestinatariosEnvioCommand(TipoRelatorio Tipo, TipoRelatorio DeTipo) : IRequest<int>;

public class CopiarDestinatariosEnvioCommandHandler : IRequestHandler<CopiarDestinatariosEnvioCommand, int>
{
    private readonly IAppDbContext _db;
    public CopiarDestinatariosEnvioCommandHandler(IAppDbContext db) => _db = db;

    public async Task<int> Handle(CopiarDestinatariosEnvioCommand r, CancellationToken ct)
    {
        if (r.Tipo == r.DeTipo) return 0;
        var criados = 0;
        foreach (var (usuarioId, obraId) in await DestinatariosEnvio.LinhasAsync(_db, r.DeTipo, ct))
            if (await DestinatariosEnvio.AdicionarAsync(_db, r.Tipo, usuarioId, obraId, ct)) criados++;
        if (criados > 0) await _db.SaveChangesAsync(ct);
        return criados;
    }
}

// Pausa por obra (obra parada, férias coletivas da obra): vale para este envio ou, com TodosEnvios, para todos.
public record PausarObraEnvioCommand(TipoRelatorio Tipo, Guid ObraId, DateTime Ate, bool TodosEnvios, string? Nome) : IRequest<Unit>;

public class PausarObraEnvioCommandHandler : IRequestHandler<PausarObraEnvioCommand, Unit>
{
    private readonly IAppDbContext _db;
    public PausarObraEnvioCommandHandler(IAppDbContext db) => _db = db;

    public async Task<Unit> Handle(PausarObraEnvioCommand r, CancellationToken ct)
    {
        var hoje = FusoBrasilia.Agora().Date;
        if (r.Ate.Date < hoje) throw new InvalidOperationException("Escolha uma data a partir de hoje.");
        var tipos = r.TodosEnvios ? EnviosAgendados.Tipos : new[] { r.Tipo };
        var existentes = await _db.PausasEnvioObra.IgnoreQueryFilters().Where(p => p.ObraId == r.ObraId && tipos.Contains(p.Tipo)).ToListAsync(ct);
        foreach (var tipo in tipos)
        {
            var p = existentes.FirstOrDefault(x => x.Tipo == tipo);
            if (p is null)
            {
                p = new PausaEnvioObra { Tipo = tipo, ObraId = r.ObraId };
                _db.PausasEnvioObra.Add(p);
            }
            p.Ativo = true;
            p.PausadoDe = hoje;
            p.PausadoAte = r.Ate.Date;
            p.AlteradoPorNome = string.IsNullOrWhiteSpace(r.Nome) ? "Administração" : r.Nome.Trim();
        }
        await _db.SaveChangesAsync(ct);
        return Unit.Value;
    }
}

public record TirarPausaObraEnvioCommand(TipoRelatorio Tipo, Guid ObraId, bool TodosEnvios) : IRequest<Unit>;

public class TirarPausaObraEnvioCommandHandler : IRequestHandler<TirarPausaObraEnvioCommand, Unit>
{
    private readonly IAppDbContext _db;
    public TirarPausaObraEnvioCommandHandler(IAppDbContext db) => _db = db;

    public async Task<Unit> Handle(TirarPausaObraEnvioCommand r, CancellationToken ct)
    {
        var pausas = await _db.PausasEnvioObra.IgnoreQueryFilters()
            .Where(p => p.Ativo && p.ObraId == r.ObraId && (r.TodosEnvios || p.Tipo == r.Tipo)).ToListAsync(ct);
        foreach (var p in pausas) p.Ativo = false;
        await _db.SaveChangesAsync(ct);
        return Unit.Value;
    }
}

// ---- Ver como chega ----

public record PreviaEnvioDto(string Titulo, string Texto, string? ImagemBase64, string? Botao, string? Aviso);

public record PreviaEnvioQuery(TipoRelatorio Tipo) : IRequest<PreviaEnvioDto>;

public class PreviaEnvioQueryHandler : IRequestHandler<PreviaEnvioQuery, PreviaEnvioDto>
{
    private const string RodapeLista = "Relatório operacional de Segurança do Trabalho, enviado automaticamente pelo SST-APP.";
    private const string RodapeAuditoria = "Controle interno de documentos de Segurança do Trabalho, enviado automaticamente pelo SST-APP.";

    private readonly IAppDbContext _db;
    private readonly Auditoria.IImagemAuditoriaAssinaturasService _imagemAuditoria;
    private readonly IEnumerable<IAlertaOrigemProvider> _providers;
    private readonly Microsoft.Extensions.Options.IOptions<Auditoria.AuditoriaAssinaturasOpcoes> _auditoria;

    public PreviaEnvioQueryHandler(IAppDbContext db, Auditoria.IImagemAuditoriaAssinaturasService imagemAuditoria,
        IEnumerable<IAlertaOrigemProvider> providers, Microsoft.Extensions.Options.IOptions<Auditoria.AuditoriaAssinaturasOpcoes> auditoria)
    {
        _db = db; _imagemAuditoria = imagemAuditoria; _providers = providers; _auditoria = auditoria;
    }

    public async Task<PreviaEnvioDto> Handle(PreviaEnvioQuery r, CancellationToken ct)
    {
        var agora = FusoBrasilia.Agora();
        switch (r.Tipo)
        {
            case TipoRelatorio.ListaPresencaDds:
            {
                var rel = await _db.RelatoriosGerados.IgnoreQueryFilters().AsNoTracking()
                    .Where(x => x.Tipo == TipoRelatorio.ListaPresencaDds).OrderByDescending(x => x.GeradoEm).FirstOrDefaultAsync(ct);
                if (rel is null)
                    return new("Lista de presença do DDS", "Ainda não há lista de presença gerada.", null, null, null);
                var obra = rel.ObraId is { } oid
                    ? await _db.Obras.IgnoreQueryFilters().Where(o => o.Id == oid).Select(o => o.Nome).FirstOrDefaultAsync(ct) ?? "Obra"
                    : "Todas as obras";
                var data = (rel.PeriodoInicio ?? rel.GeradoEm).ToString("dd/MM/yyyy", System.Globalization.CultureInfo.InvariantCulture);
                var texto = $"Lista de presença do DDS da obra {obra} de {data}.\n\n{PublicadorRelatorioService.ResumoParaWhatsApp(rel.Resumo)}\n\n{RodapeLista}";
                return new("Lista de presença do DDS", texto, Convert.ToBase64String(rel.Imagem), null,
                    rel.Pdf is { Length: > 0 } ? "Em seguida chega o PDF da lista. Exemplo com a última lista gerada." : "Exemplo com a última lista gerada.");
            }
            case TipoRelatorio.AuditoriaAssinaturas:
            {
                var pendencias = await Auditoria.ConsultarPendenciasAssinatura.ExecutarAsync(_db, agora.Date, _auditoria.Value.ObrasIgnoradas, ct);
                if (pendencias.Count == 0)
                    return new("Assinaturas pendentes", "Nenhuma assinatura pendente agora: hoje nada seria enviado.", null, null, null);
                var dados = new Auditoria.AuditoriaAssinaturasDados(agora.Date, pendencias, agora);
                var texto = $"Relatório de auditoria do G-SST de {agora:dd/MM/yyyy}: {dados.Total} assinaturas pendentes em {dados.Obras} obras.\n\n{RodapeAuditoria}";
                return new("Assinaturas pendentes", texto, Convert.ToBase64String(_imagemAuditoria.Gerar(dados)), null,
                    "Situação de agora, com todas as obras. Cada pessoa recebe só as obras dela.");
            }
            case TipoRelatorio.AvisoDocumentosVencidos:
            {
                var itens = await EnviarAvisoDocumentosVencidosCommandHandler.ListarItensVencidosAsync(_db, _providers, agora.Date, ct);
                if (itens.Count == 0)
                    return new("Itens vencidos das obras", "Nenhum item vencido agora: hoje nada seria enviado.", null, null, null);
                var ordenados = itens.OrderByDescending(d => d.DiasVencido).ToList();
                var linhas = string.Join("\n", ordenados.Take(8).Select(i => $"• {i.Categoria}: {i.Descricao} ({i.ObraNome}, há {i.DiasVencido} dia(s))"));
                var resto = ordenados.Count > 8 ? $"\n… e mais {ordenados.Count - 8} item(ns)." : "";
                return new(EnviarAvisoDocumentosVencidosCommandHandler.Assunto(ordenados),
                    $"{EnviarAvisoDocumentosVencidosCommandHandler.ResumoPorCategoria(ordenados)}\n\n{linhas}{resto}", null, null,
                    "Chega por e-mail e no sininho. O e-mail traz a tabela completa; cada pessoa recebe só as obras dela.");
            }
            default:
                return new("Documento para assinar",
                    "Olá, [nome]. Há um documento de Segurança do Trabalho aguardando sua assinatura: Inspeção – [obra]. Acesse pelo botão abaixo para assinar.",
                    null, "Assinar documento", null);
        }
    }
}

// ---- Aviso de falha ----

// Se um envio não sair (ou a Meta avisar depois que não chegou), o Administrador é avisado na hora: sininho e WhatsApp.
// Nunca derruba quem chamou.
public interface IAvisoFalhaEnvio
{
    Task AvisarAsync(TipoRelatorio tipo, IReadOnlyList<string> falhas, CancellationToken ct = default);
}

public interface IImagemAvisoFalhaService
{
    byte[] Gerar(string titulo, IReadOnlyList<string> linhas, DateTime geradoEm);
}

public class AvisoFalhaEnvioService : IAvisoFalhaEnvio
{
    private readonly IAppDbContext _db;
    private readonly INotificacaoTeamsService _sininho;
    private readonly ILogger<AvisoFalhaEnvioService> _logger;
    private readonly IWhatsAppService? _whatsapp;
    private readonly IImagemAvisoFalhaService? _imagem;

    public AvisoFalhaEnvioService(IAppDbContext db, INotificacaoTeamsService sininho, ILogger<AvisoFalhaEnvioService> logger,
        IWhatsAppService? whatsapp = null, IImagemAvisoFalhaService? imagem = null)
    {
        _db = db; _sininho = sininho; _logger = logger; _whatsapp = whatsapp; _imagem = imagem;
    }

    public async Task AvisarAsync(TipoRelatorio tipo, IReadOnlyList<string> falhas, CancellationToken ct = default)
    {
        if (falhas.Count == 0) return;
        try
        {
            if (!(await EnviosAgendados.ObterRegraAsync(_db, tipo, ct)).AvisarFalha) return;
            var titulo = $"Falha no envio: {EnviosAgendados.Nome(tipo)}";
            var texto = string.Join(" · ", falhas.Take(10)) + (falhas.Count > 10 ? $" · e mais {falhas.Count - 10}." : "");
            var admins = await _db.UsuariosPerfilObra.IgnoreQueryFilters().AsNoTracking()
                .Where(v => v.Ativo && v.PerfilAcesso!.Tipo == TipoPerfilAcesso.Administrador
                    && v.Usuario!.Ativo && v.Usuario.Status == StatusUsuario.Ativo)
                .Select(v => new { v.UsuarioId, v.Usuario!.WhatsApp, v.Usuario.ConsentimentoWhatsAppEm })
                .Distinct().ToListAsync(ct);

            foreach (var a in admins.DistinctBy(a => a.UsuarioId))
            {
                try { await _sininho.EnviarAsync(a.UsuarioId, titulo, texto, ct); }
                catch (Exception ex) { _logger.LogWarning(ex, "Aviso de falha: sininho não saiu para {Usuario}.", a.UsuarioId); }
            }

            var numeros = admins.Where(a => a.WhatsApp != null && a.ConsentimentoWhatsAppEm != null).Select(a => a.WhatsApp!).Distinct().ToList();
            if (numeros.Count == 0 || _whatsapp is not { Configurado: true } || _imagem is null) return;
            var midia = await _whatsapp.EnviarMidiaAsync(_imagem.Gerar(titulo, falhas.Take(12).ToList(), FusoBrasilia.Agora()),
                "image/png", "falha-envio.png", ct);
            foreach (var numero in numeros)
            {
                try
                {
                    await _whatsapp.EnviarModeloAsync(new MensagemModeloWhatsApp(numero, PublicadorRelatorioService.ModeloWhatsAppRelatorio,
                        new[] { PublicadorRelatorioService.ResumoParaWhatsApp($"{titulo}. {texto}") }, TipoCabecalhoWhatsApp.Imagem, midia), ct);
                }
                catch (Exception ex) { _logger.LogWarning(ex, "Aviso de falha: WhatsApp não saiu para o Administrador."); }
            }
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            _logger.LogWarning(ex, "Aviso de falha de envio ({Tipo}) não saiu.", tipo);
        }
    }
}
