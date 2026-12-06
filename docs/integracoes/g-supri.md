# G-SUPRI → SST: contrato de recebimentos v1

Solicitação do usuário em 29/09/2026: preparar o SST para a integração com o G-SUPRI,
mantido por outra equipe, eliminando a redigitação das entradas de estoque.
Este documento define o **contrato oferecido pelo SST**. Não afirma que o G-SUPRI já
possui API, webhook ou todos estes campos. A outra equipe deve confirmar/adaptar o envio.
As entidades, situações e regras aqui descritas são decisões não literais da Base de
Conhecimento, motivadas por essa solicitação e pelas telas de recebimento apresentadas.

## Funcionamento

O G-SUPRI registra o recebimento físico e envia um estado completo desse recebimento.
O SST resolve a obra, os produtos e suas unidades por vínculos previamente confirmados.
Materiais liberados entram automaticamente nos estoques existentes de EPI, EPC ou
uniforme. Itens sem vínculo ou sem liberação permanecem visíveis como pendências.
Um recebimento pode estar parcialmente aplicado. O SST não altera os dados do G-SUPRI.

Página: **Administração → Integração G-SUPRI** (`/#/administracao?aba=gsupri`).
Configuração e reprocessamento exigem administrador **com acesso global**.
Não é necessário digitar quantidades de estoque nessa página. O fator de embalagem e
os vínculos são configuração inicial, reaproveitada para os próximos recebimentos.

## Ativação e autenticação

Desabilitada por padrão. Configuração do servidor: `IntegracaoGsupri__Habilitada=true`.
Não existe botão de ativação nem credencial de integração no navegador.

1. Revisar/aplicar a migration `AdicionarIntegracaoGsupri` no ambiente de destino.
2. No app registration do SST, definir a App Role **Sst.ReceberEstoqueGSupri**,
   `allowedMemberTypes: [Application]`. Concedê-la somente ao service principal do G-SUPRI.
3. A equipe do G-SUPRI obtém token Entra ID via client credentials para a audiência do
   SST (`<Application-ID-URI-do-SST>/.default`). Tenant, audiência e credenciais reais
   dependem da configuração de implantação; não são publicados neste documento.
4. Configurar os vínculos de obras e produtos, testar em homologação e habilitar o envio.

O webhook exige token autenticado de aplicação e a App Role mesmo em desenvolvimento.
Token de usuário com escopo delegado não é aceito. A identidade do G-SUPRI não recebe
permissões de alterar vínculos ou consultar a página administrativa. Esta implementação
não provisionou recursos Azure nem concedeu permissões externas.

## Endpoint

`POST /api/integracoes/gsupri/v1/recebimentos`

`Authorization: Bearer <token>` e `Content-Type: application/json`.
Limite: 1 MiB e 500 itens por recebimento. Exemplo fictício:

```json
{
  "eventoId": "EV-2026-0001",
  "recebimentoId": "REC-0001",
  "versao": 1,
  "pedidoId": "PED-0001",
  "obraCodigo": "OBRA-001",
  "fornecedorDocumento": "12345678000190",
  "numeroNota": "4544",
  "chaveNfe": null,
  "recebidoEm": "2026-09-29T10:30:00-03:00",
  "cancelado": false,
  "itens": [
    {
      "itemId": "ITEM-1",
      "produtoCodigo": "LUVA-NITRILICA-M",
      "descricao": "Luva nitrilica M - caixa com 100 unidades",
      "unidade": "CX",
      "quantidadeRecebida": 2,
      "quantidadeLiberada": 1,
      "temNaoConformidade": true
    }
  ]
}
```

Com fator de conversão 100, este exemplo aplica **100 unidades** e deixa a outra
caixa pendente. A nota documenta a compra; a quantidade liberada no recebimento é
que determina o saldo disponível. Receber somente uma nota não confirma chegada física.

| Campo | Regra |
|---|---|
| eventoId | Identificador estável do envio; máximo 100 caracteres. Reenvios usam o mesmo ID. |
| recebimentoId | Identificador global e estável do recebimento físico; máximo 100. |
| versao | Inteiro positivo crescente por recebimento. Correções, liberações e cancelamentos incrementam a versão. |
| pedidoId | Referência do pedido; máximo 100. |
| obraCodigo | Código estável da obra na origem, vinculado previamente ao SST. Máximo 100. |
| fornecedorDocumento | Documento do fornecedor para rastreabilidade; até 20 caracteres. Não substitui validação fiscal. |
| numeroNota / chaveNfe | Número obrigatório (até 50), chave opcional com 44 dígitos. A chave não é deduplicador do recebimento. |
| recebidoEm | Data/hora real do recebimento, com fuso. |
| itemId | Estável por recebimento, até 100; não reutilizar para outro produto ou unidade. |
| produtoCodigo | Código **global do catálogo G-SUPRI**, incluindo a variante/tamanho, até 100. Se houver apenas código do fornecedor, o adaptador deve compor uma chave com fornecedor + código + variante. |
| unidade | Unidade recebida, até 10, vinculada ao fator de conversão. |
| descricao | Descrição original para conferência, até 500. Não usada como identificação automática. |
| quantidadeRecebida | Quantidade física desta parcela, decimal não negativo, até 6 casas. Não enviar o total acumulado do pedido. |
| quantidadeLiberada | Quantidade liberada, na mesma unidade, de zero até a recebida. Pode ser nula. |
| temNaoConformidade | Se verdadeiro e a liberação não vier informada, nenhuma quantidade deste item é presumida liberada. |
| cancelado | Verdadeiro estorna o que foi aplicado; aceita lista vazia de itens. |

IDs de evento, recebimento, obra, item e produto e a unidade são aparados e convertidos
para maiúsculas; devem ser únicos também após essa normalização. Ordem dos itens é irrelevante.
Outros campos fazem parte do conteúdo versionado. Para reenvio, preserve o payload.

## Consistência, revisões e cancelamentos

- Cada recebimento tem identificador próprio. Duas parcelas da mesma NF podem somar estoque.
- Reenvio idêntico retorna HTTP 200 e não reaplica quantidade.
- Novo evento com mesma versão/conteúdo também não duplica saldo.
- Mesmo evento ou mesma versão com conteúdo diferente: HTTP 409, sem alteração persistida.
- Versão anterior: HTTP 409; a origem deve consultar seu estado e reenviar uma versão atual.
- Uma nova versão traz o **estado completo**, não um incremento. O saldo muda apenas pela
  diferença em relação ao já aplicado. Omitir um item anteriormente aplicado solicita seu estorno.
- Não pode mudar a obra de um recebimento nem produto/unidade de um item. Use cancelamento
  e um novo recebimento, ou retire o item e acrescente outro ItemId numa versão superior.
- Cancelamentos e correções que causariam saldo negativo ficam em `PendenteRegularizacao`.
  Nenhum ajuste de saldo daquela revisão é aplicado. Após regularização, reprocessar.
- Cada evento mantém payload e hash; o recebimento guarda o estado mais recente. As
  movimentações identificam G-SUPRI, recebimento, revisão e NF; não se apaga histórico.
- Aplicação do saldo, marcação de quantidade aplicada e gravação do evento participam da
  mesma transação SQL serializável, com índices únicos e RowVersion dos estoques.
- Em concorrência, HTTP 409 pode pedir repetição do mesmo evento. Fazer tentativas com
  intervalo crescente. Após timeout ou 5xx, reenviar o mesmo evento/payload.
- HTTP 200 com pendência significa **persistido**, não necessariamente aplicado por inteiro.
  Falta de vínculo é resolvida no SST; qualidade e quantidades são corrigidas na origem.
- HTTP 400: payload inválido; 401/403: autenticação/autorização; 503: integração desabilitada.
  Não repetir indefinidamente erro de autenticação ou validação.

## Vínculos e unidades

`PUT /api/integracoes/gsupri/vinculos/obras`:
`{ "codigoExterno": "OBRA-001", "obraId": "<UUID-SST>" }`.

`PUT /api/integracoes/gsupri/vinculos/produtos`:
`{ "codigoExterno": "LUVA-NITRILICA-M", "unidade": "CX", "categoria": "EPI", "catalogoId": "<UUID-SST>", "tamanho": "", "fatorConversao": 100 }`.

Categorias: `EPI`, `EPC`, `UNIFORME`, `IGNORAR`. IGNORAR classifica explicitamente
materiais fora do escopo SST (ex.: aço), sem gerar estoque. Não há classificação por
palavras como “CA”, que poderiam confundir aço CA-50 com certificado de EPI.

Uniforme exige tamanho. EPI/EPC usam o catálogo existente: **cada variante de tamanho
deve ter um cadastro distinto**. A grade própria de tamanho de EPI não foi adicionada.
CA, fabricante e demais atributos do catálogo não são inventados a partir da nota.

A quantidade após conversão deve ser inteira: 0,5 caixa × 100 = 50; 0,001 caixa × 100
fica pendente, sem arredondamento. Os estoques atuais não suportam frações de unidade.

Vínculos são imutáveis nesta versão. Repetir o mesmo vínculo é permitido; trocar obra,
produto, tamanho ou fator retorna 409. Revise-os antes de salvar. Uma remediação de vínculo
incorreto requer procedimento controlado com análise do histórico, não alteração direta.

`GET /api/integracoes/gsupri/painel?pagina=1` retorna 25 recebimentos por página, vínculos
e estado de ativação. `POST /api/integracoes/gsupri/recebimentos/{id}/reprocessar` reavalia
um recebimento após resolução de pendências; é seguro repetir.

## Limites e dependências da outra equipe

- É necessário implementar o emissor/adaptador do G-SUPRI e pactuar os IDs e unidades.
- Esta entrega lê JSON estruturado. Não contém OCR, IA, consulta SEFAZ nem importador de
  XML bruto. O adaptador pode extrair o XML na origem; chave e número da NF acompanham
  os dados. O XML/PDF original permanece no G-SUPRI; não é baixado por URL fornecida.
- Não interpreta status fiscal automaticamente nem confirma autorização da NF-e na SEFAZ.
  A origem deve enviar apenas recebimentos elegíveis e transmitir correções/cancelamentos.
- Não há baixa automática de entregas aos trabalhadores a partir do G-SUPRI. Continuam
  valendo os fluxos e assinaturas de entrega existentes no SST.
- Não provisiona credenciais, não ativa a integração e não publica em produção.
- A homologação conjunta deve testar parcela, excesso, devolução/cancelamento, item com
  qualidade pendente, embalagem, variante, reenvio, timeout e revisão fora de ordem.

## Validação local

Testes de regras: `dotnet test tests/AAHBRANT.SST.Infrastructure.Tests --filter FullyQualifiedName~Gsupri`.
Os testes em memória validam regras; transações/concorrência precisam de SQL Server.
Build da API e TypeScript também devem passar antes da homologação conjunta.

## Origem alternativa: API G-NESIS (busca ativa)

Em vez de esperar o envio do G-SUPRI, o Worker do SST consulta periodicamente a API do G-NESIS
(`/externo/qualidade/recebimentos`) e entrega cada recebimento ao mesmo serviço de integração
descrito acima (vínculo de obra e produto, conversão de unidade, liberação e estorno). O polling
roda somente no Worker e só é registrado com `GNesis__Habilitada=true` e a chave configurada.

### Mapeamento de campos

| G-NESIS (`/externo/qualidade/recebimentos`) | Payload de recebimento do SST |
|---|---|
| `codigo` | `RecebimentoId` (trim + maiúsculas) |
| `pedido_codigo` | `PedidoId` (trim) |
| `codigo_cc` | `ObraCodigo` (trim + maiúsculas) e vínculo em `GsupriObra` |
| `fornecedor.cpf_cnpj` (só dígitos) | `FornecedorDocumento`; sem fornecedor, `"NAO-INFORMADO"` |
| `numero_nf` ou `nota_fiscal.numero` | `NumeroNota`; sem nenhum dos dois, `"S/N"` |
| `data_recebimento` | `RecebidoEm` |
| (a API não tem flag de cancelamento no recebimento) | `Cancelado = false` sempre; `pedido_status` não é usado (ver limitações) |
| `itens[].id` | `ItemId` (texto) |
| `itens[].insumo_id` | `ProdutoCodigo` e vínculo em `GsupriProduto` |
| `itens[].descricao` / `unidade` | `Descricao` / `Unidade` |
| `itens[].quantidade_recebida` | `QuantidadeRecebida` |
| Não conformidade `ABERTA` ou `EM_TRATATIVA` do item (ou sem item) | `TemNaoConformidade` (só como registro) |
| (a API não tem "liberada") | `QuantidadeLiberada = QuantidadeRecebida`: **o recebido entra no estoque mesmo com não conformidade** (decisão do usuário em 04/12/2026) |
| (gerado pelo SST) | `EventoId = "GNESIS-{recebimento}-V{versao}"`, com `Versao` = última versão guardada + 1 |

### Configuração (`GNesis__*`)

| Chave | Padrão | Observação |
|---|---|---|
| `GNesis__Habilitada` | `false` | Liga o polling (também exige a chave). |
| `GNesis__Simular` | `true` | Só registra em log o que seria aplicado; não altera estoque. |
| `GNesis__BaseUrl` | `https://api.ahbtec.com.br` | Endereço da API. |
| `GNesis__ApiKey` | (vazio) | Secret do container do Worker ou user-secrets local. Nunca vai para arquivo versionado. |
| `GNesis__IntervaloPollingMinutos` | `15` | Mínimo efetivo de 5 minutos. |
| `GNesis__JanelaDias` | `30` | Janela de consulta retroativa a cada rodada. |
| `GNesis__AplicarRecebimentosAPartirDe` | (ausente) | Obrigatória; ver regras abaixo. |
| `GNesis__PalavrasChaveDescoberta` | EPI (capacete, luva, bota, botina, óculos, protetor, colete, cinto de segurança, máscara, respirador, avental, perneira, mangote, abafador, talabarte, trava-quedas), uniforme (uniforme, camisa, camiseta, calça, jaleco, bermuda) e EPC (extintor, cone, fita zebrada, guarda-corpo, linha de vida, placa de sinalização, rede de proteção) | Itens sem vínculo só aparecem como pendência se a descrição contiver uma destas palavras. A busca é por **palavra inteira**, sem diferenciar acento nem caixa, aceitando plural simples: "luva" acha "luvas", mas "calça" não acha "calçada" e "bota" não acha "bota-fora". O binder de configuração do .NET ACRESCENTA à lista padrão (não substitui). |
| `GNesis__PalavrasExcluidasDescoberta` | bota-fora, luva PVC, luva de redução/união/correr/emenda/cobre/aço etc. | Peças de obra com nome parecido com EPI. Têm prioridade sobre as palavras-chave, mas não bloqueiam produto já vinculado. |

### Regras de `Simular` e `AplicarRecebimentosAPartirDe`

- `Simular=true` é o padrão seguro: a rodada lê, mapeia e registra em log, sem tocar no estoque.
  Só mude para `false` depois de conferir o log da simulação e os vínculos de obra e produto.
- `AplicarRecebimentosAPartirDe` é a data da última contagem física (ou ajuste de inventário) do
  estoque. Recebimentos anteriores a ela já estão na contagem e não são aplicados. A data fica
  ausente de propósito no `appsettings.json`: sem ela os recebimentos ficam desligados e o Worker registra erro (a lista de obras novas continua rodando, pois não mexe em estoque).
- **Data de corte:** `AplicarRecebimentosAPartirDe` não pode ser anterior à última entrada manual
  de estoque dos produtos vinculados, senão a primeira rodada real soma de novo o que já foi
  digitado. Na prática, use a data do go-live ou faça recontagem no dia. Informe com offset, por
  exemplo `2026-12-10T00:00:00-03:00`: sem offset vale o fuso do processo (UTC no Azure).
- **Janela de 30 dias:** cada rodada relê só os recebimentos com `data_recebimento` dentro de
  `JanelaDias`. Se um produto ou uma obra for vinculado depois de a data do recebimento sair dessa
  janela, a rodada não o relê. Nesse caso use "Reprocessar" no painel ou aumente `JanelaDias`
  temporariamente. A não conformidade não bloqueia mais a entrada, então resolvê-la depois não
  muda o saldo.
- **Não conformidade e EPI:** como o item com não conformidade também entra no estoque, o
  almoxarifado deve separar fisicamente ou sinalizar o EPI com defeito, para que ele não seja
  entregue a trabalhadores.

### Avisos operacionais

- **Fonte única:** ao ligar o G-NESIS, desligue o recebimento por envio do G-SUPRI
  (`IntegracaoGsupri__Habilitada=false`). Duas origens alimentando o mesmo estoque podem gerar
  lançamentos em duplicidade.
- **Chave compartilhada:** a mesma chave de API é usada pelo G-QUALI. Vencimento, limite de
  300 requisições por minuto e rotação da chave afetam os dois sistemas; combine com a TI quem
  avisa o outro antes de rotacionar.

### Limitações conhecidas

- Recebimento apagado no G-NESIS não é estornado automaticamente: o que já foi aplicado ao
  estoque permanece até ajuste manual.
- Recebimento cujos itens relevantes desaparecem da resposta do G-NESIS é ignorado na rodada, e o
  estoque já aplicado por ele não é estornado automaticamente.
- Pedido cancelado não estorna estoque automaticamente: o recebimento não tem flag de
  cancelamento na API e um pedido cancelado após entrega parcial pode ter material fisicamente
  recebido. Qualquer ajuste é manual. Confirmar essa semântica com a TI e o almoxarifado antes de
  ligar de verdade.

### Obras novas do G-NESIS

O Worker também consulta `GET /externo/qualidade/obras` (mesma chave `GNesis__ApiKey`, mesmo
limite de 300 requisições por minuto) a cada rodada de 15 minutos. Falha em obras não impede os
recebimentos, e vice-versa. A rodada de obras roda mesmo com `Simular=true`, porque só grava a
lista de decisão (tabela `ObrasGNesis`) e não toca em estoque nem cria obra sozinha.

Fluxo: cada código do G-NESIS entra uma única vez em Administração > Integrações > "Obras novas do
G-NESIS" (`/api/integracoes/gnesis/obras`, só administrador com acesso global).

Regras da decisão automática (só para o código ainda desconhecido do SST):

- Já existe vínculo `GsupriObra` com o código: registrado como **Ativada**, apontando a obra, sem alerta.
- Status `ARQUIVADO` no G-NESIS, ou nome (ou nome completo) com "teste" (sem acento e sem caixa):
  **Não é obra** automático (reversível pelo botão Desfazer).
- Qualquer outro: **Pendente**, aguardando o administrador.

Regras de segurança do sync: é idempotente; nunca sobrescreve decisão tomada (humana ou automática);
só atualiza nome, endereço e status do G-NESIS enquanto o registro está Pendente. Depois da decisão, só o
status acompanha o G-NESIS: se uma obra **Ativada** passar a ARQUIVADO lá, a tela mostra um aviso e a situação
"arquivada no G-NESIS" (e o Worker registra um warning com o código). Nada é desligado sozinho; a
administração decide se muda o status da obra. Nenhum dado é apagado.

Ações do administrador:

- **Ativar como obra:** em uma transação, cria a Obra do SST (código, nome e endereço/CEP/cidade/UF do
  G-NESIS; situação "Em andamento") e o vínculo `GsupriObra`. Se já existir obra (mesmo excluída) ou
  vínculo com o código, devolve 409 em português e não cria nada. A logomarca continua obrigatória para
  os documentos: anexe no cadastro da obra depois de ativar.
- **Não é obra:** o centro de custo não vira Obra do SST, então não há o que esconder nas listas, filtros
  e relatórios; o sync nunca o reabre. **Desfazer** devolve a Pendente (só a partir de "Não é obra";
  obra já ativada não volta, porque o vínculo é imutável).
- **Matriz e Filiais** (centros de custo administrativos) devem ser marcadas como **Não é obra**. A tela
  mostra a etiqueta "parece administrativo" quando o nome contém Matriz ou Filial.

## Itens sem insumo_id e sugestão de destino

- **Item sem `insumo_id`** (compra avulsa em texto livre): se tiver descrição, unidade e uma palavra-chave de EPI,
  uniforme ou EPC, entra para vínculo com um código gerado da descrição (`SEMCOD:` + 12 hex). A mesma
  descrição (sem acento, caixa ou espaços extras) gera sempre o mesmo código, então o vínculo feito uma vez
  vale para as próximas compras. Sem descrição ou sem unidade o item é descartado: não há como identificá-lo.
  Em 04/12/2026 os 13 itens assim da base real eram tábua, pontalete e itens em branco da obra 069; os pedidos
  deles também vêm em branco na API, então buscar o pedido não recupera nada.
- **Sugestão ao vincular:** em Administração > Integrações > G-SUPRI, o botão "Vincular material" pré-seleciona
  EPI, EPC ou Uniforme pela descrição e só escolhe o produto do catálogo quando há exatamente um com a palavra
  no nome. É ajuda de preenchimento: o vínculo é permanente e continua sendo salvo pela administração. Nada entra
  no estoque sem esse vínculo.

## Pop-up "Material recebido para confirmar" (técnico da obra)

- Material que chega sem vínculo de produto **não entra no estoque** e fica pendente. Ao entrar no SST, o técnico de
  segurança da obra (e o administrador) vê um pop-up por material, depois dos pop-ups de pendência de biometria.
- Rotas (`/api/integracoes/gsupri/confirmacoes`, política `trabalhador:ver` + perfil Técnico de Segurança ou Administrador):
  `GET` lista; `POST confirmar` cria o vínculo e reprocessa os recebimentos daquele produto; `POST nao-e-sst`
  vincula como IGNORAR. O escopo por obra vem das obras do usuário logado, nunca do corpo da requisição.
- A sugestão (EPI, EPC ou uniforme; produto do catálogo só quando há exatamente um com a palavra no nome) vem do
  servidor (`ClassificadorGNesis.SugerirCategoria`). Unidade que não seja UN/PAR/PC pede o fator de conversão;
  uniforme pede o tamanho.
- **Administração (acesso global)** só vê o material parado há 2 ou mais dias (`DiasParaCobrarAdministracao`), como
  cobrança do técnico. Quem confirma fica registrado em `CreatedBy` do vínculo de produto.
- O vínculo de produto é global e permanente: vale para todas as obras com o mesmo código. Para códigos de insumo isso
  é por obra (o código começa com o centro de custo). Itens sem código (`SEMCOD:`) são compartilhados entre obras;
  quando um técnico confirma, o Worker dá entrada nos recebimentos pendentes das outras obras no ciclo seguinte.
- "Decidir depois" só fecha o pop-up até a próxima entrada. Não há aviso por Telegram nesta versão.

## EPI a caminho (pedidos em aberto do G-NESIS)

O Worker também consulta `GET /externo/qualidade/pedidos?status=EM_ENTREGA,ENTREGUE_PARCIALMENTE` a cada rodada
(mesma chave `GNesis__ApiKey`). Só leitura e exibição: **não mexe em estoque** e não depende de
`AplicarRecebimentosAPartirDe`.

- Entram só itens com saldo a receber (`quantidade_pendente > 0`) que interessam ao SST: produto já vinculado
  (EPI, EPC ou uniforme) ou descrição com palavra-chave de descoberta. Produto marcado `IGNORAR` nunca entra.
- Ficam em `PedidosGNesisItens`, uma linha por (pedido, item). O pedido que sai da lista (recebido ou cancelado) é
  fechado (`EmAberto = false`) e apagado fisicamente depois de 120 dias. É uma cópia de leitura, não registro do SST.
- **Não guarda nem lê preços:** `ordem_compra.valor_total` é ignorado (da `ordem_compra` só se lê `data_emissao`) e `/pedidos/detalhe` nunca é chamado (seção 13 do guia).
- **Prazo de reposição calculado:** cada item guarda a emissão da OC (`ordem_compra.data_emissao`) e a data do 1º
  recebimento do pedido (lida dos recebimentos importados, pelo `pedidoId`). A cada rodada, a obra com pelo menos 3
  pedidos recebidos nos últimos 180 dias recebe em `Obras.PrazoReposicaoEpiDias` a mediana (emissão → 1º recebimento),
  arredondada para cima e limitada a 120 dias. Sem amostras suficientes fica o valor anterior (padrão 15). O prazo
  alimenta o mínimo sugerido; a tela de estoque não tem mais o campo para digitar.
- A obra vem do vínculo `codigo_cc → obra` (`GsupriObra`). Pedido de obra sem vínculo não aparece em nenhuma obra.
- API: `GET /api/integracoes/gnesis/pedidos/obra/{obraId}` (permissão `epi:ver`, escopo pelas obras do usuário).
  Item vinculado vem convertido para a unidade do SST (`× FatorConversao`); item sem vínculo vem como `A_CONFIRMAR`,
  na unidade do G-NESIS.
- Tela: EPI > Estoque mostra o alerta "abaixo do mínimo sem reposição prevista" (EPI abaixo do mínimo ou zerado sem
  pedido de EPI a caminho para o mesmo item do catálogo; "Avisar compras" abre a solicitação de reposição) e a seção
  "A caminho", ordenada por risco. "Dura ~N dias" = disponível ÷ (consumo dos últimos 90 dias ÷ 90), o mesmo consumo
  do mínimo sugerido; sem histórico mostra "sem histórico".
- O pop-up "Material recebido para confirmar" mostra o pedido de origem e o prazo previsto, lido desta tabela (inclusive
  de pedidos já fechados).
