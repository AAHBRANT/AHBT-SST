using AAHBRANT.SST.Application.Common;
using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AAHBRANT.SST.Application.Relatorios;

public record NovoRelatorio(
    TipoRelatorio Tipo,
    Guid? ObraId,
    string ChaveUnica,
    string Titulo,
    string Resumo,
    byte[] Imagem,
    byte[]? Pdf,
    string? PdfNome,
    Guid? ReferenciaId,
    DateTime? PeriodoInicio,
    DateTime? PeriodoFim);

// Guarda o relatório e o entrega: WhatsApp (canal principal), sininho do Teams e Telegram para os destinatários
// cadastrados. Cada relatório sai uma única vez (ChaveUnica). Nenhuma falha de entrega derruba o processo: o
// resultado de cada canal fica registrado em RelatorioEnvio.
public interface IPublicadorRelatorio
{
    // Devolve o Id do relatório, ou null se esse relatório já tinha sido publicado antes.
    Task<Guid?> PublicarAsync(NovoRelatorio relatorio, CancellationToken ct = default);
}

public class PublicadorRelatorioService : IPublicadorRelatorio
{
    private const int TamanhoMaximoErro = 500;

    private readonly IAppDbContext _db;
    private readonly ITelegramResumoService _telegram;
    private readonly INotificacaoTeamsService _sininho;
    private readonly ILogger<PublicadorRelatorioService> _logger;
    private readonly IWhatsAppService? _whatsapp;
    private readonly IAvisoFalhaEnvio? _avisoFalha;

    public const string ModeloWhatsAppListaPresenca = "relatorio_sst_imagem_v2";
    public const string ModeloWhatsAppPdf = "relatorio_sst_pdf";
    // Boletim semanal e ocorrência: "Relatório SST-APP: {{1}}" com a imagem no cabeçalho.
    public const string ModeloWhatsAppRelatorio = "relatorio_sst_imagem";
    // Corpo do modelo tem ~150 caracteres fixos; a Meta limita o corpo inteiro a 1024.
    public const int LimiteResumoWhatsApp = 850;

    public PublicadorRelatorioService(
        IAppDbContext db,
        ITelegramResumoService telegram,
        INotificacaoTeamsService sininho,
        ILogger<PublicadorRelatorioService> logger,
        IWhatsAppService? whatsapp = null,
        IAvisoFalhaEnvio? avisoFalha = null)
    {
        _avisoFalha = avisoFalha;
        _db = db;
        _telegram = telegram;
        _sininho = sininho;
        _logger = logger;
        _whatsapp = whatsapp;
    }

    public async Task<Guid?> PublicarAsync(NovoRelatorio r, CancellationToken ct = default)
    {
        if (await _db.RelatoriosGerados.IgnoreQueryFilters().AnyAsync(x => x.ChaveUnica == r.ChaveUnica, ct))
            return null;

        var relatorio = new RelatorioGerado
        {
            Tipo = r.Tipo,
            ObraId = r.ObraId,
            ChaveUnica = r.ChaveUnica,
            Titulo = r.Titulo,
            Resumo = r.Resumo,
            Imagem = r.Imagem,
            Pdf = r.Pdf,
            PdfNome = r.PdfNome,
            ReferenciaId = r.ReferenciaId,
            PeriodoInicio = r.PeriodoInicio,
            PeriodoFim = r.PeriodoFim,
            GeradoEm = DateTime.UtcNow,
        };
        _db.RelatoriosGerados.Add(relatorio);
        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // Outra instância publicou o mesmo relatório entre a checagem e a gravação. Tira a entidade do rastreamento:
            // senão o próximo SaveChanges da rodada (o próximo DDS, no mesmo contexto) tentaria gravá-la de novo.
            _db.RelatoriosGerados.Entry(relatorio).State = EntityState.Detached;
            return null;
        }

        // Canais e pausa por obra escolhidos em Envios automáticos (10/12/2026).
        var regra = await EnviosAgendados.ObterRegraAsync(_db, r.Tipo, ct);
        if (await DestinatariosEnvio.ObraPausadaAsync(_db, r.Tipo, r.ObraId, FusoBrasilia.Agora(), ct))
            return relatorio.Id;

        var envios = new List<RelatorioEnvio>();
        // WhatsApp é o canal principal (regra de 10/12/2026): sai primeiro.
        if (regra.Canal(CanaisEnvio.WhatsApp)) await EntregarNoWhatsAppAsync(relatorio, envios, ct);
        if (regra.Canal(CanaisEnvio.Sininho)) await EntregarNoSininhoAsync(relatorio, envios, ct);
        if (regra.Canal(CanaisEnvio.Telegram)) await EntregarNoTelegramAsync(relatorio, envios, ct);

        _db.RelatorioEnvios.AddRange(envios);
        await _db.SaveChangesAsync(ct);

        var falhas = envios.Where(e => !e.Sucesso).Select(e => $"{relatorio.Titulo}: {e.Canal} — {e.Erro}").ToList();
        if (falhas.Count > 0 && _avisoFalha is not null) await _avisoFalha.AvisarAsync(r.Tipo, falhas, ct);
        return relatorio.Id;
    }

    // WhatsApp, canal principal (10/12/2026): a mesma imagem e o mesmo resumo do Telegram, para os destinatários
    // do relatório (Administração › Destinatários) que têm WhatsApp e autorização LGPD no perfil de usuário.
    // Lista de presença: modelo com obra e data; boletim e ocorrência: modelo de relatório genérico. PDF em seguida.
    private async Task EntregarNoWhatsAppAsync(RelatorioGerado r, List<RelatorioEnvio> envios, CancellationToken ct)
    {
        if (_whatsapp is not { Configurado: true }) return;
        if (r.Tipo is not (TipoRelatorio.ListaPresencaDds or TipoRelatorio.BoletimSemanal or TipoRelatorio.Ocorrencia)) return;

        List<(Guid UsuarioId, string Nome, string WhatsApp)> contatos;
        string obraNome;
        try
        {
            var ids = await ObterDestinatariosAsync(r, ct);
            if (ids.Count == 0) return;
            contatos = (await _db.Usuarios.IgnoreQueryFilters()
                    .Where(u => ids.Contains(u.Id) && u.Ativo && u.WhatsApp != null && u.ConsentimentoWhatsAppEm != null)
                    .Select(u => new { u.Id, u.Nome, u.WhatsApp })
                    .ToListAsync(ct))
                .DistinctBy(u => u.WhatsApp)
                .Select(u => (u.Id, u.Nome, u.WhatsApp!)).ToList();
            if (contatos.Count == 0) return;
            obraNome = r.ObraId is { } obraId
                ? await _db.Obras.IgnoreQueryFilters().Where(o => o.Id == obraId).Select(o => o.Nome).FirstOrDefaultAsync(ct) ?? "Obra"
                : "Todas as obras";
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Falha ao listar os destinatários de WhatsApp do relatório {Chave}.", r.ChaveUnica);
            envios.Add(Envio(r, CanalEnvioRelatorio.WhatsApp, null, false, ex.Message));
            return;
        }

        string imagemId, pdfId = string.Empty;
        try
        {
            imagemId = await _whatsapp.EnviarMidiaAsync(r.Imagem, "image/png", "relatorio.png", ct);
            if (r.Pdf is { Length: > 0 } pdf)
                pdfId = await _whatsapp.EnviarMidiaAsync(pdf, "application/pdf", r.PdfNome ?? "relatorio.pdf", ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Falha ao subir a imagem do relatório {Chave} para o WhatsApp.", r.ChaveUnica);
            envios.Add(Envio(r, CanalEnvioRelatorio.WhatsApp, null, false, ex.Message));
            return;
        }

        var data = (r.PeriodoInicio ?? r.GeradoEm).ToString("dd/MM/yyyy", System.Globalization.CultureInfo.InvariantCulture);
        var resumo = ResumoParaWhatsApp(r.Resumo);
        foreach (var (usuarioId, nome, numero) in contatos)
        {
            try
            {
                var mensagem = r.Tipo == TipoRelatorio.ListaPresencaDds
                    ? new MensagemModeloWhatsApp(numero, ModeloWhatsAppListaPresenca, new[] { obraNome, data, resumo },
                        TipoCabecalhoWhatsApp.Imagem, imagemId)
                    : new MensagemModeloWhatsApp(numero, ModeloWhatsAppRelatorio, new[] { ResumoParaWhatsApp($"{r.Titulo}. {r.Resumo}") },
                        TipoCabecalhoWhatsApp.Imagem, imagemId);
                var mensagemId = await _whatsapp.EnviarModeloAsync(mensagem, ct);
                if (pdfId.Length > 0)
                    await _whatsapp.EnviarModeloAsync(new MensagemModeloWhatsApp(numero, ModeloWhatsAppPdf,
                        new[] { r.Titulo }, TipoCabecalhoWhatsApp.Documento, pdfId, r.PdfNome ?? "relatorio.pdf"), ct);
                var ok = Envio(r, CanalEnvioRelatorio.WhatsApp, usuarioId, true, $"Para {nome} ({Mascarar(numero)}).");
                ok.MensagemId = string.IsNullOrWhiteSpace(mensagemId) ? null : mensagemId;
                envios.Add(ok);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Falha ao entregar o relatório {Chave} no WhatsApp de {Nome}.", r.ChaveUnica, nome);
                envios.Add(Envio(r, CanalEnvioRelatorio.WhatsApp, usuarioId, false, $"Para {nome} ({Mascarar(numero)}): {ex.Message}"));
            }
        }
    }

    // Mesma regra do Telegram: se passar do limite, corta o começo, para o trecho do ponto (no fim) nunca sumir.
    public static string ResumoParaWhatsApp(string resumo) =>
        resumo.Length <= LimiteResumoWhatsApp ? resumo : "…" + resumo[^(LimiteResumoWhatsApp - 1)..];

    private static string Mascarar(string numero) => numero.Length <= 4 ? "****" : "****" + numero[^4..];

    private async Task EntregarNoTelegramAsync(RelatorioGerado r, List<RelatorioEnvio> envios, CancellationToken ct)
    {
        try
        {
            var imagemOk = await _telegram.EnviarImagemAsync(r.Imagem, r.Resumo, ct);
            if (!imagemOk)
            {
                // Sem a imagem, o resumo chega em texto: o aviso nunca deixa de chegar.
                await _telegram.EnviarAsync(r.Resumo, ct);
            }
            if (r.Pdf is { Length: > 0 } pdf)
                await _telegram.EnviarDocumentoAsync(pdf, r.PdfNome ?? "relatorio.pdf", "Detalhe em PDF", ct);
            envios.Add(Envio(r, CanalEnvioRelatorio.Telegram, null, true, imagemOk ? null : "Imagem recusada; enviado em texto."));
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Falha ao entregar o relatório {Chave} no Telegram.", r.ChaveUnica);
            envios.Add(Envio(r, CanalEnvioRelatorio.Telegram, null, false, ex.Message));
        }
    }

    private async Task EntregarNoSininhoAsync(RelatorioGerado r, List<RelatorioEnvio> envios, CancellationToken ct)
    {
        List<Guid> usuarios;
        try
        {
            usuarios = await ObterDestinatariosAsync(r, ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Falha ao listar os destinatários do relatório {Chave}.", r.ChaveUnica);
            envios.Add(Envio(r, CanalEnvioRelatorio.Sininho, null, false, ex.Message));
            return;
        }

        foreach (var usuarioId in usuarios)
        {
            try
            {
                await _sininho.EnviarAsync(usuarioId, r.Titulo, r.Resumo, ct);
                envios.Add(Envio(r, CanalEnvioRelatorio.Sininho, usuarioId, true, null));
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Falha ao avisar o usuário {UsuarioId} sobre o relatório {Chave}.", usuarioId, r.ChaveUnica);
                envios.Add(Envio(r, CanalEnvioRelatorio.Sininho, usuarioId, false, ex.Message));
            }
        }
    }

    private async Task<List<Guid>> ObterDestinatariosAsync(RelatorioGerado r, CancellationToken ct)
    {
        var candidatos = DestinatariosEnvio.Filtrar(
            _db.DestinatariosRelatorio.Where(d => r.ObraId == null ? d.ObraId == null : (d.ObraId == null || d.ObraId == r.ObraId)), r.Tipo);
        var ids = await candidatos.Select(d => d.UsuarioId).Distinct().ToListAsync(ct);
        if (ids.Count == 0) return ids;
        return await _db.Usuarios.Where(u => ids.Contains(u.Id) && u.Status == StatusUsuario.Ativo).Select(u => u.Id).ToListAsync(ct);
    }

    private static RelatorioEnvio Envio(RelatorioGerado r, CanalEnvioRelatorio canal, Guid? usuarioId, bool sucesso, string? erro) => new()
    {
        RelatorioGeradoId = r.Id,
        Canal = canal,
        UsuarioId = usuarioId,
        Sucesso = sucesso,
        Erro = erro is { Length: > TamanhoMaximoErro } ? erro[..TamanhoMaximoErro] : erro,
    };
}
