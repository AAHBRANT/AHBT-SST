using AAHBRANT.SST.Domain.Common;

namespace AAHBRANT.SST.Domain.Entidades;

// Item de pedido de compra do G-NESIS que interessa ao SST (EPI, EPC ou uniforme), lido pelo Worker.
// Uma linha por (pedido, item). EmAberto = o pedido ainda está EM_ENTREGA ou ENTREGUE_PARCIALMENTE com saldo a
// receber. Quando sai da lista do G-NESIS (recebido ou cancelado), a linha é mantida fechada por um tempo para o
// pop-up de material recebido mostrar o prazo previsto. Não guarda preço, valor de OC nem NF (guia, seção 13).
public class PedidoGNesisItem : AuditableEntity
{
    public string PedidoCodigo { get; set; } = "";
    public string ItemExternoId { get; set; } = "";
    public string ObraCodigo { get; set; } = "";
    public Guid? ObraId { get; set; }
    public string ProdutoCodigo { get; set; } = "";
    public string Unidade { get; set; } = "";
    public string Descricao { get; set; } = "";
    public string StatusPedido { get; set; } = "";
    // Emissão da OC (ordem_compra.data_emissao) e 1º recebimento do pedido: medem o prazo real de reposição.
    public DateTimeOffset? EmitidoEm { get; set; }
    public DateTimeOffset? PrimeiroRecebimentoEm { get; set; }
    public DateTimeOffset? PrazoOriginal { get; set; }
    public DateTimeOffset? PrazoEfetivo { get; set; }
    // Quantas vezes o prazo foi renegociado (novas_datas).
    public int Adiamentos { get; set; }
    public bool Atrasado { get; set; }
    public string? FornecedorNome { get; set; }
    public decimal QuantidadePedida { get; set; }
    public decimal QuantidadeRecebida { get; set; }
    public decimal QuantidadePendente { get; set; }
    public bool EmAberto { get; set; } = true;
    public DateTime VistoEmUtc { get; set; }
}
