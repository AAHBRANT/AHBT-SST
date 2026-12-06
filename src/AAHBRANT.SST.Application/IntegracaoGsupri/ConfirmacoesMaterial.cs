namespace AAHBRANT.SST.Application.IntegracaoGsupri;

// Pop-up "Material recebido para confirmar": o técnico de segurança da obra confirma o destino (EPI, EPC ou
// uniforme) de um material ainda sem vínculo. Confirmar cria o vínculo (permanente) e dá entrada no estoque.
// Quem tem acesso global (administração) só vê o que está parado há 2 dias ou mais, como aviso de cobrança.
public record ItemConfirmacaoMaterialDto(
    string ProdutoCodigo, string Unidade, string Descricao, decimal Quantidade, string? NumeroNota,
    DateTimeOffset RecebidoEm, int DiasAguardando, bool UnidadeComEmbalagem,
    string? SugestaoCategoria, string? SugestaoPalavra, Guid? SugestaoCatalogoId, bool MaisDeUmCandidato,
    // Pedido do G-NESIS de onde veio o material e o prazo que estava previsto ("A caminho"). Nulos sem pedido conhecido.
    string? PedidoCodigo = null, DateTimeOffset? PrevistoPara = null);

public record ObraConfirmacaoMaterialDto(Guid ObraId, string ObraNome, string ObraCodigo, IReadOnlyList<ItemConfirmacaoMaterialDto> Itens);

public record ConfirmacoesMaterialDto(
    IReadOnlyList<ObraConfirmacaoMaterialDto> Obras, IReadOnlyDictionary<string, List<OpcaoGsupriDto>> Catalogos);

public record ConfirmarMaterialGsupri(string ProdutoCodigo, string Unidade, string Categoria, Guid? CatalogoId, string? Tamanho, decimal FatorConversao);
public record NaoEhSstMaterialGsupri(string ProdutoCodigo, string Unidade);
public record ResultadoConfirmacaoMaterialDto(int RecebimentosReprocessados, int RecebimentosComPendencia);

public interface IConfirmacoesMaterialService
{
    Task<ConfirmacoesMaterialDto> ListarAsync(CancellationToken ct);
    Task<ResultadoConfirmacaoMaterialDto> ConfirmarAsync(ConfirmarMaterialGsupri dados, CancellationToken ct);
    Task<ResultadoConfirmacaoMaterialDto> NaoEhSstAsync(NaoEhSstMaterialGsupri dados, CancellationToken ct);
}
