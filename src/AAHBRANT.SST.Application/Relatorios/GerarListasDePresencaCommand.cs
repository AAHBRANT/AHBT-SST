using AAHBRANT.SST.Application.Common;
using System.Globalization;
using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Application.Dds.Queries;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using DdsEntidade = AAHBRANT.SST.Domain.Entidades.Dds;

namespace AAHBRANT.SST.Application.Relatorios;

// Quando a lista de presença de um DDS sai.
// Diario: disparo das 08:00 (regra original), sem confronto com o ponto.
// AposFechamento: só com RelatorioPresenca:ConfrontoPonto ligado E grupo de Telegram dedicado; cada DDS fechado sai
// quando agora >= EncerradoEm + AtrasoMinutosAposFechamento, já com o confronto do ponto. Roda a cada chamada do Worker.
public enum GatilhoListaPresenca
{
    Diario = 0,
    AposFechamento = 1
}

// Gera e publica a lista de presença de todo DDS encerrado ainda não informado (um relatório por DDS, uma vez só:
// ChaveUnica "dds:{id}"). "A partir de agora": só considera DDS a partir do dia anterior ao primeiro disparo, para
// o histórico antigo não inundar o Telegram. Com o confronto ativo (flag ligada e grupo dedicado), os DDS com
// EncerradoEm (fechados a partir do InicioEm) saem pelo gatilho AposFechamento e o Diario fica com os demais e com os
// que passaram da JanelaDiasGatilho sem sair (sem confronto). Devolve quantos foram publicados.
public record GerarListasDePresencaCommand(DateTime? AgoraBrasilia = null, GatilhoListaPresenca Gatilho = GatilhoListaPresenca.Diario)
    : IRequest<int>;

public class GerarListasDePresencaCommandHandler : IRequestHandler<GerarListasDePresencaCommand, int>
{
    private readonly IAppDbContext _db;
    private readonly IMediator _mediator;
    private readonly IImagemListaPresencaService _imagem;
    private readonly IPublicadorRelatorio _publicador;
    private readonly IPontoGrhClient _pontoGrh;
    private readonly ICpfHashService _cpfHash;
    private readonly ITelegramResumoService _telegram;
    private readonly ConfrontoPontoOpcoes _confronto;
    private readonly ControleFalhasListaPresenca _falhas;
    private readonly ILogger<GerarListasDePresencaCommandHandler> _logger;

    public GerarListasDePresencaCommandHandler(
        IAppDbContext db,
        IMediator mediator,
        IImagemListaPresencaService imagem,
        IPublicadorRelatorio publicador,
        IPontoGrhClient pontoGrh,
        ICpfHashService cpfHash,
        ITelegramResumoService telegram,
        IOptions<ConfrontoPontoOpcoes> confronto,
        ControleFalhasListaPresenca falhas,
        ILogger<GerarListasDePresencaCommandHandler> logger)
    {
        _db = db;
        _mediator = mediator;
        _imagem = imagem;
        _publicador = publicador;
        _pontoGrh = pontoGrh;
        _cpfHash = cpfHash;
        _telegram = telegram;
        _confronto = confronto.Value;
        _falhas = falhas;
        _logger = logger;
    }

    public static string ChaveDoDds(Guid ddsId) => $"dds:{ddsId}";

    private sealed record Candidato(Guid Id, DateTime? Fechado, Guid ObraId, DateTime Data);

    public async Task<int> Handle(GerarListasDePresencaCommand request, CancellationToken ct)
    {
        var agora = request.AgoraBrasilia ?? FusoBrasilia.Agora();
        // Listas nominais do ponto só vão para um grupo de Telegram dedicado. Sem ele, o confronto vale como
        // DESLIGADO: nada de gatilho novo, nada de leitor de ponto, lista às 08:00 como antes.
        var confrontoLigado = _confronto.AtivoEm(agora);
        var confrontoAtivo = confrontoLigado && _telegram.DestinoDedicadoParaResumo;
        var aposFechamento = request.Gatilho == GatilhoListaPresenca.AposFechamento;
        if (aposFechamento && !confrontoAtivo)
        {
            // O ExecutarRelatoriosAgendadosCommand nem chama este gatilho sem grupo dedicado (e registra o aviso
            // uma vez por rodada); aqui só cobre uma chamada direta.
            if (confrontoLigado) _logger.LogWarning(ConfrontoPontoOpcoes.AvisoSemGrupoDedicado);
            return 0;
        }

        var primeiraExecucao = await _db.ExecucoesRelatorioAgendado
            .Where(e => e.Tipo == TipoRelatorio.ListaPresencaDds)
            .MinAsync(e => (DateTime?)e.Data, ct);
        var corte = (primeiraExecucao ?? agora.Date).AddDays(-1);

        var consulta = _db.Dds.Where(d => d.Status == StatusDds.Concluido && !d.SemExpediente && d.Data >= corte);
        if (aposFechamento) consulta = FiltrarPendentesDoGatilhoNovo(_db, consulta, agora, _confronto);
        var lidos = await consulta
            .OrderBy(d => d.Data)
            .ThenBy(d => d.EncerradoEm)
            .Select(d => new { d.Id, d.EncerradoEm, d.ObraId, d.Data })
            .ToListAsync(ct);

        var inicioDaJanela = agora - _confronto.JanelaGatilho;
        var candidatos = lidos
            .Select(d => new Candidato(d.Id, d.EncerradoEm is { } enc ? FusoBrasilia.ParaBrasilia(enc) : null, d.ObraId, d.Data))
            .Where(d =>
            {
                // Com o confronto desligado (ou sem grupo dedicado), nada muda: todo DDS segue o disparo diário.
                if (!confrontoAtivo) return true;
                var doGatilhoNovo = _confronto.UsaGatilhoAposFechamento(d.Fechado);
                if (aposFechamento) return doGatilhoNovo && agora >= d.Fechado!.Value + _confronto.Atraso;
                // Diário: os DDS da regra antiga e os do gatilho novo que passaram da janela sem sair (nunca órfãos).
                return !doGatilhoNovo || d.Fechado!.Value < inicioDaJanela;
            })
            .ToList();
        if (candidatos.Count == 0) return 0;

        var chaves = candidatos.Select(d => ChaveDoDds(d.Id)).ToList();
        var jaPublicados = (await _db.RelatoriosGerados.IgnoreQueryFilters()
                .Where(r => chaves.Contains(r.ChaveUnica)).Select(r => r.ChaveUnica).ToListAsync(ct))
            .ToHashSet();
        var pendentes = candidatos.Where(d => !jaPublicados.Contains(ChaveDoDds(d.Id))).ToList();
        if (pendentes.Count == 0) return 0;

        if (!aposFechamento && confrontoAtivo)
        {
            foreach (var orfao in pendentes.Where(d => _confronto.UsaGatilhoAposFechamento(d.Fechado)))
                _logger.LogWarning("Lista de presença do DDS {DdsId} não saiu pelo gatilho após o fechamento em {Dias} dia(s): " +
                    "vai pelo disparo diário, sem o confronto do ponto.", orfao.Id, _confronto.JanelaGatilho.Days);
        }

        // Uma leitura do ponto por data nesta rodada, compartilhada entre os DDS.
        var leitorPonto = aposFechamento ? new LeitorPontoDoDia(_pontoGrh, _cpfHash, _db, _logger) : null;
        var emAndamento = aposFechamento ? await ContarDdsEmAndamentoAsync(pendentes, ct) : null;

        var publicados = 0;
        foreach (var dds in pendentes)
        {
            try
            {
                var irmaosAbertos = emAndamento?.GetValueOrDefault((dds.ObraId, dds.Data.Date)) ?? 0;
                var publicou = leitorPonto is null
                    ? await PublicarSemConfrontoAsync(dds.Id, ct)
                    : await PublicarComConfrontoAsync(dds, agora, leitorPonto, irmaosAbertos, ct);
                if (publicou) publicados++;
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                // Um DDS com problema não impede os outros; ele é tentado de novo no próximo disparo.
                _logger.LogError(ex, "Falha ao gerar a lista de presença do DDS {DdsId}.", dds.Id);
            }
        }
        return publicados;
    }

    // Gatilho "após o fechamento" (roda a cada 5 minutos): tudo o que dá para decidir no banco é filtrado no SQL,
    // para a rodada trazer só DDS pendentes. Público e estático para o teste que confere a tradução para SQL Server
    // (ToQueryString), já que os demais testes usam o EF InMemory, que não traduz nada.
    public static IQueryable<DdsEntidade> FiltrarPendentesDoGatilhoNovo(
        IAppDbContext db, IQueryable<DdsEntidade> consulta, DateTime agora, ConfrontoPontoOpcoes confronto)
    {
        var fechadoAteUtc = FusoBrasilia.ParaUtc(agora - confronto.Atraso);
        var fechadoDesdeUtc = FusoBrasilia.ParaUtc(agora - confronto.JanelaGatilho);
        // Fechados até aqui já esgotaram a espera máxima pelo ponto: saem mesmo com DDS irmão aberto.
        var esperaEsgotadaAteUtc = FusoBrasilia.ParaUtc(agora - confronto.Atraso - confronto.EsperaMaximaPonto);
        const string entidadeDds = nameof(Domain.Entidades.Dds);

        return consulta.Where(d => d.EncerradoEm != null
            && d.EncerradoEm <= fechadoAteUtc
            && d.EncerradoEm >= fechadoDesdeUtc
            // Já publicado. É só pré-filtro: a checagem exata (sem filtro global) é feita depois, pela ChaveUnica.
            && !db.RelatoriosGerados.Any(r => r.ChaveUnica == ("dds:" + d.Id.ToString()).ToLower())
            // Vários DDS na mesma obra e dia: dentro da espera máxima, a lista espera todos estarem concluídos. DDS
            // excluído não conta (o filtro global de Dds já descarta Ativo=false; StatusDds não tem "cancelado").
            // Passada a espera, sai mesmo com um irmão aberto (com a contagem na legenda): nunca fica presa.
            // Obs.: o prazo conta a partir do EncerradoEm DESTE DDS. Se o irmão for concluído depois desse prazo, a
            // lista sai na rodada seguinte, mesmo com o ponto indisponível (com o aviso). Comportamento aceito.
            && (d.EncerradoEm <= esperaEsgotadaAteUtc
                || !db.Dds.Any(o => o.ObraId == d.ObraId && o.Data >= d.Data.Date && o.Data < d.Data.Date.AddDays(1)
                    && o.Status != StatusDds.Concluido))
            // Só DDS com alguém na lista além do responsável: um DDS vazio nunca é publicado e seria reavaliado
            // (e o ponto relido) a cada 5 minutos.
            // ATENÇÃO: espelha a regra de ObterDdsDetalheQuery (participante ativo, selecionado, ou assinatura em
            // documento não cancelado; o trabalhador do responsável não conta). As duas regras devem evoluir juntas.
            && (db.DdsParticipantes.Any(p => p.DdsId == d.Id && p.Ativo
                    && !db.Usuarios.Any(u => u.Id == d.ResponsavelUsuarioId && u.TrabalhadorId == p.TrabalhadorId))
                || db.DdsFuncionariosSelecionados.Any(s => s.DdsId == d.Id
                    && !db.Usuarios.Any(u => u.Id == d.ResponsavelUsuarioId && u.TrabalhadorId == s.TrabalhadorId))
                || db.DocumentoSignatarios.Any(s => s.Ativo
                    && s.DocumentoAssinatura!.EntidadeTipo == entidadeDds
                    && s.DocumentoAssinatura.EntidadeId == d.Id
                    && s.DocumentoAssinatura.Status != StatusDocumentoAssinatura.Cancelado
                    && !db.Usuarios.Any(u => u.Id == d.ResponsavelUsuarioId && u.TrabalhadorId == s.TrabalhadorId))));
    }

    // DDS ainda não concluídos por obra e dia dos pendentes (mesma regra do pré-filtro), numa consulta só.
    public static IQueryable<DdsEntidade> ConsultarDdsEmAndamento(IAppDbContext db, IReadOnlyCollection<Guid> obras, DateTime desde, DateTime ate) =>
        db.Dds.Where(o => obras.Contains(o.ObraId) && o.Data >= desde && o.Data < ate && o.Status != StatusDds.Concluido);

    private async Task<Dictionary<(Guid ObraId, DateTime Dia), int>> ContarDdsEmAndamentoAsync(List<Candidato> pendentes, CancellationToken ct)
    {
        var obras = pendentes.Select(p => p.ObraId).Distinct().ToList();
        var desde = pendentes.Min(p => p.Data.Date);
        var ate = pendentes.Max(p => p.Data.Date).AddDays(1);
        var abertos = await ConsultarDdsEmAndamento(_db, obras, desde, ate)
            .Select(o => new { o.ObraId, o.Data })
            .ToListAsync(ct);
        return abertos.GroupBy(o => (o.ObraId, o.Data.Date)).ToDictionary(g => g.Key, g => g.Count());
    }

    // Disparo diário: exatamente a montagem de antes (lista, imagem, PDF), sem confronto.
    private async Task<bool> PublicarSemConfrontoAsync(Guid ddsId, CancellationToken ct)
    {
        var dados = await _mediator.Send(new ConstruirListaPresencaQuery(ddsId), ct);
        if (dados is null || dados.Total == 0) return false;
        return await MontarEPublicarAsync(ddsId, dados, ct);
    }

    // Gatilho "após o fechamento". Ordem: a parte base da lista (detalhe, presentes, ausentes) é montada dentro da
    // ConstruirListaPresencaQuery ANTES da leitura do ponto, então uma falha ali não chega a ler o G-RH. A imagem e o
    // PDF ficam depois da decisão de adiar de propósito: o PDF carrega as fotos do DDS e seria regerado a cada 5
    // minutos durante a espera pelo ponto. Falhas depois da leitura do ponto ficam contidas por:
    // - ControleFalhasListaPresenca: no máximo MaximoFalhasPorHora tentativas com o confronto por DDS por hora;
    // - passada a espera máxima, uma falha com o confronto vira, na mesma rodada, UMA tentativa sem o confronto
    //   (publica com o aviso "confronto indisponível") em vez de repetir até sair da janela.
    private async Task<bool> PublicarComConfrontoAsync(Candidato dds, DateTime agora, LeitorPontoDoDia leitorPonto, int irmaosAbertos, CancellationToken ct)
    {
        var esperaEsgotada = dds.Fechado is not { } fechado || agora >= fechado + _confronto.Atraso + _confronto.EsperaMaximaPonto;

        if (!_falhas.PodeLerPonto(dds.Id, agora))
        {
            if (!esperaEsgotada)
            {
                _logger.LogInformation("Lista de presença do DDS {DdsId} adiada: falhas repetidas na montagem com o confronto do ponto.", dds.Id);
                return false;
            }
            return await PublicarSemConfrontoComAvisoAsync(dds.Id, irmaosAbertos, ct);
        }

        ListaPresencaDados? dados;
        try
        {
            dados = await _mediator.Send(new ConstruirListaPresencaQuery(dds.Id, ComConfrontoPonto: true, LeitorPonto: leitorPonto), ct);
            if (dados is null || dados.Total == 0) return false;

            // Ponto fora do ar, sem batidas ou desatualizado: em vez de publicar já sem o confronto, espera até
            // EncerradoEm + atraso + EsperaMaximaPontoMinutos (nova tentativa a cada rodada; a ChaveUnica não é
            // gravada). Passado esse limite, publica com o aviso "confronto indisponível".
            if (dados.Confronto is { Indisponivel: true } && !esperaEsgotada)
            {
                _logger.LogInformation("Lista de presença do DDS {DdsId} adiada: confronto com o ponto indisponível ({Motivo}).",
                    dds.Id, dados.Confronto.MotivoIndisponivel);
                return false;
            }

            var publicou = await MontarEPublicarAsync(dds.Id, dados with { DdsEmAndamentoNaObra = irmaosAbertos }, ct);
            _falhas.Esquecer(dds.Id);
            return publicou;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _falhas.RegistrarFalha(dds.Id, agora);
            if (!esperaEsgotada) throw;
            _logger.LogWarning("Falha ao montar a lista de presença do DDS {DdsId} com o confronto do ponto ({TipoErro}): " +
                "publicando sem o confronto.", dds.Id, ex.GetType().Name);
        }
        return await PublicarSemConfrontoComAvisoAsync(dds.Id, irmaosAbertos, ct);
    }

    // Sem ler o G-RH: a lista de antes, com o aviso "confronto indisponível" na imagem e na legenda.
    private async Task<bool> PublicarSemConfrontoComAvisoAsync(Guid ddsId, int irmaosAbertos, CancellationToken ct)
    {
        var dados = await _mediator.Send(new ConstruirListaPresencaQuery(ddsId), ct);
        if (dados is null || dados.Total == 0) return false;
        dados = dados with
        {
            Confronto = ConfrontoPontoDds.Indisponivel(ConfrontoPontoDds.MotivoFalhaNaMontagem),
            NumerosConfronto = null,
            DdsEmAndamentoNaObra = irmaosAbertos,
        };
        var publicou = await MontarEPublicarAsync(ddsId, dados, ct);
        _falhas.Esquecer(ddsId);
        return publicou;
    }

    private async Task<bool> MontarEPublicarAsync(Guid ddsId, ListaPresencaDados dados, CancellationToken ct)
    {
        var png = _imagem.Gerar(dados);
        var pdf = await _mediator.Send(new ExportarDdsPdfQuery(ddsId), ct);
        var ddsObraId = await _db.Dds.Where(d => d.Id == ddsId).Select(d => d.ObraId).FirstAsync(ct);

        var novo = new NovoRelatorio(
            TipoRelatorio.ListaPresencaDds, ddsObraId, ChaveDoDds(ddsId),
            Titulo(dados), Resumo(dados), png, pdf, NomeDoPdf(dados), ddsId, dados.DataDds, dados.DataDds);
        return await _publicador.PublicarAsync(novo, ct) is not null;
    }

    private static readonly string[] DiasDaSemana = { "domingo", "segunda", "terça", "quarta", "quinta", "sexta", "sábado" };

    // Cultura invariante em todos os textos: a legenda não pode mudar com a cultura do servidor.
    public static string Titulo(ListaPresencaDados d) =>
        string.Create(CultureInfo.InvariantCulture, $"Presença do DDS · {d.Obra} · {d.DataDds:dd/MM}");

    public static string Resumo(ListaPresencaDados d)
    {
        var ausentes = d.Ausentes.Count;
        var texto = string.Create(CultureInfo.InvariantCulture,
            $"Presença do DDS, {d.Obra}, {DiasDaSemana[(int)d.DataDds.DayOfWeek]} {d.DataDds:dd/MM}: " +
            $"{d.QuantidadePresentes} de {d.Total} presentes, {ausentes} {(ausentes == 1 ? "ausente" : "ausentes")}.");
        if (d.DuracaoMinutos is { } minutos) texto += $" Duração do DDS: {FormatarDuracao(minutos)}.";

        // Só números, nunca nomes, horário de batida ou motivo de ausência. O final (DDS irmãos abertos e o trecho do
        // ponto) nunca é cortado: se faltar espaço (o Telegram corta a legenda em 1000 caracteres), o começo é que é
        // encurtado.
        var final = "";
        if (d.DdsEmAndamentoNaObra > 0)
            final += string.Create(CultureInfo.InvariantCulture, $" {d.DdsEmAndamentoNaObra} DDS da obra ainda em andamento.");
        if (d.Confronto is { } confronto) final += " " + ResumoDoConfronto(confronto);
        if (final.Length == 0) return texto;

        var espacoParaOInicio = LimiteDaLegenda - final.Length;
        if (texto.Length > espacoParaOInicio) texto = texto[..Math.Max(0, espacoParaOInicio - 1)].TrimEnd() + "…";
        return texto + final;
    }

    // Limite efetivo da legenda (TelegramResumoService corta em 1000; o Telegram aceita até 1024).
    public const int LimiteDaLegenda = 1000;

    public static string ResumoDoConfronto(ConfrontoPontoResultado c)
    {
        if (c.Indisponivel) return "Confronto com o ponto indisponível.";
        var semDds = c.BateuPontoSemDds.Count;
        var semPonto = c.DdsSemPonto.Count;
        var texto = string.Create(CultureInfo.InvariantCulture,
            $"Ponto x DDS: {semDds} {(semDds == 1 ? "bateu" : "bateram")} ponto sem DDS, {semPonto} no DDS sem ponto");
        if (c.ChegouAposDds.Count is var depois and > 0)
            texto += string.Create(CultureInfo.InvariantCulture, $", {depois} {(depois == 1 ? "chegou" : "chegaram")} depois do DDS");
        return texto + ".";
    }

    public static string FormatarDuracao(int minutos) => minutos < 60
        ? string.Create(CultureInfo.InvariantCulture, $"{minutos} min")
        : string.Create(CultureInfo.InvariantCulture, $"{minutos / 60}h{minutos % 60:00}");

    public static string NomeDoPdf(ListaPresencaDados d)
    {
        var obra = new string(d.Obra.Where(char.IsLetterOrDigit).ToArray());
        return string.Create(CultureInfo.InvariantCulture, $"Lista-de-Presenca_{(obra.Length > 0 ? obra : "Obra")}_{d.DataDds:yyyy-MM-dd}.pdf");
    }
}
