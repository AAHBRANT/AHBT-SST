using AAHBRANT.SST.Application.AcoesPlano.Commands;
using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Application.Common.Seguranca;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.AcoesPlano;

// Evidência da ação do plano (08/12/2026, mockup docs/mockups/relatorio-registro-ocorrencia-2026-12-08.html).
// Pedido do usuário: "o plano de ação diz concluída, mas cadê a prova?". A ação que se resolve por
// inspeção ou DDS só conclui quando o documento específico é vinculado — e o sistema só aceita
// inspeção Concluída (que só existe depois de assinada) e DDS encerrado (que exige a assinatura do
// técnico). O vínculo aparece na linha do plano com botão para abrir e o documento sai anexado ao PDF.

public record EvidenciaDisponivelDto(Guid Id, string Tipo, string Resumo, DateTime Data, bool Selecionavel, string? Motivo);

public static class EvidenciaAcaoPlano
{
    public static async Task<Dictionary<Guid, string>> ResumirInspecoesAsync(IAppDbContext db, IReadOnlyCollection<Guid> ids, CancellationToken ct)
    {
        if (ids.Count == 0) return new();
        var linhas = await db.Inspecoes.IgnoreQueryFilters().AsNoTracking()
            .Where(i => ids.Contains(i.Id))
            .Select(i => new
            {
                i.Id, i.NumeroDocumento, i.Data, i.TipoInspecao,
                Modelo = i.ChecklistModelo != null ? i.ChecklistModelo.Nome : null,
                Tema = i.ItemInspecionavel != null && i.ItemInspecionavel.TemaInspecao != null ? i.ItemInspecionavel.TemaInspecao.Nome : null,
                Responsavel = i.ResponsavelUsuario != null ? i.ResponsavelUsuario.Nome : null,
            })
            .ToListAsync(ct);
        return linhas.ToDictionary(i => i.Id, i => Juntar(
            $"Inspeção nº {i.NumeroDocumento ?? "s/nº"}",
            i.Tema ?? i.Modelo ?? ResolucaoVinculadaAcaoPlano.DescreverTipoInspecao(i.TipoInspecao),
            i.Data.ToString("dd/MM/yyyy"),
            i.Responsavel));
    }

    public static async Task<Dictionary<Guid, string>> ResumirDdsAsync(IAppDbContext db, IReadOnlyCollection<Guid> ids, CancellationToken ct)
    {
        if (ids.Count == 0) return new();
        var linhas = await db.Dds.IgnoreQueryFilters().AsNoTracking()
            .Where(d => ids.Contains(d.Id))
            .Select(d => new
            {
                d.Id, d.NumeroDocumento, d.Data,
                Tema = d.CatalogoTemaDds != null ? d.CatalogoTemaDds.Nome : d.TemaLivreNome,
                Responsavel = d.ResponsavelUsuario != null ? d.ResponsavelUsuario.Nome : null,
            })
            .ToListAsync(ct);
        return linhas.ToDictionary(d => d.Id, d => Juntar(
            $"DDS nº {d.NumeroDocumento ?? "s/nº"}", d.Tema, d.Data.ToString("dd/MM/yyyy"), d.Responsavel));
    }

    // Preenche EvidenciaResumo nas ações do detalhe da ocorrência.
    public static async Task PreencherResumosAsync(IAppDbContext db, IReadOnlyCollection<AcaoPlanoDto> acoes, CancellationToken ct)
    {
        var inspecoes = await ResumirInspecoesAsync(db, acoes.Where(a => a.EvidenciaInspecaoId != null).Select(a => a.EvidenciaInspecaoId!.Value).Distinct().ToList(), ct);
        var dds = await ResumirDdsAsync(db, acoes.Where(a => a.EvidenciaDdsId != null).Select(a => a.EvidenciaDdsId!.Value).Distinct().ToList(), ct);
        foreach (var acao in acoes)
        {
            if (acao.EvidenciaInspecaoId is { } i && inspecoes.TryGetValue(i, out var ri)) acao.EvidenciaResumo = ri;
            else if (acao.EvidenciaDdsId is { } d && dds.TryGetValue(d, out var rd)) acao.EvidenciaResumo = rd;
        }
    }

    private static string Juntar(params string?[] partes) => string.Join(" · ", partes.Where(p => !string.IsNullOrWhiteSpace(p)));
}

// Lista as inspeções ou os DDS da obra da ocorrência para o usuário escolher. Os que ainda não podem
// ser vinculados (em andamento, sem assinatura) aparecem bloqueados, com o motivo.
public record ListarEvidenciasDisponiveisAcaoPlanoQuery(Guid AcaoId, string Tipo) : IRequest<List<EvidenciaDisponivelDto>>;

public class ListarEvidenciasDisponiveisAcaoPlanoQueryHandler : IRequestHandler<ListarEvidenciasDisponiveisAcaoPlanoQuery, List<EvidenciaDisponivelDto>>
{
    private const int Limite = 150;
    private readonly IAppDbContext _db;

    public ListarEvidenciasDisponiveisAcaoPlanoQueryHandler(IAppDbContext db) => _db = db;

    public async Task<List<EvidenciaDisponivelDto>> Handle(ListarEvidenciasDisponiveisAcaoPlanoQuery request, CancellationToken ct)
    {
        var acao = await _db.AcoesPlano.AsNoTracking().FirstOrDefaultAsync(a => a.Id == request.AcaoId, ct)
            ?? throw new KeyNotFoundException($"Ação de plano {request.AcaoId} não encontrada.");
        await _db.GarantirOrigemAcaoPlanoNoEscopoAsync(acao.OrigemTipo, acao.OrigemId, ct);
        var obraId = await ObraDaOrigemAsync(_db, acao, ct);

        if (string.Equals(request.Tipo, "Dds", StringComparison.OrdinalIgnoreCase))
        {
            var dds = await _db.Dds.AsNoTracking()
                .Where(d => d.ObraId == obraId && !d.SemExpediente)
                .OrderByDescending(d => d.Data).Take(Limite)
                .Select(d => new { d.Id, d.Data, d.Status })
                .ToListAsync(ct);
            var resumos = await EvidenciaAcaoPlano.ResumirDdsAsync(_db, dds.Select(d => d.Id).ToList(), ct);
            return dds.Select(d => new EvidenciaDisponivelDto(d.Id, "Dds", resumos.GetValueOrDefault(d.Id) ?? "DDS", d.Data,
                d.Status == StatusDds.Concluido,
                d.Status == StatusDds.Concluido ? null : "Em andamento — encerre e assine o DDS antes de vincular")).ToList();
        }

        var inspecoes = await _db.Inspecoes.AsNoTracking()
            .Where(i => i.ObraId == obraId)
            .OrderByDescending(i => i.Data).Take(Limite)
            .Select(i => new { i.Id, i.Data, i.Status })
            .ToListAsync(ct);
        var resumosInspecao = await EvidenciaAcaoPlano.ResumirInspecoesAsync(_db, inspecoes.Select(i => i.Id).ToList(), ct);
        return inspecoes.Select(i => new EvidenciaDisponivelDto(i.Id, "Inspecao", resumosInspecao.GetValueOrDefault(i.Id) ?? "Inspeção", i.Data,
            i.Status == StatusInspecao.Concluida,
            i.Status == StatusInspecao.Concluida ? null
                : i.Status == StatusInspecao.EmAndamento ? "Em andamento — finalize e assine antes de vincular"
                : "Falta assinatura — não pode vincular")).ToList();
    }

    internal static async Task<Guid> ObraDaOrigemAsync(IAppDbContext db, AcaoPlano acao, CancellationToken ct)
    {
        if (acao.OrigemTipo != nameof(Acidente))
            throw new InvalidOperationException("Vincular inspeção ou DDS só está disponível no plano de ação das ocorrências.");
        return await db.Acidentes.Where(a => a.Id == acao.OrigemId).Select(a => (Guid?)a.ObraId).FirstOrDefaultAsync(ct)
            ?? throw new KeyNotFoundException("Ocorrência da ação não encontrada.");
    }
}

// Vincula a inspeção OU o DDS e conclui a ação. Trocar = vincular outro documento por cima.
public record VincularEvidenciaAcaoPlanoCommand(Guid AcaoId, Guid? InspecaoId, Guid? DdsId, Guid? UsuarioAtualId) : IRequest;

public class VincularEvidenciaAcaoPlanoCommandHandler : IRequestHandler<VincularEvidenciaAcaoPlanoCommand>
{
    private readonly IAppDbContext _db;

    public VincularEvidenciaAcaoPlanoCommandHandler(IAppDbContext db) => _db = db;

    public async Task Handle(VincularEvidenciaAcaoPlanoCommand request, CancellationToken ct)
    {
        if ((request.InspecaoId is null) == (request.DdsId is null))
            throw new InvalidOperationException("Informe a inspeção ou o DDS a vincular (um dos dois).");

        var acao = await _db.AcoesPlano.FirstOrDefaultAsync(a => a.Id == request.AcaoId, ct)
            ?? throw new KeyNotFoundException($"Ação de plano {request.AcaoId} não encontrada.");
        await _db.GarantirOrigemAcaoPlanoNoEscopoAsync(acao.OrigemTipo, acao.OrigemId, ct);
        await AcaoPlanoOrigemAberta.GarantirAsync(_db, acao, ct);
        var obraId = await ListarEvidenciasDisponiveisAcaoPlanoQueryHandler.ObraDaOrigemAsync(_db, acao, ct);

        string resumo;
        if (request.InspecaoId is { } inspecaoId)
        {
            var inspecao = await _db.Inspecoes.AsNoTracking().Where(i => i.Id == inspecaoId)
                .Select(i => new { i.ObraId, i.Status }).FirstOrDefaultAsync(ct)
                ?? throw new KeyNotFoundException("Inspeção não encontrada.");
            if (inspecao.ObraId != obraId)
                throw new InvalidOperationException("A inspeção precisa ser da mesma obra da ocorrência.");
            if (inspecao.Status != StatusInspecao.Concluida)
                throw new InvalidOperationException("Só é possível vincular inspeção finalizada e assinada.");
            acao.EvidenciaInspecaoId = inspecaoId;
            acao.EvidenciaDdsId = null;
            resumo = (await EvidenciaAcaoPlano.ResumirInspecoesAsync(_db, new[] { inspecaoId }, ct)).GetValueOrDefault(inspecaoId) ?? "inspeção";
        }
        else
        {
            var ddsId = request.DdsId!.Value;
            var dds = await _db.Dds.AsNoTracking().Where(d => d.Id == ddsId)
                .Select(d => new { d.ObraId, d.Status }).FirstOrDefaultAsync(ct)
                ?? throw new KeyNotFoundException("DDS não encontrado.");
            if (dds.ObraId != obraId)
                throw new InvalidOperationException("O DDS precisa ser da mesma obra da ocorrência.");
            if (dds.Status != StatusDds.Concluido)
                throw new InvalidOperationException("Só é possível vincular DDS encerrado e assinado.");
            acao.EvidenciaDdsId = ddsId;
            acao.EvidenciaInspecaoId = null;
            resumo = (await EvidenciaAcaoPlano.ResumirDdsAsync(_db, new[] { ddsId }, ct)).GetValueOrDefault(ddsId) ?? "DDS";
        }

        const string prefixo = "Concluída com a evidência vinculada:";
        var textoEvidencia = $"{prefixo} {resumo}.";
        // Ação que já estava concluída com descrição própria (ex.: registros antigos): mantém o texto e acrescenta a evidência.
        var anterior = acao.DescricaoConclusao?.Trim();
        if (!string.IsNullOrEmpty(anterior))
        {
            var corte = anterior.IndexOf(prefixo, StringComparison.Ordinal);
            if (corte >= 0) anterior = anterior[..corte].Trim();
        }
        acao.DescricaoConclusao = string.IsNullOrEmpty(anterior) ? textoEvidencia : $"{anterior}\n{textoEvidencia}";

        if (acao.Status != StatusControleRisco.Concluido || acao.DataConclusao is null)
            acao.DataConclusao = DateTime.UtcNow;
        acao.Status = StatusControleRisco.Concluido;
        acao.ConcluidoPorUsuarioId ??= request.UsuarioAtualId;
        await _db.SaveChangesAsync(ct);
    }
}
