using AAHBRANT.SST.Infrastructure.Integracao.GNesis;

namespace AAHBRANT.SST.Infrastructure.Tests.GNesis;

public static class GNesisFabrica
{
    public static RecebimentoGNesis Recebimento(string codigo = "REC-1", decimal qtd = 120, string pedidoStatus = "RECEBIDO",
        string descricao = "Capacete branco", DateTimeOffset? data = null, List<NaoConformidadeGNesis>? ncs = null) =>
        new(codigo, "CC01", "PED-1", pedidoStatus,
            new FornecedorResumoGNesis("12.345.678/0001-90", "Fornecedor Exemplo"),
            data ?? new DateTimeOffset(2026, 12, 5, 14, 0, 0, TimeSpan.Zero),
            "12345", null,
            [new ItemRecebidoGNesis(101, "INS-001", descricao, "SC", qtd)],
            ncs ?? []);

    public static FiltroGNesis Filtro(bool vinculado = true, bool ignorado = false, string[]? palavras = null) =>
        new(vinculado ? new HashSet<(string, string)> { ("INS-001", "SC") } : new HashSet<(string, string)>(),
            ignorado ? new HashSet<(string, string)> { ("INS-001", "SC") } : new HashSet<(string, string)>(),
            palavras ?? []);
}
