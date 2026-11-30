using System.Net;
using System.Text;
using AAHBRANT.SST.Application.Common;
using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Application.Common.Seguranca;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Domain.Enums;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.EscopoPcmso;

// Aba "PGR × PCMSO" do PCMSO (30/11/2026). Junta numa tela só o que antes ficava na sub-aba "PGR × PCMSO" de Saúde
// Ocupacional: (1) mudanças desde a última revisão do PGR, com o parecer da IA, e (2) situação hoje, só com as
// divergências que não aparecem nas mudanças.

public record ImpactoPcmsoDto(
    Guid Id,
    int? NumeroRevisaoPgr,
    DateTime DataRevisaoPgrUtc,
    string? RevisadoPorNome,
    SituacaoImpactoPcmso Situacao,
    int QuantidadeMudancas,
    MudancasPcmso Mudancas,
    ParecerIaImpactoPcmso? ParecerIa,
    string? ParecerIaTexto,
    string? ParecerIaJustificativa,
    DateTime? ParecerIaGeradoEmUtc,
    bool ParecerIaFalhou,
    string? ConfirmadoPorNome,
    DateTime? ConfirmadoEmUtc,
    string? Justificativa,
    DateTime? ResolvidoEmUtc);

public record DivergenciaPcmsoDto(SituacaoFuncaoPgrPcmso Situacao, string Funcao, List<int> GhesPgr, int ExamesPcmso, int Trabalhadores);

public record ImpactoPcmsoObraDto(
    Guid ObraId,
    string ObraNome,
    bool TemPgrVigente,
    // Impacto em aberto (pendente) ou, sem pendência, o da revisão mais recente do PGR.
    ImpactoPcmsoDto? Impacto,
    // Quantos exames o PCMSO tem hoje para cada função (chave: nome da função), para a coluna "No PCMSO hoje".
    Dictionary<string, int> ExamesPorFuncao,
    List<DivergenciaPcmsoDto> OutrasDivergencias,
    // Revisões do PGR já avaliadas (confirmadas sem impacto, resolvidas por revisão do PCMSO ou sem mudança).
    List<ImpactoPcmsoDto> Historico);

public record SituacaoImpactoObraDto(
    Guid ObraId, Guid ImpactoId, SituacaoImpactoPcmso Situacao, int QuantidadeMudancas, ParecerIaImpactoPcmso? ParecerIa,
    int? NumeroRevisaoPgr, DateTime DataRevisaoPgrUtc, string? ConfirmadoPorNome, DateTime? ConfirmadoEmUtc);

public record ObraSemPcmsoDto(Guid ObraId, string ObraNome);

public record SituacoesImpactoPcmsoDto(List<SituacaoImpactoObraDto> Situacoes, List<ObraSemPcmsoDto> ObrasSemPcmso);

internal static class MapeamentoImpacto
{
    public const int MaxTentativasIa = 3;

    public static ImpactoPcmsoDto Dto(ImpactoPcmsoRevisaoPgr i) => new(
        i.Id, i.NumeroRevisaoPgr, i.DataRevisaoPgrUtc, i.RevisadoPorNome, i.Situacao, i.QuantidadeMudancas,
        ImpactoRevisaoPgr.LerMudancas(i.MudancasJson), i.ParecerIa, i.ParecerIaTexto, i.ParecerIaJustificativa, i.ParecerIaGeradoEmUtc,
        i.ParecerIa is null && i.TentativasParecerIa >= MaxTentativasIa,
        i.ConfirmadoPorNome, i.ConfirmadoEmUtc, i.Justificativa, i.ResolvidoEmUtc);
}

public record ObterImpactoPcmsoObraQuery(Guid ObraId) : IRequest<ImpactoPcmsoObraDto?>;

public class ObterImpactoPcmsoObraQueryHandler : IRequestHandler<ObterImpactoPcmsoObraQuery, ImpactoPcmsoObraDto?>
{
    private readonly IAppDbContext _db;
    public ObterImpactoPcmsoObraQueryHandler(IAppDbContext db) => _db = db;

    public async Task<ImpactoPcmsoObraDto?> Handle(ObterImpactoPcmsoObraQuery request, CancellationToken ct)
    {
        var comparativo = await new ObterComparativoPgrPcmsoQueryHandler(_db).Handle(new ObterComparativoPgrPcmsoQuery(request.ObraId), ct);
        if (comparativo is null) return null;

        var impactos = await _db.ImpactosPcmsoRevisaoPgr
            .Where(i => i.ObraId == request.ObraId && i.Situacao != SituacaoImpactoPcmso.Substituida)
            .OrderByDescending(i => i.DataRevisaoPgrUtc).ToListAsync(ct);
        var atual = impactos.FirstOrDefault(i => i.Situacao == SituacaoImpactoPcmso.Pendente) ?? impactos.FirstOrDefault();
        var atualDto = atual is null ? null : MapeamentoImpacto.Dto(atual);

        // Divergências que já aparecem nas mudanças (função que entrou ou saiu) não se repetem na situação hoje.
        var jaNasMudancas = (atualDto?.Situacao == SituacaoImpactoPcmso.Pendente ? atualDto.Mudancas.Funcoes : new())
            .Select(f => FuncaoSstClassifier.Normalizar(f.Funcao)).ToHashSet();
        var divergencias = comparativo.Funcoes
            .Where(f => f.Situacao != SituacaoFuncaoPgrPcmso.EmOrdem)
            .Where(f => f.Situacao != SituacaoFuncaoPgrPcmso.FaltaNosDois || f.Trabalhadores > 0)
            .Where(f => !jaNasMudancas.Contains(FuncaoSstClassifier.Normalizar(f.Funcao)))
            .Select(f => new DivergenciaPcmsoDto(f.Situacao, f.Funcao, f.GhesPgr, f.ExamesPcmso, f.Trabalhadores))
            .ToList();
        var exames = comparativo.Funcoes.GroupBy(f => f.Funcao).ToDictionary(g => g.Key, g => g.Sum(f => f.ExamesPcmso));

        return new ImpactoPcmsoObraDto(comparativo.ObraId, comparativo.ObraNome, comparativo.PgrNome is not null, atualDto, exames, divergencias,
            impactos.Where(i => i != atual).Select(MapeamentoImpacto.Dto).ToList());
    }
}

// Situação de cada obra para a lista de PCMSOs (coluna "Em relação ao PGR") e as obras com PGR vigente sem PCMSO.
public record ListarSituacoesImpactoPcmsoQuery : IRequest<SituacoesImpactoPcmsoDto>;

public class ListarSituacoesImpactoPcmsoQueryHandler : IRequestHandler<ListarSituacoesImpactoPcmsoQuery, SituacoesImpactoPcmsoDto>
{
    private readonly IAppDbContext _db;
    public ListarSituacoesImpactoPcmsoQueryHandler(IAppDbContext db) => _db = db;

    public async Task<SituacoesImpactoPcmsoDto> Handle(ListarSituacoesImpactoPcmsoQuery request, CancellationToken ct)
    {
        var impactos = await _db.ImpactosPcmsoRevisaoPgr
            .Where(i => i.Situacao != SituacaoImpactoPcmso.Substituida)
            .Select(i => new SituacaoImpactoObraDto(i.ObraId, i.Id, i.Situacao, i.QuantidadeMudancas, i.ParecerIa, i.NumeroRevisaoPgr,
                i.DataRevisaoPgrUtc, i.ConfirmadoPorNome, i.ConfirmadoEmUtc))
            .ToListAsync(ct);
        var situacoes = impactos.GroupBy(i => i.ObraId)
            .Select(g => g.FirstOrDefault(i => i.Situacao == SituacaoImpactoPcmso.Pendente) ?? g.OrderByDescending(i => i.DataRevisaoPgrUtc).First())
            .ToList();

        // Obra com PGR vigente e sem PCMSO ativo: a lista oferece criar o rascunho (antes ficava na sub-aba removida).
        var pgrs = await _db.Pgrs.Where(p => p.Status == StatusPgr.Vigente).Select(p => p.ObraId).Distinct().ToListAsync(ct);
        var pcmsos = await _db.PcmsoDetalhes.Where(p => p.ObraId != null && pgrs.Contains(p.ObraId.Value))
            .Select(p => new { ObraId = p.ObraId!.Value, p.Status }).ToListAsync(ct);
        var semPcmso = pgrs.Where(o => RegraRascunhoPcmso.Motivo(true, pcmsos.Where(p => p.ObraId == o).Select(p => p.Status).ToList()) is null).ToList();
        var obras = await _db.Obras.Where(o => semPcmso.Contains(o.Id)
                && o.Status != StatusObra.Concluida && o.Status != StatusObra.Encerrada)
            .OrderBy(o => o.Nome).Select(o => new ObraSemPcmsoDto(o.Id, o.Nome)).ToListAsync(ct);

        return new SituacoesImpactoPcmsoDto(situacoes, obras);
    }
}

// ---- Parecer da IA ----

public record ExamePcmsoParaIa(string Funcao, string Exame, int? PeriodicidadeMeses);

public record ContextoParecerImpactoPcmso(
    string Obra, MudancasPcmso Mudancas, IReadOnlyList<RetratoFuncaoPcmso> FuncoesHoje, IReadOnlyList<ExamePcmsoParaIa> ExamesHoje);

public record ParecerImpactoPcmsoIa(bool PrecisaRevisar, string Texto, string? Justificativa);

// A IA não define exame nem periodicidade (decisão do médico, NR-07): só diz se as mudanças estão cobertas pelo quadro
// de exames atual e por quê.
public interface IParecerImpactoPcmsoIa
{
    Task<ParecerImpactoPcmsoIa> GerarAsync(ContextoParecerImpactoPcmso contexto, CancellationToken ct);
}

public record GerarParecerIaImpactoPcmsoCommand(Guid ImpactoId) : IRequest<ImpactoPcmsoDto?>;

public class GerarParecerIaImpactoPcmsoCommandHandler : IRequestHandler<GerarParecerIaImpactoPcmsoCommand, ImpactoPcmsoDto?>
{
    private readonly IAppDbContext _db;
    private readonly IParecerImpactoPcmsoIa _ia;

    public GerarParecerIaImpactoPcmsoCommandHandler(IAppDbContext db, IParecerImpactoPcmsoIa ia)
    {
        _db = db;
        _ia = ia;
    }

    public async Task<ImpactoPcmsoDto?> Handle(GerarParecerIaImpactoPcmsoCommand request, CancellationToken ct)
    {
        var impacto = await _db.ImpactosPcmsoRevisaoPgr.FirstOrDefaultAsync(i => i.Id == request.ImpactoId, ct)
            ?? throw new KeyNotFoundException("Revisão do PGR não encontrada.");
        if (impacto.Situacao != SituacaoImpactoPcmso.Pendente)
            throw new InvalidOperationException("Esta revisão do PGR já foi avaliada; o parecer da IA não muda mais.");

        var obra = await _db.Obras.Where(o => o.Id == impacto.ObraId).Select(o => o.Nome).FirstOrDefaultAsync(ct) ?? string.Empty;
        var exames = await _db.ExamesFuncaoObra.Where(e => e.ObraId == impacto.ObraId)
            .Select(e => new { e.FuncaoId, e.Exame, e.PeriodicidadeMeses }).ToListAsync(ct);
        var idsFuncoes = exames.Select(e => e.FuncaoId).Distinct().ToList();
        var nomes = await _db.Funcoes.IgnoreQueryFilters().Where(f => idsFuncoes.Contains(f.Id)).ToDictionaryAsync(f => f.Id, f => f.Nome, ct);
        var contexto = new ContextoParecerImpactoPcmso(obra, ImpactoRevisaoPgr.LerMudancas(impacto.MudancasJson),
            ImpactoRevisaoPgr.LerRetrato(impacto.RetratoNovoJson).Funcoes,
            exames.Select(e => new ExamePcmsoParaIa(nomes.GetValueOrDefault(e.FuncaoId) ?? "(função excluída)", e.Exame, e.PeriodicidadeMeses)).ToList());

        ParecerImpactoPcmsoIa parecer;
        try
        {
            parecer = await _ia.GerarAsync(contexto, ct);
        }
        catch
        {
            impacto.TentativasParecerIa++;
            await _db.SaveChangesAsync(CancellationToken.None);
            throw;
        }

        impacto.TentativasParecerIa++;
        impacto.ParecerIa = parecer.PrecisaRevisar ? ParecerIaImpactoPcmso.PrecisaRevisar : ParecerIaImpactoPcmso.SemImpactoProvavel;
        impacto.ParecerIaTexto = Limitar(parecer.Texto.Trim(), 4000);
        impacto.ParecerIaJustificativa = parecer.PrecisaRevisar || string.IsNullOrWhiteSpace(parecer.Justificativa)
            ? null : Limitar(parecer.Justificativa.Trim(), 2000);
        impacto.ParecerIaGeradoEmUtc = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        return MapeamentoImpacto.Dto(impacto);
    }

    private static string Limitar(string s, int max) => s.Length <= max ? s : s[..(max - 1)] + "…";
}

// ---- Confirmar sem impacto (só o Engenheiro de Segurança; a política fica no controller) ----

public record ConfirmarSemImpactoPcmsoCommand(Guid ImpactoId, string Justificativa, Guid? UsuarioId, string? NomeUsuario) : IRequest;

public class ConfirmarSemImpactoPcmsoCommandValidator : AbstractValidator<ConfirmarSemImpactoPcmsoCommand>
{
    public ConfirmarSemImpactoPcmsoCommandValidator()
    {
        RuleFor(x => x.Justificativa).NotEmpty().WithMessage("Escreva a justificativa.").MaximumLength(2000);
    }
}

public class ConfirmarSemImpactoPcmsoCommandHandler : IRequestHandler<ConfirmarSemImpactoPcmsoCommand>
{
    private readonly IAppDbContext _db;
    public ConfirmarSemImpactoPcmsoCommandHandler(IAppDbContext db) => _db = db;

    public async Task Handle(ConfirmarSemImpactoPcmsoCommand request, CancellationToken ct)
    {
        var impacto = await _db.ImpactosPcmsoRevisaoPgr.FirstOrDefaultAsync(i => i.Id == request.ImpactoId, ct)
            ?? throw new KeyNotFoundException("Revisão do PGR não encontrada.");
        if (impacto.Situacao != SituacaoImpactoPcmso.Pendente)
            throw new InvalidOperationException("Esta revisão do PGR já foi avaliada.");

        var nome = request.UsuarioId is { } id
            ? await _db.Usuarios.Where(u => u.Id == id).Select(u => u.Nome).FirstOrDefaultAsync(ct) ?? request.NomeUsuario
            : request.NomeUsuario;
        var agora = DateTime.UtcNow;
        impacto.Situacao = SituacaoImpactoPcmso.SemImpactoConfirmado;
        impacto.ConfirmadoPorUsuarioId = request.UsuarioId;
        impacto.ConfirmadoPorNome = nome;
        impacto.ConfirmadoEmUtc = agora;
        impacto.ResolvidoEmUtc = agora;
        impacto.Justificativa = request.Justificativa.Trim();
        impacto.ParecerIaNaConfirmacao = impacto.ParecerIaTexto;
        await _db.SaveChangesAsync(ct);
    }
}

// ---- Enviar as mudanças à médica por e-mail (caixa sst@aahbrant.com, mesmo layout do escopo) ----

public record EnviarMudancasPcmsoMedicoCommand(Guid ImpactoId, string EmailMedico, string? NomeMedico, string? Mensagem, string? NomeRemetente) : IRequest;

public class EnviarMudancasPcmsoMedicoCommandValidator : AbstractValidator<EnviarMudancasPcmsoMedicoCommand>
{
    public EnviarMudancasPcmsoMedicoCommandValidator()
    {
        RuleFor(x => x.EmailMedico).NotEmpty().EmailAddress().MaximumLength(200);
        RuleFor(x => x.NomeMedico).MaximumLength(200);
        RuleFor(x => x.Mensagem).MaximumLength(2000);
    }
}

public class EnviarMudancasPcmsoMedicoCommandHandler : IRequestHandler<EnviarMudancasPcmsoMedicoCommand>
{
    private readonly IAppDbContext _db;
    private readonly IEmailService _email;

    public EnviarMudancasPcmsoMedicoCommandHandler(IAppDbContext db, IEmailService email)
    {
        _db = db;
        _email = email;
    }

    public async Task Handle(EnviarMudancasPcmsoMedicoCommand request, CancellationToken ct)
    {
        var impacto = await _db.ImpactosPcmsoRevisaoPgr.FirstOrDefaultAsync(i => i.Id == request.ImpactoId, ct)
            ?? throw new KeyNotFoundException("Revisão do PGR não encontrada.");
        if (!_db.ObraNoEscopo(impacto.ObraId)) throw new KeyNotFoundException("Revisão do PGR não encontrada.");
        var obra = await _db.Obras.Where(o => o.Id == impacto.ObraId).Select(o => o.Nome).FirstOrDefaultAsync(ct) ?? string.Empty;
        var mudancas = ImpactoRevisaoPgr.LerMudancas(impacto.MudancasJson);

        await _email.EnviarAsync(request.EmailMedico.Trim(), $"Revisão do PGR com impacto no PCMSO — Obra {obra}",
            Corpo(obra, impacto, mudancas, request), Array.Empty<AnexoEmail>(), ct);
    }

    public static string RotuloNivel(NivelRisco? n) => n switch
    {
        NivelRisco.Trivial => "Trivial",
        NivelRisco.Baixo => "Baixo",
        NivelRisco.Moderado => "Moderado",
        NivelRisco.Alto => "Alto",
        NivelRisco.Critico => "Crítico",
        _ => "—",
    };

    private static string Corpo(string obra, ImpactoPcmsoRevisaoPgr i, MudancasPcmso m, EnviarMudancasPcmsoMedicoCommand r)
    {
        static string H(string? s) => WebUtility.HtmlEncode(s ?? string.Empty);
        const string Just = "text-align:justify;";
        const string Th = "text-align:left;padding:6px 8px;border-bottom:1px solid #e2ded6;font-size:12px;color:#6b6b6b;";
        const string Td = "padding:6px 8px;border-bottom:1px solid #f0eee9;font-size:13px;vertical-align:top;";
        var revisao = i.NumeroRevisaoPgr is { } n ? $"revisão {n:00}" : "nova revisão";
        var sb = new StringBuilder();
        sb.Append("<!doctype html><html lang=\"pt-BR\"><head><meta charset=\"utf-8\"></head>");
        sb.Append("<body style=\"margin:0;background:#f4f3ef;font-family:'Segoe UI',Roboto,Arial,sans-serif;color:#1c1c1c;\">");
        sb.Append("<table role=\"presentation\" width=\"100%\" cellspacing=\"0\" cellpadding=\"0\" style=\"background:#f4f3ef;padding:24px 0;\"><tr><td align=\"center\">");
        sb.Append("<table role=\"presentation\" width=\"640\" cellspacing=\"0\" cellpadding=\"0\" style=\"max-width:640px;width:100%;background:#ffffff;border:1px solid #e2ded6;\">");
        sb.Append($"<tr><td style=\"padding:18px 28px;border-bottom:1px solid #e2ded6;\"><img src=\"cid:{IEmailService.ContentIdLogo}\" alt=\"AAHBRANT Engenharia &amp; Construções\" height=\"38\" style=\"display:block;height:38px;\"></td></tr>");
        sb.Append("<tr><td style=\"background:#670000;color:#ffffff;padding:20px 28px;\">");
        sb.Append("<div style=\"font-size:12px;letter-spacing:.06em;text-transform:uppercase;opacity:.85;\">SST · Saúde Ocupacional</div>");
        sb.Append($"<div style=\"font-size:20px;font-weight:600;margin-top:6px;\">Revisão do PGR com impacto no PCMSO — Obra {H(obra)}</div></td></tr>");
        sb.Append($"<tr><td style=\"padding:24px 28px;font-size:14px;line-height:1.55;{Just}\">");
        sb.Append($"<p style=\"margin:0 0 16px;{Just}\">Prezado(a) {H(string.IsNullOrWhiteSpace(r.NomeMedico) ? "Dr(a)." : r.NomeMedico)},</p>");
        sb.Append($"<p style=\"margin:0 0 16px;{Just}\">O PGR da obra {H(obra)} passou pela {revisao} em {i.DataRevisaoPgrUtc.AddHours(-3):dd/MM/yyyy}. " +
                  $"Abaixo estão as {m.Total} mudança(s) que entram no PCMSO: funções, riscos ocupacionais e atividades críticas.</p>");
        if (!string.IsNullOrWhiteSpace(r.Mensagem))
            sb.Append($"<p style=\"margin:0 0 16px;white-space:pre-line;{Just}\">{H(r.Mensagem.Trim())}</p>");

        if (m.Funcoes.Count > 0)
        {
            sb.Append("<p style=\"margin:16px 0 6px;font-weight:600;\">Funções</p><table width=\"100%\" cellspacing=\"0\" cellpadding=\"0\">");
            sb.Append($"<tr><th style=\"{Th}\">Mudança</th><th style=\"{Th}\">Função</th><th style=\"{Th}\">Riscos e atividades críticas</th></tr>");
            foreach (var f in m.Funcoes)
                sb.Append($"<tr><td style=\"{Td}\">{(f.Tipo == TipoMudancaFuncaoPcmso.Entrou ? "Entrou" : "Saiu")}</td><td style=\"{Td}\"><b>{H(f.Funcao)}</b></td>" +
                          $"<td style=\"{Td}\">{H(string.Join(", ", f.Riscos.Concat(f.Criticas)))}</td></tr>");
            sb.Append("</table>");
        }
        if (m.Riscos.Count > 0)
        {
            sb.Append("<p style=\"margin:16px 0 6px;font-weight:600;\">Riscos</p><table width=\"100%\" cellspacing=\"0\" cellpadding=\"0\">");
            sb.Append($"<tr><th style=\"{Th}\">Mudança</th><th style=\"{Th}\">Risco</th><th style=\"{Th}\">Funções</th><th style=\"{Th}\">Nível</th></tr>");
            foreach (var x in m.Riscos)
            {
                var tipo = x.Tipo switch { TipoMudancaRiscoPcmso.Novo => "Novo", TipoMudancaRiscoPcmso.Retirado => "Retirado", _ => "Nível mudou" };
                var nivel = x.Tipo switch
                {
                    TipoMudancaRiscoPcmso.Nivel => $"{RotuloNivel(x.NivelAntes)} → {RotuloNivel(x.NivelDepois)}",
                    TipoMudancaRiscoPcmso.Novo => RotuloNivel(x.NivelDepois),
                    _ => RotuloNivel(x.NivelAntes),
                };
                sb.Append($"<tr><td style=\"{Td}\">{tipo}</td><td style=\"{Td}\"><b>{H(x.Perigo)}</b>{(x.TipoAgente is null ? "" : $"<br><span style=\"color:#6b6b6b;font-size:12px;\">{H(x.TipoAgente)}</span>")}</td>" +
                          $"<td style=\"{Td}\">{H(string.Join(", ", x.Funcoes))}</td><td style=\"{Td}\">{nivel}</td></tr>");
            }
            sb.Append("</table>");
        }
        if (m.Criticas.Count > 0)
        {
            sb.Append("<p style=\"margin:16px 0 6px;font-weight:600;\">Atividades críticas</p><table width=\"100%\" cellspacing=\"0\" cellpadding=\"0\">");
            sb.Append($"<tr><th style=\"{Th}\">Mudança</th><th style=\"{Th}\">Atividade</th><th style=\"{Th}\">Funções</th></tr>");
            foreach (var c in m.Criticas)
                sb.Append($"<tr><td style=\"{Td}\">{(c.Tipo == TipoMudancaCriticaPcmso.Nova ? "Nova" : "Retirada")}</td><td style=\"{Td}\"><b>{H(c.Atividade)}</b></td><td style=\"{Td}\">{H(string.Join(", ", c.Funcoes))}</td></tr>");
            sb.Append("</table>");
        }

        sb.Append($"<p style=\"margin:16px 0;{Just}\">Pedimos a avaliação da necessidade de revisão do PCMSO. A definição dos exames por função, da periodicidade e dos critérios de aptidão segue a cargo do médico responsável. Havendo revisão, pedimos a devolução do documento revisado para anexação na obra.</p>");
        sb.Append($"<p style=\"margin:0;{Just}\">Atenciosamente,<br>{H(r.NomeRemetente ?? "Equipe de SST")}<br>AAHBRANT Engenharia &amp; Construções</p>");
        sb.Append("</td></tr></table></td></tr></table></body></html>");
        return sb.ToString();
    }
}
