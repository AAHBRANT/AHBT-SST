using System.Text.Json.Serialization;

namespace AAHBRANT.SST.Infrastructure.Integracao.GNesis;

// Somente os campos que o SST usa. Campos novos da API são ignorados (guia, seção 12).
public record PaginacaoGNesis(
    [property: JsonPropertyName("pagina")] int Pagina,
    [property: JsonPropertyName("total_paginas")] int TotalPaginas,
    [property: JsonPropertyName("total")] int Total);

public record PaginaGNesis<T>(
    [property: JsonPropertyName("dados")] List<T> Dados,
    [property: JsonPropertyName("paginacao")] PaginacaoGNesis Paginacao);

public record FornecedorResumoGNesis(
    [property: JsonPropertyName("cpf_cnpj")] string? CpfCnpj,
    [property: JsonPropertyName("razao_social_nome")] string? RazaoSocialNome);

public record NotaFiscalGNesis([property: JsonPropertyName("numero")] string? Numero);

public record ItemRecebidoGNesis(
    [property: JsonPropertyName("id")] long Id,
    [property: JsonPropertyName("insumo_id")] string? InsumoId,
    [property: JsonPropertyName("descricao")] string? Descricao,
    [property: JsonPropertyName("unidade")] string? Unidade,
    [property: JsonPropertyName("quantidade_recebida")] decimal? QuantidadeRecebida);

public record NaoConformidadeGNesis(
    [property: JsonPropertyName("id")] long Id,
    [property: JsonPropertyName("status")] string? Status,
    [property: JsonPropertyName("itemRecebimentoId")] long? ItemRecebimentoId);

public record RecebimentoGNesis(
    [property: JsonPropertyName("codigo")] string Codigo,
    [property: JsonPropertyName("codigo_cc")] string CodigoCc,
    [property: JsonPropertyName("pedido_codigo")] string PedidoCodigo,
    [property: JsonPropertyName("pedido_status")] string? PedidoStatus,
    [property: JsonPropertyName("fornecedor")] FornecedorResumoGNesis? Fornecedor,
    [property: JsonPropertyName("data_recebimento")] DateTimeOffset? DataRecebimento,
    [property: JsonPropertyName("numero_nf")] string? NumeroNf,
    [property: JsonPropertyName("nota_fiscal")] NotaFiscalGNesis? NotaFiscal,
    [property: JsonPropertyName("itens")] List<ItemRecebidoGNesis>? Itens,
    [property: JsonPropertyName("nao_conformidades")] List<NaoConformidadeGNesis>? NaoConformidades);

// GET /externo/qualidade/pedidos. Só status, prazos, itens e fornecedor: da ordem_compra o SST lê SOMENTE a data de
// emissão (nunca valor_total) e não chama /pedidos/detalhe (preços). Campos de valor são deliberadamente omitidos aqui.
public record OrdemCompraResumoGNesis([property: JsonPropertyName("data_emissao")] DateTimeOffset? DataEmissao);

public record CentroCustoResumoGNesis([property: JsonPropertyName("codigo")] string? Codigo);

public record FornecedorPedidoGNesis(
    [property: JsonPropertyName("razao_social_nome")] string? RazaoSocialNome,
    [property: JsonPropertyName("nome_fantasia")] string? NomeFantasia);

public record ItemPedidoGNesis(
    [property: JsonPropertyName("id")] long Id,
    [property: JsonPropertyName("insumo_id")] string? InsumoId,
    [property: JsonPropertyName("descricao")] string? Descricao,
    [property: JsonPropertyName("unidade")] string? Unidade,
    [property: JsonPropertyName("quantidade_pedida")] decimal? QuantidadePedida,
    [property: JsonPropertyName("quantidade_recebida")] decimal? QuantidadeRecebida,
    [property: JsonPropertyName("quantidade_pendente")] decimal? QuantidadePendente);

public record PedidoGNesis(
    [property: JsonPropertyName("codigo")] string Codigo,
    [property: JsonPropertyName("centro_custo")] CentroCustoResumoGNesis? CentroCusto,
    [property: JsonPropertyName("status")] string? Status,
    [property: JsonPropertyName("data_prazo")] DateTimeOffset? DataPrazo,
    [property: JsonPropertyName("novas_datas")] List<DateTimeOffset>? NovasDatas,
    [property: JsonPropertyName("prazo_efetivo")] DateTimeOffset? PrazoEfetivo,
    [property: JsonPropertyName("atrasado")] bool? Atrasado,
    [property: JsonPropertyName("fornecedor")] FornecedorPedidoGNesis? Fornecedor,
    [property: JsonPropertyName("itens")] List<ItemPedidoGNesis>? Itens,
    [property: JsonPropertyName("ordem_compra")] OrdemCompraResumoGNesis? OrdemCompra = null);

public record EnderecoGNesis(
    [property: JsonPropertyName("cep")] string? Cep,
    [property: JsonPropertyName("logradouro")] string? Logradouro,
    [property: JsonPropertyName("numero")] string? Numero,
    [property: JsonPropertyName("complemento")] string? Complemento,
    [property: JsonPropertyName("bairro")] string? Bairro,
    [property: JsonPropertyName("cidade")] string? Cidade,
    [property: JsonPropertyName("uf")] string? Uf,
    [property: JsonPropertyName("pais")] string? Pais);

// GET /externo/qualidade/obras. status: "ATIVO" | "ARQUIVADO". endereco é nulo quando não cadastrado.
public record CentroCustoGNesis(
    [property: JsonPropertyName("codigo")] string Codigo,
    [property: JsonPropertyName("nome")] string? Nome,
    [property: JsonPropertyName("nome_completo")] string? NomeCompleto,
    [property: JsonPropertyName("status")] string? Status,
    [property: JsonPropertyName("endereco")] EnderecoGNesis? Endereco);
