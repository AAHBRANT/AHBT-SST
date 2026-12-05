using System.Data;
using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Application.IntegracaoGsupri;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Domain.Enums;
using AAHBRANT.SST.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Infrastructure.Integracao.GNesis;

// Decisão da administração sobre as obras novas do G-NESIS. Só acesso global (como a integração do G-SUPRI).
// "Não é obra" não cria nada no SST: o centro de custo fica apenas neste registro, fora das listas de obras, e o sync nunca o reabre.
public class ObrasGNesisService(SstDbContext db, ICurrentUserService usuario, IIntegracaoGsupriService gsupri) : IObrasGNesisService
{
    private const int MaxCodigoObra = 30;

    private void ExigirGlobal()
    {
        if (!usuario.TemAcessoGlobal) throw new InvalidOperationException("A decisão sobre obras do G-NESIS exige administração com acesso global.");
    }

    public async Task<IReadOnlyList<ObraGNesisDto>> ListarAsync(string? decisao, CancellationToken ct)
    {
        ExigirGlobal();
        var consulta = db.Set<ObraGNesis>().AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(decisao))
        {
            if (!Enum.TryParse<DecisaoObraGNesis>(decisao.Trim(), true, out var d) || !Enum.IsDefined(d))
                throw new InvalidOperationException("Decisão inválida. Use Pendente, Ativada ou NaoEhObra.");
            consulta = consulta.Where(o => o.Decisao == d);
        }
        var lista = await consulta.OrderBy(o => o.CodigoExterno).ToListAsync(ct);
        var ids = lista.Where(o => o.ObraId != null).Select(o => o.ObraId!.Value).Distinct().ToList();
        var codigos = ids.Count == 0 ? [] : await db.Obras.IgnoreQueryFilters().Where(o => ids.Contains(o.Id))
            .Select(o => new { o.Id, o.Codigo }).ToDictionaryAsync(o => o.Id, o => o.Codigo, ct);
        return lista.Select(o => Dto(o, o.ObraId is { } id && codigos.TryGetValue(id, out var c) ? c : null)).ToList();
    }

    public async Task<ObraGNesisDto> AtivarAsync(Guid id, CancellationToken ct)
    {
        ExigirGlobal();
        var r = await CarregarAsync(id, ct);
        if (r.Decisao != DecisaoObraGNesis.Pendente)
            throw new ConflitoGsupriException(r.Decisao == DecisaoObraGNesis.Ativada
                ? "Esta obra já foi ativada no SST."
                : "Esta obra está marcada como \"Não é obra\". Use Desfazer antes de ativar.");
        var codigo = r.CodigoExterno;
        if (codigo.Length > MaxCodigoObra)
            throw new ConflitoGsupriException($"O código {codigo} tem mais de {MaxCodigoObra} caracteres e não cabe no cadastro de obras do SST. Nada foi criado.");
        // O índice de código da obra vale também para obras excluídas (soft delete), por isso ignora o filtro.
        if (await db.Obras.IgnoreQueryFilters().AnyAsync(o => o.Codigo == codigo, ct))
            throw new ConflitoGsupriException($"Já existe uma obra com o código {codigo} no SST. Nada foi criado. Vincule o código à obra existente na aba do G-SUPRI ou ajuste o cadastro.");
        if (await db.Set<GsupriObra>().IgnoreQueryFilters().AnyAsync(v => v.CodigoExterno == codigo, ct))
            throw new ConflitoGsupriException($"O código {codigo} já está ligado a uma obra do SST. Nada foi criado.");

        await using var tx = db.Database.IsRelational()
            ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct) : null;
        var obra = new Obra
        {
            Codigo = codigo, Nome = r.Nome.Trim(), Status = StatusObra.EmAndamento, // centro de custo ATIVO no G-NESIS
            Endereco = r.Endereco, Cidade = r.Cidade, Uf = r.Uf, Cep = r.Cep,
        };
        db.Obras.Add(obra);
        await db.SaveChangesAsync(ct);
        await gsupri.VincularObraAsync(new VincularObraGsupri(codigo, obra.Id), ct);
        r.Decisao = DecisaoObraGNesis.Ativada; r.DecisaoAutomatica = false; r.ObraId = obra.Id;
        r.DecididaEmUtc = DateTime.UtcNow; r.DecididaPor = usuario.UsuarioId;
        await db.SaveChangesAsync(ct);
        if (tx != null) await tx.CommitAsync(ct);
        return Dto(r, obra.Codigo);
    }

    public async Task<ObraGNesisDto> MarcarNaoEhObraAsync(Guid id, CancellationToken ct)
    {
        ExigirGlobal();
        var r = await CarregarAsync(id, ct);
        if (r.Decisao == DecisaoObraGNesis.Ativada)
            throw new ConflitoGsupriException("Esta obra já foi ativada no SST e não pode ser marcada como \"Não é obra\".");
        if (r.Decisao == DecisaoObraGNesis.NaoEhObra && !r.DecisaoAutomatica) return Dto(r, null);
        r.Decisao = DecisaoObraGNesis.NaoEhObra; r.DecisaoAutomatica = false; r.ObraId = null;
        r.DecididaEmUtc = DateTime.UtcNow; r.DecididaPor = usuario.UsuarioId;
        await db.SaveChangesAsync(ct);
        return Dto(r, null);
    }

    public async Task<ObraGNesisDto> DesfazerAsync(Guid id, CancellationToken ct)
    {
        ExigirGlobal();
        var r = await CarregarAsync(id, ct);
        if (r.Decisao != DecisaoObraGNesis.NaoEhObra)
            throw new ConflitoGsupriException(r.Decisao == DecisaoObraGNesis.Ativada
                ? "Obras ativadas não podem ser desfeitas aqui. O vínculo com o G-NESIS é permanente."
                : "Esta obra já está aguardando decisão.");
        r.Decisao = DecisaoObraGNesis.Pendente; r.DecisaoAutomatica = false; r.ObraId = null;
        r.DecididaEmUtc = null; r.DecididaPor = null;
        await db.SaveChangesAsync(ct);
        return Dto(r, null);
    }

    private async Task<ObraGNesis> CarregarAsync(Guid id, CancellationToken ct) =>
        await db.Set<ObraGNesis>().SingleOrDefaultAsync(o => o.Id == id, ct)
            ?? throw new KeyNotFoundException("Obra do G-NESIS não encontrada.");

    private static bool PareceAdministrativa(string nome) =>
        nome.Contains("matriz", StringComparison.OrdinalIgnoreCase) || nome.Contains("filial", StringComparison.OrdinalIgnoreCase);

    private static ObraGNesisDto Dto(ObraGNesis o, string? obraCodigo) =>
        new(o.Id, o.CodigoExterno, o.Nome, o.NomeCompleto, o.StatusGNesis,
            string.IsNullOrWhiteSpace(o.Cidade) ? null : string.IsNullOrWhiteSpace(o.Uf) ? o.Cidade : $"{o.Cidade}/{o.Uf}",
            o.Decisao.ToString(), o.DecisaoAutomatica, o.ObraId, obraCodigo, o.DecididaEmUtc, PareceAdministrativa(o.Nome),
            o.Decisao == DecisaoObraGNesis.Ativada && o.StatusGNesis == "ARQUIVADO");
}
