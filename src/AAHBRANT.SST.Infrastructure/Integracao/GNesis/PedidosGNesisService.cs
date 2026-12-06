using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Application.IntegracaoGsupri;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Infrastructure.Integracao.GNesis;

// Leitura da aba de estoque. O escopo vem das obras permitidas do usuário, nunca do corpo da requisição.
public class PedidosGNesisService(SstDbContext db, ICurrentUserService usuario) : IPedidosGNesisService
{
    public async Task<PedidosACaminhoDto> ListarPorObraAsync(Guid obraId, CancellationToken ct)
    {
        if (!usuario.TemAcessoGlobal && !usuario.ObrasPermitidas.Contains(obraId))
            throw new KeyNotFoundException("Obra não encontrada.");

        var linhas = await db.Set<PedidoGNesisItem>().AsNoTracking()
            .Where(x => x.ObraId == obraId && x.EmAberto && x.QuantidadePendente > 0)
            .ToListAsync(ct);
        var atualizado = linhas.Count == 0
            ? await db.Set<PedidoGNesisItem>().AsNoTracking().MaxAsync(x => (DateTime?)x.VistoEmUtc, ct)
            : linhas.Max(x => x.VistoEmUtc);

        var codigos = linhas.Select(l => l.ProdutoCodigo).Distinct().ToList();
        var vinculos = (await db.Set<GsupriProduto>().AsNoTracking()
                .Where(p => codigos.Contains(p.CodigoExterno) && p.Categoria != "IGNORAR")
                .Select(p => new { p.CodigoExterno, p.Unidade, p.Categoria, p.CatalogoId, p.Tamanho, p.FatorConversao })
                .ToListAsync(ct))
            .GroupBy(p => (p.CodigoExterno, p.Unidade)).ToDictionary(g => g.Key, g => g.First());

        var ids = vinculos.Values.Where(v => v.CatalogoId != null).Select(v => v.CatalogoId!.Value).Distinct().ToList();
        var nomes = new Dictionary<Guid, string>();
        foreach (var c in await db.CatalogoEpis.AsNoTracking().Where(c => ids.Contains(c.Id)).Select(c => new { c.Id, c.Nome }).ToListAsync(ct)) nomes[c.Id] = c.Nome;
        foreach (var c in await db.CatalogoEpcs.AsNoTracking().Where(c => ids.Contains(c.Id)).Select(c => new { c.Id, c.Nome }).ToListAsync(ct)) nomes[c.Id] = c.Nome;
        foreach (var c in await db.CatalogoUniformes.AsNoTracking().Where(c => ids.Contains(c.Id)).Select(c => new { c.Id, c.Nome }).ToListAsync(ct)) nomes[c.Id] = c.Nome;

        var agora = DateTimeOffset.UtcNow;
        var itens = linhas.Select(l =>
        {
            var atrasado = l.Atrasado || (l.PrazoEfetivo is { } prazo && prazo < agora);
            var parcial = l.StatusPedido == "ENTREGUE_PARCIALMENTE" || l.QuantidadeRecebida > 0;
            if (vinculos.TryGetValue((l.ProdutoCodigo, l.Unidade), out var v) && v.CatalogoId is { } catalogoId)
            {
                var fator = v.FatorConversao > 0 ? v.FatorConversao : 1;
                return new PedidoACaminhoItemDto(l.PedidoCodigo, v.Categoria, catalogoId, nomes.GetValueOrDefault(catalogoId, l.Descricao),
                    string.IsNullOrWhiteSpace(v.Tamanho) ? null : v.Tamanho,
                    Math.Floor(l.QuantidadePendente * fator), Math.Floor(l.QuantidadePedida * fator), Math.Floor(l.QuantidadeRecebida * fator), "un",
                    l.PrazoEfetivo, l.PrazoOriginal, l.Adiamentos, atrasado, parcial, l.FornecedorNome);
            }
            return new PedidoACaminhoItemDto(l.PedidoCodigo, "A_CONFIRMAR", null, l.Descricao, null,
                l.QuantidadePendente, l.QuantidadePedida, l.QuantidadeRecebida, l.Unidade.ToLowerInvariant(),
                l.PrazoEfetivo, l.PrazoOriginal, l.Adiamentos, atrasado, parcial, l.FornecedorNome);
        })
        .OrderByDescending(i => i.Atrasado).ThenBy(i => i.PrazoEfetivo ?? DateTimeOffset.MaxValue).ThenBy(i => i.Nome)
        .ToList();

        return new PedidosACaminhoDto(obraId, atualizado, itens);
    }
}
