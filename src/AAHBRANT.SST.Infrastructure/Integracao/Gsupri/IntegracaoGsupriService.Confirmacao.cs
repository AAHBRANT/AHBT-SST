using System.Text.Json;
using AAHBRANT.SST.Application.IntegracaoGsupri;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Infrastructure.Integracao.GNesis;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Infrastructure.Integracao.Gsupri;

// Pop-up "Material recebido para confirmar" (técnico de segurança da obra). O escopo vem das obras permitidas do
// usuário, nunca do corpo da requisição. Quem tem acesso global (administração) só enxerga o que está parado há
// DiasParaCobrarAdministracao dias ou mais, para cobrar o técnico sem inundar a administração.
public partial class IntegracaoGsupriService : IConfirmacoesMaterialService
{
    internal const int DiasParaCobrarAdministracao = 2;
    private static readonly HashSet<string> UnidadesSimples = ["UN", "UND", "UNID", "PAR", "PC", "PCS", "PÇ", "PEÇA"];

    private IQueryable<GsupriRecebimento> RecebimentosComMaterialPendente(string? codigo = null, string? unidade = null)
    {
        var consulta = db.Set<GsupriRecebimento>().Include(r => r.Itens)
            .Where(r => r.ObraId != null && r.Itens.Any(i => i.ProdutoVinculoId == null && i.Pendencia == PendenciaProdutoSemVinculo
                && (codigo == null || i.ProdutoCodigo == codigo) && (unidade == null || i.Unidade == unidade)));
        if (!usuario.TemAcessoGlobal)
        {
            var obras = usuario.ObrasPermitidas.ToList();
            consulta = consulta.Where(r => obras.Contains(r.ObraId!.Value));
        }
        return consulta;
    }

    public async Task<ConfirmacoesMaterialDto> ListarAsync(CancellationToken ct)
    {
        var recebimentos = await RecebimentosComMaterialPendente().AsNoTracking().OrderBy(r => r.CreatedAtUtc).ToListAsync(ct);
        var agora = DateTime.UtcNow;
        var linhas = new List<(Guid ObraId, string Produto, string Unidade, ItemGsupriPayload Item, string Nota, DateTimeOffset Em, DateTime Chegou, string Pedido)>();
        foreach (var r in recebimentos)
        {
            var payload = JsonSerializer.Deserialize<RecebimentoGsupriPayload>(r.DadosJson);
            if (payload == null) continue;
            foreach (var local in r.Itens.Where(i => i.ProdutoVinculoId == null && i.Pendencia == PendenciaProdutoSemVinculo))
                if (payload.Itens.FirstOrDefault(p => p.ItemId == local.ItemExternoId) is { } item)
                    linhas.Add((r.ObraId!.Value, local.ProdutoCodigo, local.Unidade, item, payload.NumeroNota, payload.RecebidoEm, r.CreatedAtUtc, payload.PedidoId));
        }
        if (usuario.TemAcessoGlobal)
            linhas = linhas.Where(l => (agora - l.Chegou).TotalDays >= DiasParaCobrarAdministracao).ToList();

        var catalogos = await CatalogosAsync(ct);
        // Prazo previsto pelo pedido do G-NESIS ("A caminho"), mesmo que o pedido já tenha sido fechado.
        var pedidosCodigos = linhas.Select(l => l.Pedido).Where(p => !string.IsNullOrWhiteSpace(p)).Distinct().ToList();
        var prazos = pedidosCodigos.Count == 0
            ? new Dictionary<(string, string, string), DateTimeOffset?>()
            : (await db.Set<PedidoGNesisItem>().AsNoTracking().Where(p => pedidosCodigos.Contains(p.PedidoCodigo))
                .Select(p => new { p.PedidoCodigo, p.ProdutoCodigo, p.Unidade, p.PrazoEfetivo }).ToListAsync(ct))
                .GroupBy(p => (p.PedidoCodigo, p.ProdutoCodigo, p.Unidade)).ToDictionary(g => g.Key, g => g.Max(x => x.PrazoEfetivo));
        var obraIds = linhas.Select(l => l.ObraId).Distinct().ToList();
        var obras = obraIds.Count == 0
            ? new Dictionary<Guid, (string Nome, string Codigo)>()
            : (await db.Obras.IgnoreQueryFilters().Where(o => obraIds.Contains(o.Id)).Select(o => new { o.Id, o.Nome, o.Codigo }).ToListAsync(ct))
                .ToDictionary(o => o.Id, o => (o.Nome, o.Codigo));

        var resultado = linhas.GroupBy(l => l.ObraId).Where(g => obras.ContainsKey(g.Key)).Select(g =>
        {
            var obra = obras[g.Key];
            var itens = g.GroupBy(l => (l.Produto, l.Unidade)).Select(p =>
            {
                var primeiro = p.First();
                var notas = p.Select(x => x.Nota).Distinct().ToList();
                var sugestao = ClassificadorGNesis.SugerirCategoria(primeiro.Item.Descricao);
                Guid? catalogoId = null; var maisDeUm = false;
                if (sugestao is { } s)
                {
                    var palavra = ClassificadorGNesis.Normalizar(s.Palavra);
                    var candidatos = catalogos.Nomes[s.Categoria]
                        .Where(c => ClassificadorGNesis.ContemPalavra(ClassificadorGNesis.Normalizar(c.Nome), palavra)).ToList();
                    if (candidatos.Count == 1) catalogoId = candidatos[0].Id;
                    maisDeUm = candidatos.Count > 1;
                }
                return new ItemConfirmacaoMaterialDto(p.Key.Produto, p.Key.Unidade, primeiro.Item.Descricao,
                    p.Sum(x => x.Item.QuantidadeRecebida), notas.Count == 1 ? notas[0] : $"{notas.Count} notas",
                    p.Max(x => x.Em), (int)(agora - p.Min(x => x.Chegou)).TotalDays, !UnidadesSimples.Contains(p.Key.Unidade),
                    sugestao?.Categoria, sugestao?.Palavra, catalogoId, maisDeUm,
                    primeiro.Pedido, prazos.GetValueOrDefault((primeiro.Pedido, p.Key.Produto, p.Key.Unidade)));
            }).OrderBy(i => i.Descricao, StringComparer.OrdinalIgnoreCase).ToList();
            return new ObraConfirmacaoMaterialDto(g.Key, obra.Nome, obra.Codigo, itens);
        }).OrderBy(o => o.ObraNome, StringComparer.OrdinalIgnoreCase).ToList();

        return new ConfirmacoesMaterialDto(resultado, catalogos.Opcoes);
    }

    public async Task<ResultadoConfirmacaoMaterialDto> ConfirmarAsync(ConfirmarMaterialGsupri dados, CancellationToken ct)
    {
        var codigo = Codigo(dados.ProdutoCodigo); var unidade = Codigo(dados.Unidade); var categoria = Codigo(dados.Categoria);
        if (categoria == "IGNORAR") throw new InvalidOperationException("Para ignorar o material use \"Não é do SST\".");
        return await ConfirmarCoreAsync(codigo, unidade,
            new VincularProdutoGsupri(codigo, unidade, categoria, dados.CatalogoId, dados.Tamanho, dados.FatorConversao), ct);
    }

    public Task<ResultadoConfirmacaoMaterialDto> NaoEhSstAsync(NaoEhSstMaterialGsupri dados, CancellationToken ct)
    {
        var codigo = Codigo(dados.ProdutoCodigo); var unidade = Codigo(dados.Unidade);
        return ConfirmarCoreAsync(codigo, unidade, new VincularProdutoGsupri(codigo, unidade, "IGNORAR", null, "", 1), ct);
    }

    private async Task<ResultadoConfirmacaoMaterialDto> ConfirmarCoreAsync(string codigo, string unidade, VincularProdutoGsupri vinculo, CancellationToken ct)
    {
        // Só vale para material pendente nas obras do usuário: o técnico de uma obra não decide o de outra.
        var ids = await RecebimentosComMaterialPendente(codigo, unidade).AsNoTracking().Select(r => r.Id).ToListAsync(ct);
        if (ids.Count == 0)
            throw new KeyNotFoundException("Este material não está mais aguardando confirmação. Atualize a lista.");

        await VincularProdutoCoreAsync(vinculo, ct);

        // O vínculo já está salvo. Uma falha ao reprocessar um recebimento não desfaz o vínculo: o Worker reprocessa a cada ciclo.
        int reprocessados = 0, comPendencia = 0;
        foreach (var id in ids)
        {
            try
            {
                var r = await ReprocessarCoreAsync(id, ct);
                reprocessados++;
                if (r.Status != "Processado") comPendencia++;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                comPendencia++;
                db.ChangeTracker.Clear();
            }
        }
        return new ResultadoConfirmacaoMaterialDto(reprocessados, comPendencia);
    }

    private record CatalogosConfirmacao(IReadOnlyDictionary<string, List<OpcaoGsupriDto>> Opcoes, IReadOnlyDictionary<string, List<OpcaoGsupriDto>> Nomes);

    // Opcoes mostram fabricante e CA para o técnico distinguir variantes; Nomes só o nome, usado para casar a sugestão.
    private async Task<CatalogosConfirmacao> CatalogosAsync(CancellationToken ct)
    {
        var epi = await db.CatalogoEpis.AsNoTracking().OrderBy(p => p.Nome).Select(p => new { p.Id, p.Nome, p.Fabricante, p.CertificadoAprovacaoNumero }).ToListAsync(ct);
        var epc = await db.CatalogoEpcs.AsNoTracking().OrderBy(p => p.Nome).Select(p => new OpcaoGsupriDto(p.Id, p.Nome)).ToListAsync(ct);
        var uniforme = await db.CatalogoUniformes.AsNoTracking().OrderBy(p => p.Nome).Select(p => new OpcaoGsupriDto(p.Id, p.Nome)).ToListAsync(ct);
        var epiOpcoes = epi.Select(p => new OpcaoGsupriDto(p.Id,
            p.Nome + (p.Fabricante != null ? " · " + p.Fabricante : "") + (p.CertificadoAprovacaoNumero != null ? " · CA " + p.CertificadoAprovacaoNumero : ""))).ToList();
        return new CatalogosConfirmacao(
            new Dictionary<string, List<OpcaoGsupriDto>> { ["EPI"] = epiOpcoes, ["EPC"] = epc, ["UNIFORME"] = uniforme },
            new Dictionary<string, List<OpcaoGsupriDto>> { ["EPI"] = epi.Select(p => new OpcaoGsupriDto(p.Id, p.Nome)).ToList(), ["EPC"] = epc, ["UNIFORME"] = uniforme });
    }
}
