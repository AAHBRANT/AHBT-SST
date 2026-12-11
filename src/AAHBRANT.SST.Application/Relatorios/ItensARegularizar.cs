using System.Security.Cryptography;
using AAHBRANT.SST.Application.Alertas.Motor;
using AAHBRANT.SST.Application.Common;
using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Domain.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.Relatorios;

// Itens a regularizar (11/12/2026): o aviso diário de itens vencidos também sai no WhatsApp, num resumo (a Meta
// limita o texto a 1.024 caracteres e não aceita quebra de linha nas partes variáveis). O botão "Ver no SST" abre a
// tela Itens a regularizar, com a mesma lista do aviso, só das obras de quem recebeu.
public static class ItensARegularizar
{
    public const string Modelo = "itens_a_regularizar";
    public const string CaminhoTela = "itens-a-regularizar";
    public const string EntidadeTipo = "ItensARegularizar";

    // Parâmetros do modelo: {{1}} primeiro nome, {{2}} "4 itens", {{3}} por tipo, {{4}} por obra, {{5}} mais antigo.
    public static string[] Parametros(string nome, List<ItemVencido> itens)
    {
        var primeiroNome = nome.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? nome;
        var quantidade = itens.Count == 1 ? "1 item" : $"{itens.Count} itens";
        var porObra = string.Join(" · ", itens.GroupBy(i => i.ObraNome)
            .OrderByDescending(g => g.Count()).ThenBy(g => g.Key)
            .Select(g => $"{g.Key}: {g.Count()}"));
        var antigo = itens.OrderByDescending(i => i.DiasVencido).First();
        var maisAntigo = $"{antigo.Descricao} ({antigo.ObraNome}), há {antigo.DiasVencido} {(antigo.DiasVencido == 1 ? "dia" : "dias")}";
        return new[]
        {
            Cortar(primeiroNome, 60),
            quantidade,
            Cortar(EnviarAvisoDocumentosVencidosCommandHandler.ResumoPorCategoria(itens), 250),
            Cortar(porObra, 250),
            Cortar(maisAntigo, 250),
        };
    }

    // Onde o item se regulariza no SST (caminho da HashRouter, sem o "#").
    public static string CaminhoItem(ItemVencido item, IReadOnlyDictionary<Guid, (string OrigemTipo, Guid OrigemId)> origensAcao)
    {
        switch (item.EntidadeOrigemTipo)
        {
            case "Aso" or "ExamesFuncaoTrabalhador" or "Treinamento" or "EntregaEpi" or "Trabalhador" when item.TrabalhadorId is { } t:
                return $"/pessoas/{t}";
            case "Pcmso":
                return $"/prevencao/pcmso/{item.OrigemId}";
            case "PgrTermino":
                return $"/prevencao/pgr/{item.OrigemId}";
            case "AtivoSst":
                return "/operacao/identificacao";
            case DocumentoEmpresaTerceirizadaAlertaProvider.TipoOrigem:
                return "/terceirizados";
            case nameof(AcaoPlano) when origensAcao.TryGetValue(item.OrigemId, out var o):
                return o.OrigemTipo switch
                {
                    "Acidente" => $"/acidentes/{o.OrigemId}",
                    "NaoConformidade" => $"/nao-conformidades/{o.OrigemId}",
                    "Pcmso" => $"/prevencao/pcmso/{o.OrigemId}",
                    "ReuniaoCipa" => $"/operacao/cipa/reuniao/{o.OrigemId}",
                    _ => "/alertas",
                };
            default:
                return "/alertas";
        }
    }

    public static async Task<Dictionary<Guid, (string OrigemTipo, Guid OrigemId)>> OrigensDasAcoesAsync(
        IAppDbContext db, IEnumerable<ItemVencido> itens, CancellationToken ct)
    {
        var ids = itens.Where(i => i.EntidadeOrigemTipo == nameof(AcaoPlano)).Select(i => i.OrigemId).Distinct().ToList();
        if (ids.Count == 0) return new();
        return (await db.AcoesPlano.IgnoreQueryFilters().AsNoTracking()
                .Where(a => ids.Contains(a.Id)).Select(a => new { a.Id, a.OrigemTipo, a.OrigemId }).ToListAsync(ct))
            .ToDictionary(a => a.Id, a => (a.OrigemTipo, a.OrigemId));
    }

    internal static string NovoToken() => Convert.ToHexString(RandomNumberGenerator.GetBytes(12)).ToLowerInvariant();

    internal static string Cortar(string s, int max) => s.Length <= max ? s : s[..(max - 1)] + "…";
}

public record ItemARegularizarDto(
    string Tipo, string Item, Guid? ObraId, string Obra, DateTime Prazo, int Dias, string Caminho);

public record ItensARegularizarDto(bool RecebeAviso, List<ItemARegularizarDto> Itens);

// Tela Itens a regularizar: a lista exata do aviso para a pessoa logada (Envios automáticos › Itens vencidos das
// obras). Quem não está entre os destinatários vê os itens das obras que pode acessar (escopo por obra).
public record ListarItensARegularizarQuery(DateTime? HojeBrasilia = null) : IRequest<ItensARegularizarDto>;

public class ListarItensARegularizarQueryHandler : IRequestHandler<ListarItensARegularizarQuery, ItensARegularizarDto>
{
    private readonly IAppDbContext _db;
    private readonly IEnumerable<IAlertaOrigemProvider> _providers;
    private readonly ICurrentUserService _usuario;

    public ListarItensARegularizarQueryHandler(IAppDbContext db, IEnumerable<IAlertaOrigemProvider> providers, ICurrentUserService usuario)
    {
        _db = db;
        _providers = providers;
        _usuario = usuario;
    }

    public async Task<ItensARegularizarDto> Handle(ListarItensARegularizarQuery request, CancellationToken ct)
    {
        var hoje = (request.HojeBrasilia ?? FusoBrasilia.Agora()).Date;
        var itens = await EnviarAvisoDocumentosVencidosCommandHandler.ListarItensVencidosAsync(_db, _providers, hoje, ct);

        var recebe = false;
        if (_usuario.UsuarioId is { } id)
        {
            var porUsuario = await EnviarAvisoDocumentosVencidosCommandHandler.AgruparPorResponsavelAsync(_db, itens, ct);
            var meu = porUsuario.FirstOrDefault(p => p.Key.Id == id);
            if (meu.Key is not null)
            {
                recebe = true;
                itens = meu.Value;
            }
            else
            {
                // Destinatário sem nenhum item hoje: lista vazia (não cai no escopo geral).
                var linhas = await DestinatariosEnvio.LinhasAsync(_db, TipoRelatorio.AvisoDocumentosVencidos, ct);
                recebe = linhas.Any(l => l.UsuarioId == id);
                if (recebe) itens = new();
            }
        }

        var origens = await ItensARegularizar.OrigensDasAcoesAsync(_db, itens, ct);
        var lista = itens
            .OrderByDescending(i => i.DiasVencido).ThenBy(i => i.ObraNome)
            .Select(i => new ItemARegularizarDto(i.Categoria, i.Descricao, i.ObraId, i.ObraNome, i.Vencimento, i.DiasVencido,
                ItensARegularizar.CaminhoItem(i, origens)))
            .ToList();
        return new ItensARegularizarDto(recebe, lista);
    }
}
