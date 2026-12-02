using AAHBRANT.SST.Application.Common;
using AAHBRANT.SST.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AAHBRANT.SST.Application.Relatorios;

// Entradas do ponto de um dia já prontas para a regra do confronto: CPF trocado pelo CpfHash (o CPF em texto é
// descartado aqui e nunca chega à regra, ao log nem à imagem) e os CpfHash que existem no cadastro do SST.
// MotivoIndisponivel preenchido = não foi possível ler o G-RH; o relatório sai com o aviso de indisponível.
public sealed record PontoDoDiaConfronto(
    IReadOnlyList<EntradaPontoConfronto> Entradas,
    IReadOnlySet<string> CpfHashesCadastrados,
    DateTime? PosicaoEmBrasilia,
    string? MotivoIndisponivel = null)
{
    public bool Indisponivel => MotivoIndisponivel is not null;
}

// Lê o ponto do G-RH uma única vez por data enquanto existir (o GerarListasDePresencaCommand cria um por rodada,
// então vários DDS do mesmo dia numa rodada fazem uma só consulta). Qualquer falha vira "indisponível" com log de
// aviso sem dado pessoal: o relatório nunca deixa de sair por causa do ponto.
public sealed class LeitorPontoDoDia
{
    private readonly IPontoGrhClient _grh;
    private readonly ICpfHashService _cpfHash;
    private readonly IAppDbContext _db;
    private readonly ILogger _logger;
    private readonly Dictionary<DateOnly, PontoDoDiaConfronto> _porData = new();

    public LeitorPontoDoDia(IPontoGrhClient grh, ICpfHashService cpfHash, IAppDbContext db, ILogger logger)
    {
        _grh = grh;
        _cpfHash = cpfHash;
        _db = db;
        _logger = logger;
    }

    public async Task<PontoDoDiaConfronto> ObterAsync(DateOnly data, CancellationToken ct)
    {
        if (_porData.TryGetValue(data, out var lido)) return lido;
        lido = await LerAsync(data, ct);
        _porData[data] = lido;
        return lido;
    }

    private async Task<PontoDoDiaConfronto> LerAsync(DateOnly data, CancellationToken ct)
    {
        try
        {
            var dia = await _grh.ListarEntradasDoDiaAsync(data, ct);
            var entradas = new List<EntradaPontoConfronto>(dia.Entradas.Count);
            foreach (var e in dia.Entradas)
            {
                var digitos = CpfMascarador.ApenasDigitos(e.Cpf);
                if (digitos.Length == 0) continue; // sem CPF não há como cruzar com o cadastro
                entradas.Add(new EntradaPontoConfronto(_cpfHash.CalcularHash(digitos), e.PrimeiraEntradaBrasilia, e.EntradaEditada, e.Situacao));
            }

            var hashes = entradas.Select(e => e.CpfHash).Distinct().ToList();
            // Cadastro do SST inteiro (qualquer obra), sem o filtro de escopo por obra: separa "batida de alguém de
            // outra obra" (ignorada) de "batida sem cadastro" (só contada).
            var cadastrados = hashes.Count == 0
                ? new HashSet<string>(StringComparer.Ordinal)
                : (await _db.Trabalhadores.IgnoreQueryFilters()
                    .Where(t => t.Ativo && t.CpfHash != null && hashes.Contains(t.CpfHash))
                    .Select(t => t.CpfHash!)
                    .Distinct()
                    .ToListAsync(ct)).ToHashSet(StringComparer.Ordinal);

            return new PontoDoDiaConfronto(entradas, cadastrados, dia.PosicaoEmBrasilia);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            // Só o tipo da exceção: a mensagem de um driver pode trazer dado de conexão ou de linha lida.
            _logger.LogWarning("Confronto com o ponto indisponível para {Data:yyyy-MM-dd}: falha ao ler o G-RH ({TipoErro}).",
                data, ex.GetType().Name);
            return new PontoDoDiaConfronto(
                Array.Empty<EntradaPontoConfronto>(), new HashSet<string>(StringComparer.Ordinal), null, ConfrontoPontoDds.MotivoPontoForaDoAr);
        }
    }
}
