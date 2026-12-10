using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.Relatorios.Auditoria;

// Varredura de TODO documento assinável que ainda falta assinatura (Relatório de Auditoria, 09/12/2026).
// O motor não guarda quem deveria assinar, só quem assinou: a falta é calculada pela regra de cada tipo.
// - Entrega de EPI: falta o técnico (assinatura com login) e/ou o trabalhador (digital/facial). Responsável = quem
//   conduziu a assinatura no quiosque (operador) ou, sem isso, quem lançou.
// - Turma de treinamento já realizada: falta a assinatura do instrutor.
// - DDS semanal de semana já encerrada: falta Responsável pelo DDS ou Responsável SST da obra.
// - Ordem de Serviço: falta o técnico de segurança.
// - Inspeção "Aguardando assinatura": falta o responsável.
// - Entrega de uniforme: falta o trabalhador.
// Ignora filtros de escopo (roda no Worker, sem usuário) e as obras de teste listadas em ObrasIgnoradas.
public static class ConsultarPendenciasAssinatura
{
    public static readonly string[] ObrasIgnoradasPadrao = { "TESTE" };

    private sealed record Sig(MetodoAutenticacaoAssinatura Metodo, PapelAssinatura? Papel, Guid? Operador);
    private sealed record Bruto(string Documento, string FaltaDe, Guid? ObraId, string? Responsavel, DateTime Data);

    public static async Task<List<PendenciaAssinatura>> ExecutarAsync(IAppDbContext db, DateTime hoje, IEnumerable<string>? obrasIgnoradas, CancellationToken ct)
    {
        var ignoradas = new HashSet<string>(obrasIgnoradas ?? ObrasIgnoradasPadrao, StringComparer.OrdinalIgnoreCase);
        var brutos = new List<Bruto>();

        // Assinaturas por documento, uma vez só.
        var docs = await db.DocumentosAssinatura.IgnoreQueryFilters().Where(d => d.Ativo && d.Status != StatusDocumentoAssinatura.Cancelado)
            .Select(d => new { d.Id, d.EntidadeTipo, d.EntidadeId }).ToListAsync(ct);
        var sigs = await db.DocumentoSignatarios.IgnoreQueryFilters().Where(s => s.Ativo)
            .Select(s => new { s.DocumentoAssinaturaId, s.MetodoAutenticacao, s.Papel, s.OperadorUsuarioId }).ToListAsync(ct);
        var porDoc = sigs.ToLookup(s => s.DocumentoAssinaturaId, s => new Sig(s.MetodoAutenticacao, s.Papel, s.OperadorUsuarioId));
        var docPorEntidade = docs.GroupBy(d => (d.EntidadeTipo, d.EntidadeId)).ToDictionary(g => g.Key, g => g.First().Id);
        IEnumerable<Sig> Assin(string tipo, Guid id) =>
            docPorEntidade.TryGetValue((tipo, id), out var did) ? porDoc[did] : Enumerable.Empty<Sig>();

        var usuarios = await db.Usuarios.IgnoreQueryFilters().Select(u => new { u.Id, u.Nome }).ToDictionaryAsync(u => u.Id, u => u.Nome, ct);
        string? NomeUsuario(Guid? id) => id is { } g && usuarios.TryGetValue(g, out var n) ? n : null;
        var obraDoTrabalhador = await db.Trabalhadores.IgnoreQueryFilters().Select(t => new { t.Id, t.ObraId, t.Nome })
            .ToDictionaryAsync(t => t.Id, t => (t.ObraId, t.Nome), ct);
        Guid? ObraDe(Guid trabalhadorId) => obraDoTrabalhador.TryGetValue(trabalhadorId, out var t) ? t.ObraId : null;

        // Entrega de EPI
        var epis = await db.EntregasEpi.IgnoreQueryFilters().Where(e => e.Ativo)
            .Select(e => new { e.Id, e.TrabalhadorId, e.DataEntrega, e.CreatedBy }).ToListAsync(ct);
        foreach (var e in epis)
        {
            var a = Assin("EntregaEpi", e.Id).ToList();
            Guid? operador = a.Select(x => x.Operador).FirstOrDefault(x => x != null);
            if (!a.Any(x => Assinatura.AssinaturaDoResponsavel.Eh(x.Metodo, x.Papel)))
                brutos.Add(new("Entrega de EPI", "Técnico", ObraDe(e.TrabalhadorId), NomeUsuario(operador) ?? NomeUsuario(e.CreatedBy), e.DataEntrega));
            if (!a.Any(x => !Assinatura.AssinaturaDoResponsavel.Eh(x.Metodo, x.Papel)))
                brutos.Add(new("Entrega de EPI", "Trabalhador", ObraDe(e.TrabalhadorId), null, e.DataEntrega));
        }

        // Entrega de uniforme
        var uniformes = await db.EntregasUniforme.IgnoreQueryFilters().Where(e => e.Ativo)
            .Select(e => new { e.Id, e.TrabalhadorId, e.DataEntrega }).ToListAsync(ct);
        foreach (var e in uniformes.Where(e => !Assin("EntregaUniforme", e.Id)
                     .Any(x => !Assinatura.AssinaturaDoResponsavel.Eh(x.Metodo, x.Papel))))
            brutos.Add(new("Entrega de uniforme", "Trabalhador", ObraDe(e.TrabalhadorId), null, e.DataEntrega));

        // Turma de treinamento já realizada sem o instrutor
        var comInstrutor = (await db.AssinaturasInstrutorSessaoTreinamento.IgnoreQueryFilters()
            .Select(a => a.SessaoTreinamentoId).ToListAsync(ct)).ToHashSet();
        var turmas = await db.SessoesTreinamento.IgnoreQueryFilters().Where(t => t.Ativo && t.DataRealizacao < hoje)
            .Select(t => new { t.Id, t.ObraId, t.InstrutorTrabalhadorId, t.DataRealizacao }).ToListAsync(ct);
        foreach (var t in turmas.Where(t => !comInstrutor.Contains(t.Id)))
            brutos.Add(new("Turma de treinamento", "Instrutor", t.ObraId,
                t.InstrutorTrabalhadorId is { } i && obraDoTrabalhador.TryGetValue(i, out var ins) ? ins.Nome : null, t.DataRealizacao));

        // DDS semanal de semana encerrada
        var semanais = await db.DdsSemanais.IgnoreQueryFilters().Where(s => s.Ativo && s.DataFimSemana < hoje)
            .Select(s => new { s.Id, s.ObraId, s.DataInicioSemana }).ToListAsync(ct);
        foreach (var s in semanais)
        {
            var papeis = Assin("DdsSemanal", s.Id).Select(x => x.Papel).ToHashSet();
            if (!papeis.Contains(PapelAssinatura.ResponsavelDds) || !papeis.Contains(PapelAssinatura.ResponsavelObraSst))
                brutos.Add(new("DDS semanal", "Responsável", s.ObraId, null, s.DataInicioSemana));
        }

        // Ordem de Serviço sem o técnico
        var ordens = await db.OrdensServico.IgnoreQueryFilters().Where(o => o.Ativo)
            .Select(o => new { o.Id, o.ObraId, o.CreatedAtUtc }).ToListAsync(ct);
        foreach (var o in ordens.Where(o => !Assin("OrdemServico", o.Id).Any(x =>
                     x.Papel == PapelAssinatura.TecnicoSegurancaOs
                     || x.Metodo == MetodoAutenticacaoAssinatura.SessaoLogada)))
            brutos.Add(new("Ordem de Serviço", "Técnico", o.ObraId, null, o.CreatedAtUtc));

        // Inspeção aguardando assinatura
        var inspecoes = await db.Inspecoes.IgnoreQueryFilters().Where(i => i.Ativo && i.Status == StatusInspecao.AguardandoAssinatura)
            .Select(i => new { i.ObraId, i.ResponsavelUsuarioId, i.CreatedAtUtc }).ToListAsync(ct);
        foreach (var i in inspecoes)
            brutos.Add(new("Inspeção", "Responsável", i.ObraId, NomeUsuario(i.ResponsavelUsuarioId), i.CreatedAtUtc));

        var obras = await db.Obras.IgnoreQueryFilters().Select(o => new { o.Id, o.Nome }).ToDictionaryAsync(o => o.Id, o => o.Nome, ct);
        return brutos
            .Select(b => (b, Obra: b.ObraId is { } id && obras.TryGetValue(id, out var n) ? n : "(sem obra)"))
            .Where(x => !ignoradas.Contains(x.Obra))
            .GroupBy(x => (x.b.Documento, x.b.FaltaDe, x.Obra, x.b.Responsavel, x.b.ObraId))
            .Select(g => new PendenciaAssinatura(g.Key.Documento, g.Key.FaltaDe, g.Key.Obra, g.Key.Responsavel, g.Count(), g.Min(x => x.b.Data),
                g.Key.ObraId))
            .ToList();
    }
}
