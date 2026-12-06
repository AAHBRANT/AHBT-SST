namespace AAHBRANT.SST.Application.IntegracaoGsupri;

// "EPI a caminho": itens de pedidos em aberto no G-NESIS para uma obra. Sem preço, valor de OC ou NF.
// Categoria: EPI, EPC, UNIFORME (produto já vinculado; quantidade convertida para a unidade do SST)
// ou A_CONFIRMAR (ainda sem vínculo; quantidade na unidade do G-NESIS, confirmada pelo técnico quando chegar).
public record PedidoACaminhoItemDto(
    string PedidoCodigo, string Categoria, Guid? CatalogoId, string Nome, string? Tamanho,
    decimal QuantidadePendente, decimal QuantidadePedida, decimal QuantidadeRecebida, string Unidade,
    DateTimeOffset? PrazoEfetivo, DateTimeOffset? PrazoOriginal, int Adiamentos, bool Atrasado, bool EntregaParcial, string? Fornecedor);

public record PedidosACaminhoDto(Guid ObraId, DateTime? AtualizadoEmUtc, IReadOnlyList<PedidoACaminhoItemDto> Itens);

public interface IPedidosGNesisService
{
    Task<PedidosACaminhoDto> ListarPorObraAsync(Guid obraId, CancellationToken ct);
}
