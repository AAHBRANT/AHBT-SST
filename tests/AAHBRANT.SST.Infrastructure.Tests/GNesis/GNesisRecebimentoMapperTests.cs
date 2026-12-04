using AAHBRANT.SST.Infrastructure.Integracao.GNesis;

namespace AAHBRANT.SST.Infrastructure.Tests.GNesis;

public class GNesisRecebimentoMapperTests
{
    [Fact]
    public void ItemVinculado_MapeiaCamposENormaliza()
    {
        var p = GNesisRecebimentoMapper.Mapear(GNesisFabrica.Recebimento(codigo: " rec-1 "), GNesisFabrica.Filtro())!;
        Assert.Equal("REC-1", p.RecebimentoId);
        Assert.Equal("PED-1", p.PedidoId);
        Assert.Equal("CC01", p.ObraCodigo);
        Assert.Equal("12345678000190", p.FornecedorDocumento);
        Assert.Equal("12345", p.NumeroNota);
        Assert.False(p.Cancelado);
        Assert.Equal("", p.EventoId);
        Assert.Equal(0, p.Versao);
        var i = Assert.Single(p.Itens);
        Assert.Equal(("101", "INS-001", "SC", 120m), (i.ItemId, i.ProdutoCodigo, i.Unidade, i.QuantidadeRecebida));
        Assert.Equal(120m, i.QuantidadeLiberada);
        Assert.False(i.TemNaoConformidade);
    }

    [Fact]
    public void ItemComNaoConformidadeAberta_AindaTemQuantidadeLiberada()
    {
        var p = GNesisRecebimentoMapper.Mapear(GNesisFabrica.Recebimento(qtd: 50, ncs: [new(9, "ABERTA", 101)]), GNesisFabrica.Filtro())!;
        Assert.True(p.Itens[0].TemNaoConformidade);
        Assert.Equal(50m, p.Itens[0].QuantidadeLiberada);
    }

    [Fact]
    public void NaoConformidadeAberta_MarcaItem_ResolvidaNao()
    {
        var aberta = GNesisFabrica.Recebimento(ncs: [new(9, "ABERTA", 101)]);
        var resolvida = GNesisFabrica.Recebimento(ncs: [new(9, "RESOLVIDA", 101)]);
        var doRecebimentoInteiro = GNesisFabrica.Recebimento(ncs: [new(9, "EM_TRATATIVA", null)]);
        Assert.True(GNesisRecebimentoMapper.Mapear(aberta, GNesisFabrica.Filtro())!.Itens[0].TemNaoConformidade);
        Assert.False(GNesisRecebimentoMapper.Mapear(resolvida, GNesisFabrica.Filtro())!.Itens[0].TemNaoConformidade);
        Assert.True(GNesisRecebimentoMapper.Mapear(doRecebimentoInteiro, GNesisFabrica.Filtro())!.Itens[0].TemNaoConformidade);
    }

    [Fact]
    public void ItemSemVinculoESemPalavraChave_EhOmitido_RecebimentoVirNull()
    {
        var r = GNesisFabrica.Recebimento(descricao: "Cimento CP II 50 kg");
        Assert.Null(GNesisRecebimentoMapper.Mapear(r, GNesisFabrica.Filtro(vinculado: false, palavras: ["capacete"])));
    }

    [Fact]
    public void ItemSemVinculoComPalavraChave_EntraParaDescoberta()
    {
        var p = GNesisRecebimentoMapper.Mapear(GNesisFabrica.Recebimento(descricao: "Capacete branco classe B"),
            GNesisFabrica.Filtro(vinculado: false, palavras: ["capacete"]));
        Assert.NotNull(p);
    }

    [Fact]
    public void ProdutoIgnorado_NuncaEntra()
    {
        var r = GNesisFabrica.Recebimento();
        Assert.Null(GNesisRecebimentoMapper.Mapear(r, GNesisFabrica.Filtro(vinculado: false, ignorado: true, palavras: ["capacete"])));
    }

    [Fact]
    public void PedidoCancelado_NaoCancelaORecebimento()
    {
        var p = GNesisRecebimentoMapper.Mapear(GNesisFabrica.Recebimento(pedidoStatus: "CANCELADO"), GNesisFabrica.Filtro())!;
        Assert.False(p.Cancelado);
    }

    [Fact]
    public void SemDataDeRecebimento_VemNull()
    {
        var r = GNesisFabrica.Recebimento() with { DataRecebimento = null };
        Assert.Null(GNesisRecebimentoMapper.Mapear(r, GNesisFabrica.Filtro()));
    }

    [Fact]
    public void SemNotaEFornecedor_UsaValoresSentinela()
    {
        var r = GNesisFabrica.Recebimento() with { NumeroNf = null, NotaFiscal = null, Fornecedor = null };
        var p = GNesisRecebimentoMapper.Mapear(r, GNesisFabrica.Filtro())!;
        Assert.Equal("S/N", p.NumeroNota);
        Assert.Equal("NAO-INFORMADO", p.FornecedorDocumento);
    }
}
