using AAHBRANT.SST.Application.Common;
using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Application.Dds;
using AAHBRANT.SST.Application.Dds.Queries;
using AAHBRANT.SST.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using DdsEntidade = AAHBRANT.SST.Domain.Entidades.Dds;

namespace AAHBRANT.SST.Application.Relatorios;

// Monta os dados da lista de presença de um DDS a partir do detalhe que o próprio sistema já mostra
// (participantes com a hora da assinatura e funcionários selecionados que não confirmaram = ausentes).
// ComConfrontoPonto: acrescenta o confronto com o ponto de entrada do G-RH, só se a flag
// RelatorioPresenca:ConfrontoPonto:Habilitado estiver ligada e o DDS tiver EncerradoEm. LeitorPonto: leitor com
// cache por data da rodada (GerarListasDePresencaCommand); nulo = lê o G-RH direto.
public record ConstruirListaPresencaQuery(Guid DdsId, bool ComConfrontoPonto = false, LeitorPontoDoDia? LeitorPonto = null)
    : IRequest<ListaPresencaDados?>;

public class ConstruirListaPresencaQueryHandler : IRequestHandler<ConstruirListaPresencaQuery, ListaPresencaDados?>
{
    // Até quantos DDS anteriores olhar para contar faltas seguidas.
    private const int JanelaDeFaltasSeguidas = 10;

    private readonly IMediator _mediator;
    private readonly IAppDbContext _db;
    private readonly IPontoGrhClient _pontoGrh;
    private readonly ICpfHashService _cpfHash;
    private readonly ConfrontoPontoOpcoes _confronto;
    private readonly ILogger<ConstruirListaPresencaQueryHandler> _logger;

    public ConstruirListaPresencaQueryHandler(
        IMediator mediator,
        IAppDbContext db,
        IPontoGrhClient pontoGrh,
        ICpfHashService cpfHash,
        IOptions<ConfrontoPontoOpcoes> confronto,
        ILogger<ConstruirListaPresencaQueryHandler> logger)
    {
        _mediator = mediator;
        _db = db;
        _pontoGrh = pontoGrh;
        _cpfHash = cpfHash;
        _confronto = confronto.Value;
        _logger = logger;
    }

    public async Task<ListaPresencaDados?> Handle(ConstruirListaPresencaQuery request, CancellationToken ct)
    {
        var detalhe = await _mediator.Send(new ObterDdsDetalheQuery(request.DdsId), ct);
        if (detalhe is null) return null;

        var dds = await _db.Dds.AsNoTracking().FirstAsync(d => d.Id == request.DdsId, ct);

        var matriculas = await _db.Trabalhadores
            .Where(t => detalhe.Participantes.Select(p => p.TrabalhadorId).Contains(t.Id))
            .Select(t => new { t.Id, t.Matricula })
            .ToDictionaryAsync(t => t.Id, t => t.Matricula, ct);

        var presentes = detalhe.Participantes
            .OrderBy(p => p.AssinadoEm ?? DateTime.MaxValue)
            .ThenBy(p => p.TrabalhadorNome)
            .Select(p => new PresencaLinha(
                p.TrabalhadorNome,
                matriculas.GetValueOrDefault(p.TrabalhadorId),
                p.AssinadoEm is { } quando ? FusoBrasilia.ParaBrasilia(quando) : null))
            .ToList();

        var faltas = await ContarFaltasSeguidasAsync(dds.ObraId, dds.Data, detalhe.FuncionariosSelecionados.Select(f => f.TrabalhadorId).ToList(), ct);
        var ausentes = detalhe.FuncionariosSelecionados
            .OrderBy(f => f.Nome)
            .Select(f => new AusenteLinha(f.Nome, f.Matricula, faltas.GetValueOrDefault(f.TrabalhadorId, 1)))
            .ToList();

        // Duração: 1ª à última assinatura de participante (precisa de pelo menos duas).
        var assinaturas = detalhe.Participantes.Where(p => p.AssinadoEm is not null).Select(p => p.AssinadoEm!.Value).OrderBy(a => a).ToList();
        DateTime? primeira = assinaturas.Count > 0 ? FusoBrasilia.ParaBrasilia(assinaturas[0]) : null;
        DateTime? ultima = assinaturas.Count > 0 ? FusoBrasilia.ParaBrasilia(assinaturas[^1]) : null;
        int? duracao = assinaturas.Count >= 2 ? (int)Math.Round((assinaturas[^1] - assinaturas[0]).TotalMinutes) : null;

        DateTime? fechadoEm = dds.EncerradoEm is { } enc ? FusoBrasilia.ParaBrasilia(enc) : null;
        int? ateFechar = dds.EncerradoEm is { } encerrado && assinaturas.Count > 0
            ? (int)Math.Round((encerrado - assinaturas[0]).TotalMinutes) : null;

        var tema = detalhe.Dds.TemaLivreNome
            ?? detalhe.Dds.TemasAtividades.Select(t => t.PerigoNome ?? t.AtividadeNome).FirstOrDefault(n => !string.IsNullOrWhiteSpace(n));

        var total = presentes.Count + ausentes.Count;
        ConfrontoPontoResultado? confronto = null;
        NumerosConfrontoPonto? numeros = null;
        // Sem ninguém o relatório nem é publicado: não vale ler o ponto.
        if (request.ComConfrontoPonto && _confronto.Habilitado && dds.EncerradoEm is not null && total > 0)
        {
            var leitor = request.LeitorPonto ?? new LeitorPontoDoDia(_pontoGrh, _cpfHash, _db, _logger);
            (confronto, numeros) = await ConfrontarComPontoAsync(dds, detalhe, ultima, leitor, ct);
        }

        return new ListaPresencaDados(
            dds.Id, detalhe.Dds.ObraNome, dds.Data, tema, FusoBrasilia.Agora(),
            total, presentes, ausentes, primeira, ultima, duracao, fechadoEm, ateFechar, confronto, numeros);
    }

    // Monta os trabalhadores do confronto: todos os próprios ativos da obra (a obra do ponto vem do cadastro do
    // Trabalhador) mais quem foi convocado, esteve presente ou é responsável em QUALQUER DDS da obra no mesmo dia.
    // Fim do DDS = última assinatura de participante deste DDS.
    private async Task<(ConfrontoPontoResultado, NumerosConfrontoPonto?)> ConfrontarComPontoAsync(
        DdsEntidade dds, DdsDetalheDto detalhe, DateTime? fimDdsBrasilia, LeitorPontoDoDia leitor, CancellationToken ct)
    {
        var ponto = await leitor.ObterAsync(DateOnly.FromDateTime(dds.Data), ct);
        if (ponto.Indisponivel)
            return (ConfrontoPontoDds.Indisponivel(ponto.MotivoIndisponivel!) with { PosicaoEmBrasilia = ponto.PosicaoEmBrasilia }, null);

        var inicioDia = dds.Data.Date;
        var fimDia = inicioDia.AddDays(1);
        // DDS do dia na obra, sem os excluídos (StatusDds não tem "cancelado": DDS cancelado = Ativo false; o filtro
        // global já o descarta, a condição fica explícita aqui) e sem os registros de dia sem expediente.
        var ddsDoDia = await _db.Dds.AsNoTracking()
            .Where(d => d.ObraId == dds.ObraId && d.Data >= inicioDia && d.Data < fimDia && d.Ativo && !d.SemExpediente)
            .Select(d => new { d.Id, d.ResponsavelUsuarioId })
            .ToListAsync(ct);
        var idsDoDia = ddsDoDia.Select(d => d.Id).Append(dds.Id).Distinct().ToList();
        var outrosIds = idsDoDia.Where(id => id != dds.Id).ToList();

        var selecionados = (await _db.DdsFuncionariosSelecionados.AsNoTracking()
                .Where(s => idsDoDia.Contains(s.DdsId)).Select(s => s.TrabalhadorId).Distinct().ToListAsync(ct))
            .ToHashSet();
        selecionados.UnionWith(detalhe.FuncionariosSelecionados.Select(f => f.TrabalhadorId));

        // Presença em qualquer DDS da obra no dia, com o 1º horário (assinatura/biometria) já em Brasília.
        var presencas = new Dictionary<Guid, DateTime?>();
        void Registrar(Guid trabalhadorId, DateTime? quandoUtc)
        {
            var quando = quandoUtc is { } utc ? FusoBrasilia.ParaBrasilia(utc) : (DateTime?)null;
            if (!presencas.TryGetValue(trabalhadorId, out var atual)) presencas[trabalhadorId] = quando;
            else if (quando is not null && (atual is null || quando < atual)) presencas[trabalhadorId] = quando;
        }
        foreach (var p in detalhe.Participantes) Registrar(p.TrabalhadorId, p.AssinadoEm);
        if (outrosIds.Count > 0)
        {
            var participantesOutros = await _db.DdsParticipantes.AsNoTracking()
                .Where(p => outrosIds.Contains(p.DdsId) && p.Ativo).Select(p => p.TrabalhadorId).Distinct().ToListAsync(ct);
            foreach (var id in participantesOutros) Registrar(id, null);
            var assinaturasOutros = await _db.DocumentoSignatarios.AsNoTracking()
                .Where(s => s.DocumentoAssinatura!.EntidadeTipo == nameof(Domain.Entidades.Dds)
                    && outrosIds.Contains(s.DocumentoAssinatura.EntidadeId)
                    && s.Ativo && s.DocumentoAssinatura.Status != StatusDocumentoAssinatura.Cancelado)
                .Select(s => new { s.TrabalhadorId, s.AssinadoEm })
                .ToListAsync(ct);
            foreach (var a in assinaturasOutros) Registrar(a.TrabalhadorId, a.AssinadoEm);
        }

        // Técnicos responsáveis pelos DDS do dia: ficam fora do confronto.
        var usuariosResponsaveis = ddsDoDia.Select(d => d.ResponsavelUsuarioId).Append(dds.ResponsavelUsuarioId).Distinct().ToList();
        var tecnicos = (await _db.Usuarios.AsNoTracking()
                .Where(u => usuariosResponsaveis.Contains(u.Id) && u.TrabalhadorId != null)
                .Select(u => u.TrabalhadorId!.Value).ToListAsync(ct))
            .ToHashSet();
        if (detalhe.ResponsavelTrabalhadorId is { } responsavel) tecnicos.Add(responsavel);

        var envolvidos = selecionados.Concat(presencas.Keys).Concat(tecnicos).Distinct().ToList();
        var cadastro = await _db.Trabalhadores.AsNoTracking()
            .Where(t => envolvidos.Contains(t.Id)
                || (t.ObraId == dds.ObraId
                    && (t.Vinculo == TipoVinculo.Clt || t.Vinculo == TipoVinculo.Estagiario)
                    && t.Situacao != SituacaoTrabalhador.Desligado
                    && (t.DataDemissao == null || t.DataDemissao >= inicioDia)))
            .Select(t => new { t.Id, t.Nome, t.Matricula, t.CpfHash, t.Vinculo })
            .ToListAsync(ct);

        var tipo = dds.DdsSemanalId is { } semanalId
            ? await _db.DdsSemanais.AsNoTracking().Where(s => s.Id == semanalId).Select(s => (TipoDdsSemanal?)s.Tipo).FirstOrDefaultAsync(ct)
            : null;
        var encerradoBrasilia = dds.EncerradoEm is { } enc ? FusoBrasilia.ParaBrasilia(enc) : (DateTime?)null;
        var ddsConfronto = new DdsConfrontoPonto(fimDdsBrasilia, tipo ?? TipoDdsSemanal.Proprios, encerradoBrasilia);
        var opcoes = new OpcoesConfrontoPonto(_confronto.ToleranciaMinutos, _confronto.MostrarDdsAntesDoPonto, _confronto.LatenciaPontoMinutos);

        var trabalhadores = cadastro.Select(t => new TrabalhadorConfrontoPonto(
                t.Id, t.Nome, t.Matricula, string.IsNullOrEmpty(t.CpfHash) ? null : t.CpfHash, t.Vinculo,
                selecionados.Contains(t.Id), presencas.ContainsKey(t.Id), presencas.GetValueOrDefault(t.Id), tecnicos.Contains(t.Id)))
            .ToList();

        var resultado = ConfrontoPontoDds.Calcular(ddsConfronto, trabalhadores, ponto.Entradas, ponto.CpfHashesCadastrados, ponto.PosicaoEmBrasilia, opcoes);
        if (resultado.Indisponivel) return (resultado, null);

        // Batidas sem cadastro no SST são da empresa toda (o ponto não tem obra): só no log, só o número.
        if (resultado.PontosSemCadastro > 0)
            _logger.LogInformation("Confronto do ponto de {Data:yyyy-MM-dd}: {Quantidade} batida(s) sem cadastro no SST.",
                inicioDia, resultado.PontosSemCadastro);

        // Números para os gráficos. Os ausentes deste DDS passam pela mesma regra, sozinhos, para saber quantos
        // deles bateram ponto sem DDS ou chegaram depois (subconjuntos de Ausentes; a regra continua a fonte única).
        var comEntrada = ponto.Entradas.Where(e => e.PrimeiraEntradaBrasilia is not null).Select(e => e.CpfHash).ToHashSet(StringComparer.Ordinal);
        var bateramPonto = trabalhadores.Count(t =>
            !t.TecnicoResponsavel && ConfrontoPontoDds.EhProprio(t.Vinculo) && t.CpfHash is not null && comEntrada.Contains(t.CpfHash));
        var ausentesIds = detalhe.FuncionariosSelecionados.Select(f => f.TrabalhadorId).ToHashSet();
        var soAusentes = ConfrontoPontoDds.Calcular(
            ddsConfronto, trabalhadores.Where(t => ausentesIds.Contains(t.TrabalhadorId)).ToList(),
            ponto.Entradas, ponto.CpfHashesCadastrados, ponto.PosicaoEmBrasilia, opcoes);

        return (resultado, new NumerosConfrontoPonto(bateramPonto, soAusentes.BateuPontoSemDds.Count, soAusentes.ChegouAposDds.Count));
    }

    // Para cada ausente: quantos DDS seguidos (incluindo este) ficou de fora estando na lista do DDS.
    private async Task<Dictionary<Guid, int>> ContarFaltasSeguidasAsync(Guid obraId, DateTime dataAtual, List<Guid> ausentesIds, CancellationToken ct)
    {
        var resultado = ausentesIds.ToDictionary(id => id, _ => 1);
        if (ausentesIds.Count == 0) return resultado;

        var anteriores = await _db.Dds
            .Where(d => d.ObraId == obraId && d.Data < dataAtual && d.Status == StatusDds.Concluido && !d.SemExpediente)
            .OrderByDescending(d => d.Data)
            .Take(JanelaDeFaltasSeguidas)
            .Select(d => d.Id)
            .ToListAsync(ct);
        if (anteriores.Count == 0) return resultado;

        var presencas = await _db.DdsParticipantes
            .Where(p => anteriores.Contains(p.DdsId) && ausentesIds.Contains(p.TrabalhadorId))
            .Select(p => new { p.DdsId, p.TrabalhadorId })
            .ToListAsync(ct);
        var listados = await _db.DdsFuncionariosSelecionados
            .Where(s => anteriores.Contains(s.DdsId) && ausentesIds.Contains(s.TrabalhadorId))
            .Select(s => new { s.DdsId, s.TrabalhadorId })
            .ToListAsync(ct);

        foreach (var id in ausentesIds)
        {
            var seguidas = 1;
            foreach (var anteriorId in anteriores) // do mais recente para o mais antigo
            {
                var compareceu = presencas.Any(p => p.DdsId == anteriorId && p.TrabalhadorId == id);
                var estavaNaLista = listados.Any(s => s.DdsId == anteriorId && s.TrabalhadorId == id);
                if (compareceu || !estavaNaLista) break;
                seguidas++;
            }
            resultado[id] = seguidas;
        }
        return resultado;
    }
}
