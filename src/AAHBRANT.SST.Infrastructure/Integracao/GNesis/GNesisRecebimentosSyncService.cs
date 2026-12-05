using System.Text.Json;
using AAHBRANT.SST.Application.IntegracaoGsupri;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AAHBRANT.SST.Infrastructure.Integracao.GNesis;

public record ResultadoGNesisSync(int Lidos, int Enviados, int SemMudanca, int Reprocessados, int Falhas, bool Simulado);

// Uma rodada de leitura do G-NESIS. Idempotente: relê a janela inteira e só gera nova versão quando o conteúdo mudou.
// Registra em log apenas códigos (nunca preços, valores de NF ou links).
public class GNesisRecebimentosSyncService(
    IGNesisClient client, IIntegracaoGsupriService gsupri, SstDbContext db,
    IOptions<GNesisOptions> opcoes, ILogger<GNesisRecebimentosSyncService> log)
{
    private static readonly string[] StatusPendentes = ["Pendente", "PendenteRegularizacao"];

    public async Task<ResultadoGNesisSync> SincronizarAsync(DateTimeOffset agora, CancellationToken ct)
    {
        var o = opcoes.Value;
        var corte = o.AplicarRecebimentosAPartirDe ?? throw new InvalidOperationException(
            "GNesis:AplicarRecebimentosAPartirDe é obrigatório: evita somar ao estoque entradas que já estão na contagem física.");
        var desde = agora.AddDays(-Math.Max(1, o.JanelaDias));
        if (desde < corte) desde = corte;

        var recebimentos = (await client.ListarRecebimentosAsync(desde, ct))
            .Where(r => r.DataRecebimento is { } d && d >= corte).OrderBy(r => r.DataRecebimento).ToList();

        var produtos = await db.Set<GsupriProduto>().AsNoTracking()
            .Select(p => new { p.CodigoExterno, p.Unidade, p.Categoria }).ToListAsync(ct);
        var filtro = new FiltroGNesis(
            produtos.Where(p => p.Categoria != "IGNORAR").Select(p => (p.CodigoExterno, p.Unidade)).ToHashSet(),
            produtos.Where(p => p.Categoria == "IGNORAR").Select(p => (p.CodigoExterno, p.Unidade)).ToHashSet(),
            o.PalavrasChaveDescoberta, o.PalavrasExcluidasDescoberta);

        int enviados = 0, semMudanca = 0, reprocessados = 0, falhas = 0;
        foreach (var r in recebimentos)
        {
            var novo = GNesisRecebimentoMapper.Mapear(r, filtro);
            if (novo == null) continue;
            try
            {
                var atual = await db.Set<GsupriRecebimento>().AsNoTracking()
                    .Where(x => x.RecebimentoExternoId == novo.RecebimentoId)
                    .Select(x => new { x.Id, x.Versao, x.DadosJson, x.Status }).SingleOrDefaultAsync(ct);

                if (atual != null && MesmoConteudo(novo, atual.DadosJson))
                {
                    // Vínculo de obra/produto feito depois não muda o conteúdo: reprocessa o que ficou pendente.
                    if (!o.Simular && StatusPendentes.Contains(atual.Status))
                    { await gsupri.ReprocessarAsync(atual.Id, ct); reprocessados++; }
                    else semMudanca++;
                    continue;
                }

                var versao = (atual?.Versao ?? 0) + 1;
                if (o.Simular)
                {
                    log.LogInformation("[Simulação G-NESIS] Recebimento {Recebimento} v{Versao}: {Itens} item(ns), obra {Obra}.",
                        novo.RecebimentoId, versao, novo.Itens.Count, novo.ObraCodigo);
                    enviados++;
                    continue;
                }
                await gsupri.ReceberAsync(novo with { EventoId = $"GNESIS-{novo.RecebimentoId}-V{versao}", Versao = versao }, ct);
                enviados++;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Um recebimento problemático não pode travar os demais.
                falhas++;
                log.LogWarning(ex, "G-NESIS: falha ao processar o recebimento {Recebimento}.", novo.RecebimentoId);
            }
            finally
            {
                // Evita arrastar entidades de uma tentativa que falhou para o próximo recebimento.
                db.ChangeTracker.Clear();
            }
        }
        return new ResultadoGNesisSync(recebimentos.Count, enviados, semMudanca, reprocessados, falhas, o.Simular);
    }

    private static string Chave(RecebimentoGsupriPayload p) => JsonSerializer.Serialize(p with { EventoId = "", Versao = 0 });

    private static bool MesmoConteudo(RecebimentoGsupriPayload novo, string jsonGuardado)
    {
        var guardado = JsonSerializer.Deserialize<RecebimentoGsupriPayload>(jsonGuardado);
        return guardado != null && Chave(guardado) == Chave(novo);
    }
}
