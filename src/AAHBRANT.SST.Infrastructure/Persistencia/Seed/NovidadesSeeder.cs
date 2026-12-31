using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AAHBRANT.SST.Infrastructure.Persistencia.Seed;

// Seeder idempotente (mesmo padrão do RegraAlertaSeeder) que publica o changelog do pop-up de
// novidades (ver NovidadeVersao) sem depender de alguém logar e cadastrar manualmente pela tela de
// Administração. Regra do usuário (18/09): toda vez que uma mudança visível ao usuário for
// deployada, adicionar uma entrada aqui ANTES do commit/push — o seeder aplica no start da
// aplicação (Program.cs, depois das migrations), então a novidade já existe assim que o deploy sobe
// em qualquer ambiente (dev/hml/produção), sem chamada HTTP autenticada.
//
// Checa por Versao (não por linha exata) — se a versão já existe, não insere de novo. Se algum dia
// for preciso corrigir uma novidade já publicada, isso é feito pela tela de Administração (edição
// manual), não editando uma entrada já semeada aqui.
public record NovidadeSeedItem(CategoriaNovidade Categoria, string Descricao, string? Antes, string? Agora);

public record NovidadeSeed(string Versao, string Titulo, DateTime DataPublicacao, NovidadeSeedItem[] Itens);

public static class NovidadesSeeder
{
    private static readonly NovidadeSeed[] Novidades =
    {
        new(
            Versao: "5.11.0",
            Titulo: "Novidade: pop-up de atualizações!",
            DataPublicacao: new DateTime(2026, 9, 18, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(
                    CategoriaNovidade.Novidade,
                    "Agora você vê um resumo do que mudou a cada atualização do sistema",
                    "Não havia nenhum aviso sobre o que mudava quando o sistema era atualizado.",
                    "Um pop-up aparece automaticamente ao entrar, mostrando o que foi corrigido, melhorado ou adicionado — clique em cada item para ver o antes e depois."),
            }),
        new(
            Versao: "5.11.1",
            Titulo: "Correção no pop-up de boas-vindas",
            DataPublicacao: new DateTime(2026, 9, 18, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(
                    CategoriaNovidade.Correcao,
                    "Corrigido: o pop-up de novidades não mostrava o nome do usuário",
                    "O pop-up aparecia com \"Bem-vindo de volta, !\", sem o nome preenchido.",
                    "O pop-up mostra corretamente o seu primeiro nome."),
            }),
        new(
            Versao: "5.12.0",
            Titulo: "Novo módulo: Terceirizado",
            DataPublicacao: new DateTime(2026, 9, 18, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(
                    CategoriaNovidade.Novidade,
                    "Novo módulo para gerenciar empresas e pessoas terceirizadas",
                    "Empresas terceirizadas, contratos e as pessoas alocadas por elas não tinham um espaço próprio no sistema.",
                    "Cadastre empresas terceirizadas e acompanhe seus contratos — que chegam automaticamente do G-Juri assim que validados — direto no novo item \"Terceirizado\" do menu."),
                new NovidadeSeedItem(
                    CategoriaNovidade.Novidade,
                    "Controle automático de EPI e treinamento obrigatório por pessoa terceirizada",
                    "Não havia como saber rapidamente se uma pessoa terceirizada estava liberada para trabalhar (EPI entregue, Integração de Segurança em dia).",
                    "Ao cadastrar uma pessoa terceirizada numa vaga do contrato, o sistema reserva os EPIs obrigatórios da função automaticamente e mostra o status de liberação (Liberada ou Pendente) com a lista de pendências."),
                new NovidadeSeedItem(
                    CategoriaNovidade.Novidade,
                    "Painel de pendências consolidado do módulo Terceirizado",
                    "Não havia uma visão única de pessoas terceirizadas bloqueadas, contratos encerrados com pessoas ainda ativas e alertas de estoque de EPI.",
                    "Um novo painel de pendências reúne tudo isso em um só lugar, para facilitar a ação dos técnicos de segurança."),
            }),
        new(
            Versao: "5.12.1",
            Titulo: "Módulo Terceirizado: edição de empresa e ficha completa",
            DataPublicacao: new DateTime(2026, 9, 18, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(
                    CategoriaNovidade.Novidade,
                    "Agora é possível editar os dados de uma empresa terceirizada já cadastrada",
                    "Depois de cadastrada, a empresa terceirizada não podia ser corrigida — só inativada.",
                    "A ficha da empresa (item Terceirizado → Empresas) ganhou um botão \"Editar\", com os mesmos campos do cadastro."),
                new NovidadeSeedItem(
                    CategoriaNovidade.Novidade,
                    "Ficha da empresa terceirizada agora mostra os dados cadastrais completos",
                    "A ficha da empresa só mostrava razão social, CNPJ, status e os contratos — nome fantasia, serviço prestado e contato ficavam escondidos.",
                    "Um novo card \"Dados cadastrais\" na ficha da empresa exibe nome fantasia, tipo de serviço prestado e contato (nome, telefone, e-mail)."),
                new NovidadeSeedItem(
                    CategoriaNovidade.Novidade,
                    "Nova aba \"Terceirizado\" na ficha do funcionário terceirizado",
                    "A ficha de um funcionário terceirizado não mostrava a empresa/contrato dele nem o status de liberação — era preciso ir até o módulo Terceirizado separadamente.",
                    "Funcionários com vínculo Terceirizado agora têm uma aba própria na ficha (Pessoas → funcionário) mostrando empresa, contrato e o status de liberação com as pendências."),
            }),
        new(
            Versao: "5.12.2",
            Titulo: "Correção no pop-up de boas-vindas",
            DataPublicacao: new DateTime(2026, 9, 19, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(
                    CategoriaNovidade.Correcao,
                    "Corrigido: o pop-up de novidades mostrava \"Usuário\" em vez do seu nome",
                    "O pop-up de boas-vindas às vezes mostrava \"Bem-vindo de volta, Usuário!\" em vez do seu primeiro nome, mesmo com o nome certo aparecendo no cabeçalho do app.",
                    "O pop-up agora usa a mesma fonte de nome já usada no cabeçalho, então mostra corretamente o seu primeiro nome."),
            }),
        new(
            Versao: "5.12.3",
            Titulo: "Fotos clicáveis e ampliáveis",
            DataPublicacao: new DateTime(2026, 9, 19, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(
                    CategoriaNovidade.Melhoria,
                    "Agora é possível clicar em qualquer foto do sistema para ampliá-la",
                    "As miniaturas de foto (catálogo de EPI/EPC/Uniforme, funcionários, obras, evidências etc.) só podiam ser vistas em tamanho pequeno.",
                    "Clique em qualquer miniatura para ver a foto ampliada em uma janela; feche clicando no X ou fora da imagem."),
            }),
        new(
            Versao: "5.12.4",
            Titulo: "Acabamento visual do Dashboard",
            DataPublicacao: new DateTime(2026, 9, 19, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(
                    CategoriaNovidade.Melhoria,
                    "Dashboard com visual mais consistente",
                    "O card de Taxa de Gravidade destoava dos outros 6 indicadores (sem a faixa vinho no topo, padding diferente) e o selo de meta usava um estilo genérico, fora do padrão do resto do sistema.",
                    "Os 7 indicadores do topo agora têm o mesmo acabamento, e o selo de meta usa o mesmo padrão visual de status do resto do app."),
            }),
        new(
            Versao: "5.13.0",
            Titulo: "Sistema com novo visual (redesign completo)",
            DataPublicacao: new DateTime(2026, 9, 20, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(
                    CategoriaNovidade.Melhoria,
                    "Novo cabeçalho, mais compacto e com busca rápida",
                    "A marca do sistema ficava no menu lateral e não havia como buscar direto por um cadastro, aba ou seção sem navegar até ela.",
                    "O cabeçalho agora reúne a marca, uma busca rápida (digite e aperte Enter para ir direto a APR, PT, PGR, treinamentos, ocorrências, pendências etc.), o botão \"Criar\" com os atalhos mais usados e o status de sincronização."),
                new NovidadeSeedItem(
                    CategoriaNovidade.Melhoria,
                    "Menu lateral com novo destaque para a seção ativa",
                    "A seção do menu lateral em que você estava não se destacava claramente das demais.",
                    "A seção ativa do menu agora aparece em uma pastilha verde com texto branco, clara no modo claro e escura no modo escuro, sempre com o mesmo destaque verde."),
                new NovidadeSeedItem(
                    CategoriaNovidade.Melhoria,
                    "Novo visual para cartões, indicadores e abas em todo o sistema",
                    "Os cartões, indicadores (KPIs) e abas do sistema usavam um visual mais denso, sem um padrão único de cores e ícones.",
                    "Cartões e KPIs ganharam uma faixa vinho fina no topo e ícones em caixas suaves; abas e subabas ganharam ícones e a seção ativa aparece destacada em verde; o fundo das páginas ganhou uma grade sutil em tom lilás."),
                new NovidadeSeedItem(
                    CategoriaNovidade.Melhoria,
                    "Dashboard com filtro de período",
                    "O Dashboard só mostrava os números do mês atual, sem opção de ver outros períodos.",
                    "Uma nova barra de período permite alternar entre Última semana, Último mês, Último ano ou Tudo (selecionado por padrão), além do filtro por obra."),
            }),
        new(
            Versao: "5.14.0",
            Titulo: "Suporte IA: chamados clicáveis e fluxo de aprovação",
            DataPublicacao: new DateTime(2026, 9, 20, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(
                    CategoriaNovidade.Novidade,
                    "Agora é possível abrir o detalhe de um chamado do Suporte IA",
                    "Os chamados listados em \"Fila recente\" só podiam ser vistos por cima; não havia como abrir um chamado específico.",
                    "Clique em qualquer chamado (na fila recente ou na fila do responsável) para abrir a ficha completa, com a esteira de etapas e as ações disponíveis."),
                new NovidadeSeedItem(
                    CategoriaNovidade.Novidade,
                    "Etapas 3 (Aprovação e execução) e 4 (Validação do solicitante) agora funcionam",
                    "A esteira do Suporte IA mostrava 4 etapas, mas só as duas primeiras aconteciam de fato — não havia como aprovar, concluir ou validar um chamado.",
                    "Quem administra o Suporte IA pode aprovar um chamado encaminhado, executá-lo e concluir a execução; quem abriu o chamado confirma se a orientação ou correção resolveu, ou reabre o chamado para nova análise."),
            }),
        new(
            Versao: "5.14.1",
            Titulo: "Sistema utilizável no celular",
            DataPublicacao: new DateTime(2026, 9, 20, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(
                    CategoriaNovidade.Correcao,
                    "Corrigido: o sistema não se adaptava à tela do celular",
                    "No celular, o menu lateral não recolhia e os cartões do Dashboard ficavam espremidos e sobrepostos, tornando o sistema difícil de usar fora do computador.",
                    "Em telas estreitas, o menu vira uma gaveta que abre por um botão no cabeçalho, e os cartões do Dashboard se reorganizam em uma coluna só, sem sobreposição."),
            }),
        new(
            Versao: "5.14.2",
            Titulo: "Carrinho na entrega de EPI e bloqueio por Integração de Segurança",
            DataPublicacao: new DateTime(2026, 9, 21, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(
                    CategoriaNovidade.Novidade,
                    "Entregue vários EPIs de uma vez, com uma assinatura só",
                    "Cada EPI entregue exigia registrar e assinar separadamente, um de cada vez — mesmo quando o funcionário recebia vários itens na mesma visita.",
                    "Na tela Entregas de EPI, ao escolher o funcionário já aparecem todos os EPIs vinculados à função dele. Escolha quantos quiser, revise no carrinho ao lado e confirme tudo de uma vez — a assinatura (digital ou facial) cobre a entrega inteira numa única interação."),
                new NovidadeSeedItem(
                    CategoriaNovidade.Novidade,
                    "Entrega de EPI bloqueada sem a Integração de Segurança assinada",
                    "Era possível registrar a entrega de EPI a um funcionário mesmo que ele ainda não tivesse assinado o treinamento de Integração de Segurança.",
                    "Se o funcionário não tem a Integração de Segurança em dia e assinada por ele, a tela avisa e a entrega de EPI fica bloqueada até isso ser resolvido."),
            }),
        new(
            Versao: "5.14.3",
            Titulo: "Canhoto em cupom para entrega de EPI",
            DataPublicacao: new DateTime(2026, 9, 22, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(
                    CategoriaNovidade.Melhoria,
                    "Canhoto do carrinho de EPI agora sai em formato de cupom",
                    "O canhoto de conferência da entrega era grande, parecido com um recibo comum, e ainda trazia espaço de assinatura, mesmo não sendo a ficha oficial.",
                    "Ao imprimir o canhoto do carrinho, ele sai compacto no formato de cupom, com título \"EPIs recebidos\" e foto dos itens quando houver imagem cadastrada no catálogo."),
            }),
        new(
            Versao: "5.15.0",
            Titulo: "Certificados de treinamento: lançamento retroativo",
            DataPublicacao: new DateTime(2026, 9, 23, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(
                    CategoriaNovidade.Novidade,
                    "Nova aba Certificados em Treinamentos",
                    "Para registrar o treinamento de quem já estava na obra antes do sistema, era preciso entrar no perfil de um funcionário por vez, e o certificado em si não tinha onde ser guardado.",
                    "A aba Certificados lista os certificados de todos os funcionários, com filtros por obra, curso, situação e busca por nome. O botão \"Lançar certificado\" registra os dados e anexa o documento de uma vez."),
                new NovidadeSeedItem(
                    CategoriaNovidade.Novidade,
                    "Anexe o certificado em PDF ou tire foto do papel",
                    "O certificado do funcionário ficava fora do sistema — em pasta de rede, e-mail ou arquivo físico.",
                    "Cada certificado guarda o arquivo digitalizado (PDF, JPEG ou PNG, até 10 MB). Dá para subir o PDF original ou fotografar o certificado impresso pela câmera, visualizar na tela e baixar quando precisar."),
                new NovidadeSeedItem(
                    CategoriaNovidade.Novidade,
                    "O sistema separa treinamento da AAHBRANT de treinamento externo",
                    "Todo treinamento cadastrado gerava certificado no modelo AAHBRANT, mesmo quando o curso tinha sido ministrado por outra instituição.",
                    "Ao lançar, você informa a origem. Externo: o documento válido é o arquivo anexado, e o sistema não emite certificado em nome da AAHBRANT — a empresa não atesta treinamento que não ministrou. AAHBRANT: segue emitindo o modelo próprio."),
                new NovidadeSeedItem(
                    CategoriaNovidade.Melhoria,
                    "Certificado sem numeração não trava mais a entrega de EPI",
                    "A entrega de EPI exigia o nº da lista de presença do treinamento de NR-06. Certificado antigo de instituição externa costuma não ter número, e isso bloqueava a entrega de quem tinha o treinamento em dia.",
                    "Agora basta o treinamento de NR-06 estar cadastrado e dentro da validade. O nº da lista de presença entra na ficha quando existir."),
                new NovidadeSeedItem(
                    CategoriaNovidade.Melhoria,
                    "NR-06 vencida passa a bloquear a entrega de EPI",
                    "A entrega era liberada mesmo com o treinamento de NR-06 fora da validade — perante a fiscalização, é o mesmo que não ter treinamento.",
                    "A tela avisa assim que você escolhe o funcionário: vencida bloqueia a entrega, e vencendo em até 30 dias aparece como aviso para programar a reciclagem."),
                new NovidadeSeedItem(
                    CategoriaNovidade.Melhoria,
                    "Marque no catálogo quais cursos habilitam a entrega de EPI",
                    "O sistema adivinhava se um curso era de NR-06 lendo o texto digitado no campo Norma de referência. Escrever a norma de um jeito diferente fazia o curso deixar de ser reconhecido.",
                    "No Catálogo de Cursos existe agora a marcação \"Este curso atende à NR-06\". Os cursos de NR-06 já cadastrados foram marcados automaticamente."),
            }),
        new(
            Versao: "5.16.0",
            Titulo: "Assinatura eletrônica com data e hora",
            DataPublicacao: new DateTime(2026, 9, 23, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(
                    CategoriaNovidade.Melhoria,
                    "A ficha de EPI mostra quando cada assinatura foi coletada",
                    "A ficha e as telas de assinatura diziam apenas \"Assinado\". Numa fiscalização, saber que existe assinatura sem saber a data reduz o valor de prova do documento.",
                    "Onde antes aparecia \"Assinado\", agora aparece \"Assinado digitalmente em 04/09/2026 às 10:27\" — na ficha em PDF, no pop-up de entrega e na tela de coleta de assinatura. Entrega ainda não assinada continua marcada como Pendente."),
                new NovidadeSeedItem(
                    CategoriaNovidade.Melhoria,
                    "Termo de Compromisso da ficha sai com a data preenchida",
                    "O Termo de Recebimento e Compromisso de Uso saía com o campo de data em branco, para preencher à caneta.",
                    "A data é preenchida na emissão e, quando o funcionário já assinou eletronicamente, o termo registra quem assinou e quando."),
                new NovidadeSeedItem(
                    CategoriaNovidade.Melhoria,
                    "Cadastro de biometria explica os termos que o funcionário assinou",
                    "A tela de cadastro digital só pedia a confirmação de que os termos em papel existiam, sem dizer o que cada um autoriza.",
                    "A tela agora lista os dois termos obrigatórios — Aceite de Assinatura Eletrônica e Consentimento LGPD para biometria — e deixa explícito que o consentimento cobre digital e reconhecimento facial."),
            }),
        new(
            Versao: "5.17.0",
            Titulo: "Página de validação do QR Code mais clara",
            DataPublicacao: new DateTime(2026, 9, 23, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(
                    CategoriaNovidade.Correcao,
                    "Corrigido: a ficha de EPI parecia não ter assinatura nenhuma",
                    "Ao escanear o QR da Ficha de EPI, a página dizia \"Nenhuma assinatura eletrônica registrada\" — mesmo com a ficha impressa mostrando assinatura em cada entrega. A ficha reúne várias entregas e quem assina é cada entrega, não a ficha.",
                    "A página agora explica que o documento é consolidado e lista as assinaturas das entregas que ele reúne. O mesmo vale para a Ata de Sessão de Treinamento e o Registro Semanal de DDS."),
                new NovidadeSeedItem(
                    CategoriaNovidade.Melhoria,
                    "Cada documento aparece com o nome de verdade",
                    "A página de validação e o painel de assinaturas mostravam o nome técnico da tabela, como \"FichaEpiTrabalhador\" ou \"PermissaoTrabalho\".",
                    "Agora aparece \"Ficha de EPI\", \"Permissão de Trabalho\", \"Certificado de Treinamento\" e assim por diante — inclusive no comprovante de assinatura em PDF."),
                new NovidadeSeedItem(
                    CategoriaNovidade.Correcao,
                    "Corrigido: textos colados na página de validação",
                    "O título e o texto saíam grudados, como em \"Assinaturas registradasNenhuma assinatura...\".",
                    "Cada informação aparece na sua própria linha."),
                new NovidadeSeedItem(
                    CategoriaNovidade.Correcao,
                    "Corrigido: assinatura por reconhecimento facial no comprovante",
                    "O comprovante em PDF imprimia \"ReconhecimentoFacial\" e mostrava \"Obra não identificada\" no topo.",
                    "O comprovante mostra \"Reconhecimento facial (Azure Face API)\" e, no topo, o nome do documento a que se refere."),
            }),
        new(
            Versao: "5.18.0",
            Titulo: "O QR Code agora prova que o documento não foi alterado",
            DataPublicacao: new DateTime(2026, 9, 23, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(
                    CategoriaNovidade.Melhoria,
                    "Impressão digital do documento (SHA-256) para conferência independente",
                    "O código exibido cobria apenas a lista de quem assinou. Alterar o conteúdo do documento não mudava esse código, então o QR validava igual antes e depois de uma adulteração.",
                    "A página passa a exibir a impressão digital do próprio documento emitido. Qualquer alteração de um único caractere muda o código — e a conferência não depende do sistema: quem tem o arquivo calcula o SHA-256 dele e compara com o publicado."),
                new NovidadeSeedItem(
                    CategoriaNovidade.Melhoria,
                    "A página diz exatamente o que cada código prova",
                    "Havia um único \"Hash de integridade\", o que dava a entender que ele cobria o documento inteiro — quando na verdade cobria só a lista de signatários.",
                    "Agora são dois campos identificados: a impressão digital do documento (cobre todo o conteúdo) e a chave do registro de assinaturas (cobre quem assinou, quando e por qual método)."),
            }),
        new(
            Versao: "5.19.0",
            Titulo: "Certificado sem página em branco e origem da assinatura",
            DataPublicacao: new DateTime(2026, 9, 23, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(
                    CategoriaNovidade.Correcao,
                    "Corrigido: certificado de treinamento saía com uma terceira página quase em branco",
                    "Quando o certificado tinha duas ou mais assinaturas, o bloco de assinaturas não cabia no verso e era partido ao meio: a última assinatura caía sozinha numa terceira página, sem cabeçalho.",
                    "O certificado sai em duas páginas, com as assinaturas inteiras no verso. Se algum dia o conteúdo programático for longo demais, o bloco vai inteiro para a página seguinte em vez de se dividir."),
                new NovidadeSeedItem(
                    CategoriaNovidade.Melhoria,
                    "A página do QR Code mostra a origem de rede de cada assinatura",
                    "A página informava quem assinou, quando e por qual método, mas não trazia nenhum registro de onde a assinatura partiu.",
                    "Cada assinatura passa a exibir a origem de rede registrada. O endereço aparece parcialmente oculto (ex.: 10.20.0.xxx), porque a página é pública — o endereço completo continua disponível apenas para quem tem acesso ao painel de assinaturas."),
            }),
        new(
            Versao: "5.20.0",
            Titulo: "Entrega de EPI volta a reconhecer o treinamento de NR-06",
            DataPublicacao: new DateTime(2026, 9, 23, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(
                    CategoriaNovidade.Correcao,
                    "Corrigido: a entrega de EPI acusava falta de NR-06 mesmo com o certificado lançado",
                    "A tela só reconhecia o curso quando a norma estava escrita exatamente como \"NR-6\". Cursos cadastrados como \"NR-06\" (ou \"NR-06 e NR-18\") não eram reconhecidos, e a entrega ficava bloqueada por mais certificados que fossem lançados.",
                    "Qualquer forma de escrever a norma é reconhecida — NR-06, NR 6, NR06 e normas que citam mais de uma NR."),
                new NovidadeSeedItem(
                    CategoriaNovidade.Melhoria,
                    "Dá para marcar \"Habilita EPI\" em curso que já estava cadastrado",
                    "O marcador que libera a entrega de EPI só podia ser definido no momento de criar o curso. Curso antigo ficava sem ele e não havia como corrigir pela tela.",
                    "No Catálogo de Cursos, cada curso tem o botão \"Habilita EPI (NR-06)\" para marcar ou retirar a qualquer momento."),
                new NovidadeSeedItem(
                    CategoriaNovidade.Melhoria,
                    "O aviso de NR-06 agora diz o que fazer",
                    "O aviso era o mesmo tanto para quem não tinha treinamento nenhum quanto para quem tinha o certificado lançado em um curso que não habilita EPI.",
                    "O aviso diferencia os dois casos e indica onde resolver: lançar o certificado em Treinamentos › Certificados, ou marcar o curso no Catálogo de Cursos."),
                new NovidadeSeedItem(
                    CategoriaNovidade.Melhoria,
                    "Certificado externo com arquivo anexado vale como prova da Integração de Segurança",
                    "A entrega de EPI só era liberada se o trabalhador tivesse assinado a Integração de Segurança dentro do sistema (digital ou facial). Quem fez o treinamento antes de a obra entrar no sistema nunca teria essa assinatura e ficava bloqueado.",
                    "Lançando o treinamento em Treinamentos › Certificados como certificado externo e anexando o arquivo digitalizado, o EPI é liberado — o documento anexado é a prova no lugar da assinatura. Sem o arquivo anexado, a assinatura continua sendo exigida."),
                new NovidadeSeedItem(
                    CategoriaNovidade.Correcao,
                    "Corrigido: obra sem curso de Integração de Segurança travava a entrega de EPI",
                    "Se nenhum curso estivesse marcado como Integração de Segurança, a tela nem chegava a consultar os treinamentos e acusava falta de NR-06 em todo mundo.",
                    "A verificação da NR-06 é feita sempre, independente de a obra ter configurado o curso de Integração de Segurança."),
            }),
        new(
            Versao: "5.21.0",
            Titulo: "Certificado de curso removido do catálogo volta a aparecer",
            DataPublicacao: new DateTime(2026, 9, 23, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(
                    CategoriaNovidade.Correcao,
                    "Corrigido: certificado sumia da lista quando o curso saía do Catálogo de Cursos",
                    "Se o curso do treinamento (ou a função do trabalhador) fosse excluído depois, o certificado desaparecia da sub-aba Certificados — e a entrega de EPI passava a dizer que o funcionário não tinha treinamento nenhum, mesmo com o certificado visível na aba Treinamentos do perfil dele.",
                    "O certificado continua na lista e continua liberando a entrega de EPI. Se o curso tiver saído do catálogo, a linha mostra \"Curso removido do catálogo\" em vez de esconder o registro."),
            }),
        new(
            Versao: "5.22.0",
            Titulo: "Documentos saem com o horário certo",
            DataPublicacao: new DateTime(2026, 9, 24, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(
                    CategoriaNovidade.Correcao,
                    "Corrigido: \"Emitido em\" dos PDFs vinha 3 horas adiantado",
                    "O servidor trabalha em horário universal (UTC), e o rodapé carimbava a hora dele em vez da hora do canteiro. Um documento emitido às 14h saía marcado como 17h — em APR, Ata de treinamento, Certificado, CIPA, DDS, Ficha de EPI, Inspeção e Permissão de Trabalho.",
                    "Todos os documentos passam a carimbar o horário de Brasília. Documentos emitidos antes desta correção continuam com a hora antiga registrada."),
            }),
        new(
            Versao: "5.23.0",
            Titulo: "Administrador pode excluir entrega de EPI",
            DataPublicacao: new DateTime(2026, 9, 24, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(
                    CategoriaNovidade.Novidade,
                    "Botão para excluir uma entrega de EPI registrada por engano",
                    "Entrega lançada errada ficava na lista para sempre — não havia como apagar pela tela.",
                    "Quem tem perfil de Administrador vê um botão de lixeira em cada linha da lista de entregas. A confirmação diz qual entrega será apagada e quantas unidades voltam para o estoque. Para os demais perfis o botão não aparece, e o servidor recusa a exclusão."),
                new NovidadeSeedItem(
                    CategoriaNovidade.Correcao,
                    "Excluir uma entrega devolve o EPI ao estoque da obra",
                    "A exclusão apagava a entrega mas não devolvia nada ao saldo: cada entrega apagada tirava unidades do estoque em definitivo, sem deixar rastro.",
                    "O que ainda estava com o trabalhador volta para o saldo da obra, com uma movimentação de estorno registrada no histórico do EPI. O que já tinha sido devolvido antes não é somado duas vezes."),
            }),
        new(
            Versao: "5.24.0",
            Titulo: "Exclusão de registro passa a ser só do Administrador",
            DataPublicacao: new DateTime(2026, 9, 24, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(
                    CategoriaNovidade.Melhoria,
                    "Apagar registro exige perfil de Administrador",
                    "Quem podia editar um registro também podia apagá-lo: APR, Permissão de Trabalho, instalação de EPC, treinamento/certificado e não conformidade sumiam de vez com um clique de qualquer perfil com permissão de edição.",
                    "Excluir passou a ser privilégio de Administrador nesses módulos e na entrega de EPI. Para os demais perfis o botão nem aparece. Ações de rotina continuam liberadas: trocar a foto de evidência do DDS, substituir o arquivo de um certificado e tirar um risco crítico de dentro da PT."),
                new NovidadeSeedItem(
                    CategoriaNovidade.Correcao,
                    "Excluir instalação de EPC devolve o material ao estoque",
                    "Assim como acontecia no EPI, instalar baixava o saldo e excluir não devolvia nada — o EPC sumia do estoque da obra em definitivo.",
                    "O que ainda estava instalado volta para o saldo, com movimentação de estorno no histórico. Instalação já removida não é somada de novo."),
            }),
        new(
            Versao: "5.25.0",
            Titulo: "Entrega de uniforme e inspeção também podem ser excluídas",
            DataPublicacao: new DateTime(2026, 9, 24, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(
                    CategoriaNovidade.Novidade,
                    "Excluir entrega de uniforme, com a peça voltando ao estoque",
                    "Entrega de uniforme não tinha como ser excluída de jeito nenhum — o registro ficava na lista para sempre.",
                    "O Administrador vê o botão de lixeira na lista de entregas. A peça volta para o estoque do tamanho correspondente na obra, com movimentação de estorno registrada."),
                new NovidadeSeedItem(
                    CategoriaNovidade.Novidade,
                    "Excluir inspeção, com proteção para as não conformidades",
                    "Inspeção também não tinha exclusão. E apagar uma inspeção em cascata levaria junto as não conformidades geradas a partir dela, que têm prazo, responsável e plano de ação próprios.",
                    "O Administrador pode excluir a inspeção e as respostas do checklist. Se a inspeção já gerou não conformidade, a exclusão é recusada e o sistema informa quantas são — resolva ou exclua essas não conformidades primeiro."),
            }),
        new(
            Versao: "5.26.0",
            Titulo: "Cadastro facial recusa foto ruim na hora",
            DataPublicacao: new DateTime(2026, 9, 24, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(
                    CategoriaNovidade.Melhoria,
                    "A foto do cadastro facial só é aceita se servir para reconhecimento",
                    "Qualquer foto era aceita no cadastro. Uma foto escura, tremida ou de longe entrava sem aviso — e o problema só aparecia semanas depois, quando o trabalhador tentava assinar e recebia \"rosto reconhecido com baixa confiança\", sem ninguém ligar uma coisa à outra.",
                    "A foto é conferida na hora do cadastro, com o trabalhador ainda na frente da câmera: resolução, um único rosto, rosto grande o suficiente no quadro e a avaliação de qualidade do próprio Azure. Quando recusa, a mensagem diz o que corrigir — iluminação, distância, boné ou óculos escuros — e a tela já mostra essas orientações antes da captura."),
            }),
        new(
            Versao: "5.27.0",
            Titulo: "A biometria confere se é a pessoa certa assinando",
            DataPublicacao: new DateTime(2026, 9, 24, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(
                    CategoriaNovidade.Correcao,
                    "Assinatura por rosto ou digital só vale se for o trabalhador do documento",
                    "O sistema registrava a assinatura de quem a biometria identificasse, sem conferir de quem era o documento. Se o reconhecimento facial trocasse duas pessoas parecidas, a entrega de um ficava assinada em nome do outro — e o registro parecia válido.",
                    "Antes de registrar, o sistema confere se a pessoa identificada é a mesma do documento (entrega de EPI, devolução, uniforme, treinamento e ficha de EPI). Quando não é, a assinatura é recusada dizendo de quem era o rosto ou a digital e de quem é o documento. O visto do responsável por sessão logada continua funcionando como antes, porque ali quem assina não é o trabalhador."),
            }),
        new(
            Versao: "5.28.0",
            Titulo: "Continuar inspeção voltou a abrir",
            DataPublicacao: new DateTime(2026, 9, 24, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(
                    CategoriaNovidade.Correcao,
                    "Inspeção em andamento abre mesmo depois de editar o checklist",
                    "Quando o checklist era editado no Catálogo de inspeções, as inspeções que já estavam em andamento com a versão anterior passavam a mostrar \"Not Found\" ao clicar em \"Continuar inspeção\" — no alojamento e nos demais tipos.",
                    "A inspeção abre normalmente e continua com os itens da versão do checklist com que foi iniciada. As próximas inspeções já usam a versão nova."),
            }),
        new(
            Versao: "5.29.0",
            Titulo: "Monte a equipe direto na APR",
            DataPublicacao: new DateTime(2026, 9, 24, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(
                    CategoriaNovidade.Novidade,
                    "Salvar os responsáveis marcados como equipe",
                    "O campo Equipe da APR ficava sempre em \"Nenhuma\": não havia onde cadastrar equipes, e a cada APR era preciso procurar e marcar os responsáveis um por um na lista.",
                    "Marque os responsáveis, clique em \"Salvar seleção como equipe\", dê um nome e, se quiser, escolha o encarregado. A equipe fica salva na obra da atividade. Quem já estava em outra equipe passa para a nova, e a tela avisa antes de salvar."),
                new NovidadeSeedItem(
                    CategoriaNovidade.Melhoria,
                    "Escolher a equipe já marca os responsáveis",
                    "Selecionar uma equipe na APR não mudava nada na lista de responsáveis.",
                    "Ao escolher a equipe, todos os membros dela ficam marcados como responsáveis. Dá para desmarcar ou incluir alguém antes de salvar a APR."),
            }),
        new(
            Versao: "5.30.0",
            Titulo: "Botão Criar virou Atalhos",
            DataPublicacao: new DateTime(2026, 9, 24, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(
                    CategoriaNovidade.Melhoria,
                    "Atalhos do dia a dia no topo da tela",
                    "O botão verde \"Criar\" no topo levava a PGR, APR, funcionário, ocorrência e treinamento — nem sempre o que se usa no campo todo dia.",
                    "O botão agora se chama \"Atalhos\" e leva direto a DDS, EPI, Treinamento, Inspeção e Ocorrência. O campo \"Buscar no sistema\", que só levava a algumas telas por palavra-chave, saiu do topo, assim como o ícone de Pendências, que repetia o sininho de alertas."),
            }),
        new(
            Versao: "5.31.0",
            Titulo: "Chamados do Suporte IA avisam no Teams",
            DataPublicacao: new DateTime(2026, 9, 25, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(
                    CategoriaNovidade.Melhoria,
                    "Todo chamado do Suporte IA chega no Teams do responsável",
                    "O responsável pelo suporte só era avisado no Teams quando a IA concluía que o chamado exigia mudança no sistema. Dúvidas e chamados respondidos pela própria IA chegavam apenas por fora do Teams.",
                    "Todo chamado aberto na Central de Suporte IA agora gera aviso no sininho do Teams do responsável e um evento no calendário dele, na data do prazo de atendimento: Crítica no mesmo dia, Alta em 1, Média em 3 e Baixa em 5 dias úteis. Quando o chamado é resolvido ou recusado, o evento sai do calendário."),
            }),
        new(
            Versao: "5.32.0",
            Titulo: "Visualize documentos sem baixar",
            DataPublicacao: new DateTime(2026, 9, 25, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(
                    CategoriaNovidade.Melhoria,
                    "Botão Visualizar ao lado de cada Baixar",
                    "Para ver um DDS, APR, PT, inspeção, ficha de EPI, certificado ou ata era preciso baixar o PDF. Dentro do Teams, a pré-visualização de certificados e de Documentos & Procedimentos abria em branco.",
                    "O documento abre numa janela dentro do próprio sistema, com todas as páginas, também no Teams. Se precisar do arquivo, é só clicar em Baixar na mesma janela."),
            }),
        new(
            Versao: "5.33.0",
            Titulo: "Botões de ação com cores da AAHBRANT",
            DataPublicacao: new DateTime(2026, 9, 25, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(
                    CategoriaNovidade.Melhoria,
                    "Cada ação agora tem sua cor",
                    "Os botões das tabelas eram só ícones soltos, sem fundo — Ver, Baixar e Excluir pareciam iguais.",
                    "Ver e Editar têm contorno vinho, Baixar é vinho sólido e Excluir é vermelho, em todas as telas do sistema."),
                new NovidadeSeedItem(
                    CategoriaNovidade.Correcao,
                    "Certificados: botão de anexar só quando falta o arquivo",
                    "O ícone de alerta para anexar aparecia também em certificados emitidos pelo sistema, que não precisam de anexo.",
                    "O botão de anexar (âmbar) só aparece em certificado externo que ainda não tem o arquivo escaneado, e some depois do envio."),
            }),
        new(
            Versao: "5.34.0",
            Titulo: "Assinatura e presença por digital ou facial",
            DataPublicacao: new DateTime(2026, 9, 29, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(
                    CategoriaNovidade.Novidade,
                    "Presença no DDS por digital ou reconhecimento facial, à escolha do operador",
                    "A presença no DDS era confirmada só pela digital, e não havia como escolher quem da obra participaria.",
                    "Selecione os funcionários da obra no DDS e confirme a presença de cada um pelo botão \"Confirmar por digital\" ou \"Confirmar por facial\"."),
                new NovidadeSeedItem(
                    CategoriaNovidade.Novidade,
                    "A APR agora pode ser assinada por digital ou reconhecimento facial",
                    "A aba Assinaturas da APR só registrava a ciência manualmente, sem confirmar a identidade de quem assinava.",
                    "Na aba Assinaturas da APR, o botão \"Assinar com digital ou facial\" abre a assinatura eletrônica, como já acontecia no DDS, na PT e nas inspeções."),
                new NovidadeSeedItem(
                    CategoriaNovidade.Novidade,
                    "Nova tela para registrar e acompanhar os leitores de digital das obras",
                    "Cada PC de obra com leitor de digital precisava ser configurado por fora do sistema.",
                    "Em Administração > \"Leitores de digital\" você registra o leitor de cada obra, acompanha se ele está conectado e revoga um PC perdido ou trocado."),
                new NovidadeSeedItem(
                    CategoriaNovidade.Melhoria,
                    "Digital e facial disponíveis em todas as obras, com botões no mesmo padrão",
                    "A assinatura por digital ou facial só funcionava nas obras em que alguém tivesse ligado o método por trás do sistema.",
                    "Toda obra aceita os dois métodos, e o botão de digital tem o mesmo tamanho do de facial. Dá para restringir por obra em Administração > Obras > Editar."),
                new NovidadeSeedItem(
                    CategoriaNovidade.Melhoria,
                    "Cadastro da digital com duas leituras e aviso sonoro",
                    "A digital era cadastrada com uma única leitura, e uma leitura ruim atrapalhava o reconhecimento nas assinaturas seguintes.",
                    "O cadastro pede duas leituras do mesmo dedo e só grava se elas coincidirem. Um bipe avisa quando retirar o dedo, e outro confirma cada assinatura ou presença aceita."),
                new NovidadeSeedItem(
                    CategoriaNovidade.Melhoria,
                    "Cadastro facial com guia de captura e fotos guardadas no perfil",
                    "O cadastro facial abria a câmera direto, e a foto usada não ficava registrada no perfil do funcionário.",
                    "Antes de fotografar, um guia explica como tirar a foto (sem óculos, ambiente claro, rosto de frente) e só abre a câmera após o OK. As fotos aprovadas ficam no perfil, na aba Cofre de Assinaturas."),
                new NovidadeSeedItem(
                    CategoriaNovidade.Correcao,
                    "Corrigido: horário da assinatura aparecia 3 horas adiantado",
                    "A tela mostrava, por exemplo, \"às 15:22\" para uma assinatura feita às 12:22.",
                    "O horário da assinatura aparece no horário local, igual ao relógio de quem assinou."),
                new NovidadeSeedItem(
                    CategoriaNovidade.Correcao,
                    "Corrigido: funcionários mais antigos não apareciam na lista do DDS",
                    "Funcionários cadastrados antes de setembro não eram listados para seleção no DDS.",
                    "Todos os funcionários ativos da obra aparecem na lista do DDS."),
            }),
        new(
            Versao: "5.35.0",
            Titulo: "Escolher funcionários ficou mais fácil",
            DataPublicacao: new DateTime(2026, 9, 29, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(
                    CategoriaNovidade.Melhoria,
                    "Lista com busca para escolher responsáveis, equipe e participantes",
                    "Os funcionários apareciam como uma nuvem de botões soltos, difícil de percorrer e de achar um nome.",
                    "Na APR (Responsáveis), na Permissão de Trabalho (Equipe executante) e nas Turmas de treinamento (Participantes), os nomes aparecem numa lista com campo de busca, contador de selecionados e botões para marcar os resultados da busca ou limpar a seleção."),
                new NovidadeSeedItem(
                    CategoriaNovidade.Melhoria,
                    "Botão flutuante \"Suporte IA\" removido das telas",
                    "O botão ficava fixo no canto e cobria parte das telas.",
                    "A Central de Suporte IA continua disponível pelo item \"Suporte IA\" na barra lateral."),
            }),
        new(
            Versao: "5.36.0",
            Titulo: "Preparação da integração de estoque com o G-SUPRI",
            DataPublicacao: new DateTime(2026, 9, 30, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Painel de recebimentos e vínculos do G-SUPRI em Administração",
                    "As entradas de estoque precisavam ser lançadas novamente no SST.",
                    "O SST está preparado para receber materiais pelo G-SUPRI, controlar reenvios e mostrar pendências de vínculo ou liberação. O envio depende da conexão e ativação pela equipe responsável."),
            }),
        new(
            Versao: "5.37.0",
            Titulo: "Catálogo de APR e PT por atividade",
            DataPublicacao: new DateTime(2026, 9, 30, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Aba Catálogo em APR e em Permissão de Trabalho",
                    "Para emitir uma APR ou PT de uma atividade da obra, era preciso preencher tudo do zero.",
                    "A aba Catálogo lista as atividades da obra com os riscos do PGR e mostra quais estão sem APR ou PT vigente. Com um clique em \"+\", o sistema gera o documento em elaboração já preenchido com os riscos e as medidas de controle do PGR, para você revisar antes de aprovar ou liberar."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Aprovações e liberações usam o usuário logado",
                    "Ao aprovar uma APR ou liberar, suspender, revalidar e encerrar uma PT, a tela pedia para digitar o código (ID) do usuário responsável.",
                    "O sistema registra automaticamente o usuário que está logado, sem precisar digitar nada. Não é mais possível assinar em nome de outra pessoa."),
            }),
        new(
            Versao: "5.37.1",
            Titulo: "Biometria cadastrada uma única vez",
            DataPublicacao: new DateTime(2026, 9, 30, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Digital e reconhecimento facial são cadastrados só uma vez por funcionário",
                    "Mesmo depois de cadastrada a digital ou o facial, os botões de cadastro continuavam disponíveis, permitindo cadastrar de novo.",
                    "Depois do cadastro concluído com sucesso, os botões somem e a tela mostra a data em que a biometria foi cadastrada. O sistema também recusa um segundo cadastro."),
            }),
        new(
            Versao: "5.37.2",
            Titulo: "Documento do DDS mais enxuto",
            DataPublicacao: new DateTime(2026, 9, 30, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "PDF do DDS traz só os temas e a Lista de Presença",
                    "O PDF do DDS diário imprimia também o checklist de verificação, deixando o documento longo.",
                    "O PDF mostra apenas os temas do dia e a Lista de Presença, numerada. O checklist continua sendo preenchido no sistema, mas não sai mais no documento."),
            }),
        new(
            Versao: "5.37.3",
            Titulo: "DDS com fila de digitais",
            DataPublicacao: new DateTime(2026, 9, 30, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Fila de digitais e lista completa no DDS",
                    "Era preciso selecionar os funcionários um a um e clicar em \"Confirmar por digital\" na linha de cada pessoa.",
                    "Ao abrir o DDS, todos os funcionários da obra já entram na lista. O botão \"Abrir fila\" deixa o leitor aberto: cada funcionário encosta o dedo e a presença é registrada sozinha, com bipe só quando der certo. Digital não reconhecida aparece como erro na tela. O reconhecimento facial continua em cada linha."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Aviso de quem faltou ao finalizar o DDS",
                    "Era possível finalizar o DDS sem perceber que havia funcionários da lista sem presença.",
                    "Antes de finalizar, o sistema avisa quantos e quais funcionários da lista ainda estão sem presença confirmada."),
                new NovidadeSeedItem(CategoriaNovidade.Correcao,
                    "Erro ao criar DDS com tema de descrição longa",
                    "Escolher um tema com descrição muito longa (como o de câncer de mama) gerava \"erro inesperado\" ao criar o DDS.",
                    "O DDS é criado normalmente com temas de descrição longa."),
            }),
        new(
            Versao: "5.37.4",
            Titulo: "Fotos de evidência mais flexíveis e horas corrigidas",
            DataPublicacao: new DateTime(2026, 10, 1, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Anexar foto da galeria nas evidências",
                    "Quando o aparelho não conseguia obter a localização, não era possível concluir as fotos de evidência nem finalizar o DDS.",
                    "No diálogo \"Tirar foto\" há o botão \"Anexar foto da galeria (sem geolocalização)\". A foto fica marcada como anexada da galeria e exige só a descrição do local. A localização também passou a ser pedida ao navegador quando o Teams não a oferece, e o diálogo não corta mais o texto."),
                new NovidadeSeedItem(CategoriaNovidade.Correcao,
                    "Horário das assinaturas do DDS em horário de Brasília",
                    "A hora das assinaturas aparecia 3 horas adiantada, inclusive com horário futuro.",
                    "A lista de presença, o Cofre de Assinaturas e o comprovante em PDF mostram as horas no horário de Brasília. Comprovantes já gerados precisam ser gerados de novo."),
            }),
        new(
            Versao: "5.37.5",
            Titulo: "Só a NR-06 habilita a entrega de EPI",
            DataPublicacao: new DateTime(2026, 10, 2, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Correcao,
                    "Catálogo de cursos: habilitação de EPI fixa na NR-06",
                    "Cada curso do catálogo tinha um botão \"Habilita EPI (NR-06)\", e era possível marcar outro curso (como a NR-11) para liberar a entrega de EPI.",
                    "Apenas o curso da NR-06 habilita a entrega de EPI. O botão e a caixa de marcação foram removidos e o sistema não aceita mais outro curso nessa função."),
            }),
        new(
            Versao: "5.37.6",
            Titulo: "Canhoto de EPI volta a imprimir",
            DataPublicacao: new DateTime(2026, 10, 2, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Correcao,
                    "Imprimir o canhoto do carrinho de EPI",
                    "Ao clicar em imprimir o canhoto no carrinho de EPI, nada acontecia dentro do Teams.",
                    "O canhoto abre numa janela da própria tela, com as fotos dos EPIs, e o botão Imprimir envia para a impressora."),
            }),
        new(
            Versao: "5.38.0",
            Titulo: "Inspeção de veículos e equipamentos",
            DataPublicacao: new DateTime(2026, 10, 2, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Nova aba Veículos em Inspeções",
                    "Não havia como inspecionar caminhões, retroescavadeiras e escavadeiras no sistema: o check list era feito só na planilha.",
                    "Em Operação > Inspeções > Veículos, escolha a obra e depois o tipo (caminhão basculante, retroescavadeira, escavadeira hidráulica, caminhão carroceria ou caminhão munck). Aparecem todos os veículos daquele tipo na obra, cada um com seu card, botão de inspeção, histórico e PDF."),
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Cadastro de veículos feito pelo próprio SST",
                    "Os veículos não vêm de nenhum outro sistema.",
                    "O Técnico cadastra o veículo (placa/prefixo, modelo, subcontratada, responsável) na própria aba e pode trocá-lo de obra sem perder o histórico. Só o Administrador exclui."),
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Checklist por tipo de veículo e foto só nas não conformidades",
                    "Os 5 check lists estavam apenas na planilha \"CHECK LIST - AT CUIA\".",
                    "Cada tipo tem seu checklist (Conforme, Não conforme ou Não aplicável), editável em Catálogo de inspeções. A foto é pedida somente nos itens marcados como Não conforme, uma por item, e o PDF mostra a identificação do veículo."),
            }),
        new(
            Versao: "5.38.1",
            Titulo: "Ficha de EPI com a tabela de entregas antes do termo",
            DataPublicacao: new DateTime(2026, 10, 2, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Nova ordem das seções da Ficha de EPI",
                    "A ficha trazia o Termo de Recebimento e Compromisso de Uso antes do Controle de Entrega de EPI.",
                    "O Controle de Entrega de EPI passou a ser o item 2 e o Termo de Recebimento e Compromisso de Uso o item 3. Só as fichas geradas a partir de agora saem na nova ordem."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Coluna \"Observação\" e fim do texto final da Ficha de EPI",
                    "A coluna da tabela de entregas se chamava \"Motivo\" e a ficha terminava com uma seção \"Observação\" de texto fixo.",
                    "A coluna agora se chama \"Observação\" e continua mostrando o motivo da entrega. A seção final de texto fixo foi removida."),
            }),
        new(
            Versao: "5.39.0",
            Titulo: "Nova tela Início",
            DataPublicacao: new DateTime(2026, 10, 4, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "O Dashboard agora se chama Início e está mais claro",
                    "A tela inicial mostrava sete cards separados, com um mini calendário ao lado e a barra de filtros em um quadro à parte.",
                    "O título \"Início\" e os filtros de período e obra ficam no topo, e os indicadores aparecem numa faixa única, mais fácil de ler de uma vez."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Calendário virou um item do menu",
                    "O calendário aparecia como uma miniatura no Dashboard.",
                    "O item \"Calendário\" é o último do menu lateral e abre a página completa, com as mesmas funções de antes."),
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Todas as ocorrências em um só card, com filtro por tipo",
                    "O Dashboard mostrava apenas os quase-acidentes.",
                    "O card de Ocorrências traz o total e a contagem de acidentes, incidentes, quase-acidentes, condições inseguras, atos inseguros e doenças ocupacionais, com a evolução dos últimos 6 meses. Clique num tipo para ver só ele no gráfico e nos últimos registros; o link do topo abre a tela de Ocorrências."),
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Aptidão por treinamento",
                    "O indicador \"Treinamentos em dia\" mostrava só um percentual, sem dizer quem estava com o curso vencido.",
                    "Escolha o curso (NR-35, NR-18, NR-10 e outros) e veja quantos trabalhadores que precisam dele estão em dia, vencem em 30 dias, estão vencidos ou nunca fizeram o curso. A conta usa a Matriz de Treinamento por função."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Taxa de Gravidade em card próprio",
                    "A Taxa de Gravidade dividia a faixa de indicadores e mostrava só o número.",
                    "O card mostra a taxa, a comparação com a meta, a evolução mensal (quando há horas-homem lançadas em pelo menos dois meses) e os dias perdidos, dias debitados e horas-homem usados no cálculo."),
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Conformidade por obra",
                    "Não havia como comparar as obras num só lugar.",
                    "Um novo card mostra a conformidade de cada obra (média de EPI, treinamentos e ASO em dia), da mais atrasada para a melhor, para indicar onde agir primeiro."),
            }),
        new(
            Versao: "5.40.0",
            Titulo: "Início: indicadores de segurança mais claros",
            DataPublicacao: new DateTime(2026, 10, 4, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Novo indicador: Podem trabalhar hoje",
                    "Não havia como saber, de relance, quantos trabalhadores estavam liberados para trabalhar.",
                    "O Início mostra quantos trabalhadores ativos estão liberados (ASO válido, treinamentos da função em dia e EPIs obrigatórios válidos) e quantos estão bloqueados, com o motivo de cada bloqueio. Uma pessoa pode ter mais de um motivo."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "EPI vencido por número de trabalhadores",
                    "O card mostrava só um percentual de conformidade de EPI, sem dizer quantas pessoas estavam com EPI vencido.",
                    "O card mostra quantos trabalhadores têm EPI vencido e quantas entregas estão vencidas."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Não conformidades em atraso em destaque",
                    "O card mostrava o total de não conformidades abertas, sem separar as que estouraram o prazo.",
                    "O card mostra quantas estão em atraso e o maior atraso, e informa o total de abertas logo abaixo."),
                new NovidadeSeedItem(CategoriaNovidade.Correcao,
                    "Gráfico de ASO agora considera a validade",
                    "Um ASO apto que já tinha vencido continuava contado como \"apto\" no gráfico.",
                    "O gráfico separa aptos válidos, os que vencem em 30 dias e os vencidos, além de inaptos, restrição temporária e sem ASO."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Dias sem acidente com afastamento",
                    "A Taxa de Gravidade aparecia sem indicar há quanto tempo não havia acidente com afastamento.",
                    "O card da Taxa de Gravidade mostra os dias desde o último acidente com afastamento, com a data e a obra."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Pior indicador de cada obra",
                    "A conformidade por obra mostrava só a média, que escondia o ponto mais fraco.",
                    "Cada obra mostra também o pior indicador entre EPI, treinamentos e ASO."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Rótulos \"hoje\", \"no período\" e \"acumulado\" nos cards",
                    "Não ficava claro quais cards obedecem ao filtro de período.",
                    "Cada card informa se mostra a situação de hoje, segue o filtro de período ou é o acumulado."),
            }),
        new(
            Versao: "5.40.1",
            Titulo: "Fotos do DDS no documento de presença",
            DataPublicacao: new DateTime(2026, 10, 5, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "As 3 fotos obrigatórias do DDS agora saem no PDF",
                    "O documento da Lista de Presença trazia só os temas e as assinaturas, sem as fotos tiradas no encerramento.",
                    "Uma nova seção, \"Registro Fotográfico\", mostra as 3 fotos lado a lado, depois da lista de presença e antes da assinatura do responsável. Cada foto traz data e hora, local e coordenadas da captura; fotos anexadas da galeria aparecem como \"Sem geolocalização\". Vale para os PDFs gerados a partir de agora."),
            }),
        new(
            Versao: "5.40.2",
            Titulo: "Empresa contratante com o nome da obra",
            DataPublicacao: new DateTime(2026, 10, 5, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Correcao,
                    "Ficha de EPI e termos mostram o nome da obra como contratante",
                    "A Ficha de EPI trazia \"não informado\" em \"Empresa contratante\", e os termos de EPI e Uniforme citavam sempre o mesmo consórcio.",
                    "A empresa contratante e o texto \"Declaro ter recebido do...\" passam a usar o nome da obra do funcionário."),
                new NovidadeSeedItem(CategoriaNovidade.Correcao,
                    "Visualização de PDF não falha mais após uma atualização do sistema",
                    "Com o app aberto durante uma atualização, a Ficha de EPI mostrava o erro \"Failed to fetch dynamically imported module\".",
                    "O app se recarrega sozinho uma vez e abre o documento normalmente."),
            }),
        new(
            Versao: "5.41.0",
            Titulo: "Vários funcionários numa mesma ocorrência",
            DataPublicacao: new DateTime(2026, 10, 5, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Funcionários envolvidos no registro de acidente/incidente",
                    "Só dava para indicar um funcionário por ocorrência. Quando mais de uma pessoa estava envolvida, era preciso registrar a mesma ocorrência várias vezes.",
                    "Escolha a obra e marque todos os funcionários envolvidos, com busca por nome. A ocorrência continua sendo um único registro, com uma só investigação, e aparece no perfil de cada envolvido. Na lista, aparece o nome do primeiro e o total de envolvidos (ex.: \"Carlos +1\")."),
            }),
        new(
            Versao: "5.41.1",
            Titulo: "Nova inspeção depois de excluir a anterior",
            DataPublicacao: new DateTime(2026, 10, 5, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Correcao,
                    "\"Nova inspeção\" de veículo e alojamento voltou a funcionar após uma exclusão",
                    "Depois de excluir uma inspeção em andamento, abrir uma nova inspeção do mesmo veículo ou alojamento mostrava \"Ocorreu um erro inesperado\".",
                    "A inspeção excluída deixa de ocupar a vaga e a nova inspeção abre normalmente."),
            }),
        new(
            Versao: "5.42.0",
            Titulo: "Imagem da digital e foto no Cofre de Assinaturas",
            DataPublicacao: new DateTime(2026, 10, 6, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Imagem da digital e foto do rosto como evidência da assinatura",
                    "No Cofre de Assinaturas, as assinaturas por digital apareciam como \"Sem foto\", sem nenhum registro visual do que foi lido.",
                    "As novas assinaturas por digital guardam a imagem da impressão lida pelo leitor, e as presenças por reconhecimento facial no DDS guardam a foto do rosto. As duas abrem pelo botão de imagem no Cofre. Assinaturas anteriores continuam sem imagem e agora mostram \"Anterior ao registro de imagem\"."),
                new NovidadeSeedItem(CategoriaNovidade.Correcao,
                    "IP sempre registrado nas assinaturas",
                    "Presenças no DDS e certificados de treinamento eram gravados com o IP \"Não registrado\".",
                    "O IP do dispositivo que realizou a assinatura passa a ser gravado em todas as assinaturas novas. Registros antigos não têm como ser corrigidos."),
            }),
        new(
            Versao: "5.43.0",
            Titulo: "Cards e gráficos no relatório de fiscalização",
            DataPublicacao: new DateTime(2026, 10, 6, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Cards e gráficos do funcionário no relatório de fiscalização (PDF)",
                    "O relatório de fiscalização trazia só textos e listas, sem os cards e gráficos que aparecem no perfil do funcionário.",
                    "O PDF agora tem uma seção de resumo logo depois dos dados gerais, com os cards (EPIs ativos, presença em DDS, trocas de EPI no ano e treinamentos válidos) e os gráficos de status dos EPIs, assiduidade em DDS, motivo das trocas e frequência de trocas por EPI."),
            }),
        new(
            Versao: "5.44.0",
            Titulo: "Log de assinaturas na Ficha de EPI",
            DataPublicacao: new DateTime(2026, 10, 6, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Ficha de EPI com foto do funcionário e log completo das assinaturas",
                    "A ficha mostrava só o resultado das assinaturas (assinado ou pendente), sem o detalhe de como cada uma foi feita.",
                    "A ficha ganhou a foto de cadastro no cabeçalho (o CPF sai completo e o turno saiu da grade) e, depois do termo, páginas novas com o log de todas as assinaturas de EPI do funcionário. Cada assinatura mostra o cupom da entrega, o método, o IP, o equipamento, a localização informada pelo aparelho e as imagens de cadastro e da assinatura lado a lado, com marca d'água de confidencial. As assinaturas por reconhecimento facial destacam a validação do Microsoft Azure AI Face. Assinaturas anteriores mostram \"anterior à implantação\" nos dados que ainda não eram guardados."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Mais rastro nas novas assinaturas",
                    "Só o IP e o método ficavam registrados em cada assinatura.",
                    "As novas assinaturas guardam também o equipamento, a geolocalização (quando o usuário permite) e, nas faciais, os dados da validação no Azure. Quem cadastra a digital passa a ter a imagem do cadastro guardada de forma criptografada."),
            }),
        new(
            Versao: "5.45.0",
            Titulo: "Câmera facial com detector de rosto e recadastro pelo técnico",
            DataPublicacao: new DateTime(2026, 10, 7, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Detector de rosto na câmera do reconhecimento facial",
                    "A câmera só mostrava um oval de guia. Foto ruim (rosto longe, de lado, no escuro ou contra a luz) só era recusada depois de enviada, com a mensagem de baixa confiança.",
                    "Um quadrado acompanha o rosto na tela e avisa na hora: sem rosto, mais de um rosto, rosto longe, fora do centro, pouca luz, luz forte demais ou contraluz. O botão Capturar só libera quando o rosto está bom. Vale no cadastro facial, na presença do DDS e do treinamento e na assinatura. É uma ajuda: a conferência do rosto continua sendo feita pelo Azure."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Técnico pode refazer o cadastro facial do funcionário da sua obra",
                    "Quando a foto de cadastro saía ruim, não havia como refazer pelo sistema.",
                    "Na aba Assinatura do funcionário, o botão Refazer cadastro facial apaga o cadastro no Azure e libera uma nova captura. É obrigatório informar o motivo, e fica registrado quem refez e quando. As fotos antigas ficam arquivadas, então as assinaturas já feitas continuam com a prova no log da Ficha de EPI."),
            }),
        new(
            Versao: "5.46.0",
            Titulo: "Fila facial no DDS e cadastros faciais para revisar",
            DataPublicacao: new DateTime(2026, 10, 7, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Fila facial na presença do DDS",
                    "A presença por rosto era confirmada funcionário por funcionário, escolhendo a pessoa na linha antes de abrir a câmera.",
                    "O botão Abrir fila facial, ao lado da fila da digital, abre a câmera em tela cheia (próprio para tablet). Cada funcionário olha para a câmera e a presença é confirmada sozinha, com bipe e o nome em letras grandes. Quem já teve a presença confirmada recebe o aviso, sem registrar de novo. Se o rosto for parecido com o de outra pessoa, a leitura é recusada e o funcionário usa a digital, para nunca confirmar o colega errado."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Lista de cadastros faciais para revisar",
                    "Quem tinha um cadastro facial fraco só era descoberto quando falhava na hora de assinar ou confirmar presença.",
                    "Em Pessoas aparece a lista de funcionários com 3 ou mais falhas de reconhecimento nos últimos 30 dias, com o botão para abrir o cadastro e refazer a foto. Quem refaz o cadastro sai da lista sozinho. As falhas são guardadas sem a foto, por 90 dias."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Resumo do DDS no Telegram",
                    "O encerramento do DDS não avisava ninguém sobre as falhas do reconhecimento facial.",
                    "Ao encerrar o DDS, um resumo vai para o grupo de SST do Telegram: presenças por facial e digital, quantidade de falhas e as matrículas que precisam refazer o cadastro. Sem nome, sem CPF e sem foto. Só envia quando o chat estiver configurado no ambiente."),
            }),
        new(
            Versao: "5.47.0",
            Titulo: "Relatório do DDS em imagem no Telegram",
            DataPublicacao: new DateTime(2026, 10, 7, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Resumo do DDS no Telegram agora é uma imagem no padrão AAHBRANT",
                    "O resumo que chegava ao encerrar o DDS era só texto corrido.",
                    "O resumo chega como uma imagem com o cabeçalho da marca, os cards de presença (total, facial e digital), a barra por método, o alerta de falhas do reconhecimento facial e as matrículas que precisam refazer o cadastro, com uma legenda curta. Continua sem nome, CPF ou foto. Se a imagem não puder ser gerada ou enviada, o resumo vai em texto, como antes."),
            }),
        new(
            Versao: "5.48.0",
            Titulo: "Lista de presença diária do DDS e página Relatórios",
            DataPublicacao: new DateTime(2026, 10, 7, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Lista de presença do DDS todo dia às 8h, no Telegram e no sininho",
                    "A presença do DDS só podia ser conferida abrindo o DDS ou o PDF.",
                    "Todo dia às 08:00 o sistema envia, para cada DDS encerrado ainda não informado, uma imagem no padrão AAHBRANT com quem estava, a hora de cada assinatura e quem faltou (com aviso de falta repetida), mais o PDF do DDS. O mesmo aviso chega no sininho do Teams de quem está cadastrado como destinatário da obra."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Duração do DDS",
                    "Não havia como saber quanto tempo cada DDS durou.",
                    "O relatório mostra a duração do DDS (da primeira à última assinatura de participante) e também a hora em que o DDS foi fechado e quanto se demorou para fechar. O fechamento passa a ser registrado a partir desta versão."),
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Página Relatórios e tela Destinatários dos relatórios",
                    "Os avisos enviados não ficavam guardados em lugar nenhum.",
                    "A nova página Relatórios guarda cada relatório gerado, com a imagem e o PDF. Em Administração, a aba Destinatários dos relatórios define quem recebe o quê em cada obra (ou em todas, para a diretoria), com o botão Sugerir pelos perfis para começar pelos técnicos e engenheiros de segurança."),
                new NovidadeSeedItem(CategoriaNovidade.Correcao,
                    "Sininho do Teams para quem ainda não abriu o app",
                    "Quem nunca tinha entrado no app pelo Teams ficava sem o aviso no sininho.",
                    "O aviso agora também chega a quem ainda não entrou no app, usando o e-mail do usuário. O app do SST precisa estar instalado no Teams dessa pessoa."),
            }),
        new(
            Versao: "5.49.0",
            Titulo: "Câmera do cadastro facial mais confiável e captura automática",
            DataPublicacao: new DateTime(2026, 10, 7, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Correcao,
                    "Câmera do cadastro facial que abria sem imagem",
                    "Em alguns computadores a luz da câmera acendia, mas a janela ficava em branco e presa em \"Preparando o detector de rosto\".",
                    "A imagem agora aparece assim que a janela abre. Se o detector de rosto demorar mais de 15 segundos para carregar, a câmera segue só com o oval, sem travar."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Foto tirada sozinha quando o rosto fica verde",
                    "O técnico precisava clicar em Capturar depois do rosto ficar aprovado.",
                    "Quando o rosto fica aprovado (verde) por um segundo e meio seguido, a foto é tirada automaticamente, com um anel de contagem na tela. Se a pessoa se mexer, a contagem recomeça. A chave \"Captura automática\" permite desligar, e o botão Capturar continua disponível."),
            }),
        new(
            Versao: "5.50.0",
            Titulo: "Foto do cadastro facial vira a foto do perfil",
            DataPublicacao: new DateTime(2026, 10, 7, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Foto do perfil atualizada no cadastro e no recadastro facial",
                    "A foto do perfil do funcionário e a foto do cadastro facial eram duas coisas separadas, e a do perfil ficava desatualizada ou vazia.",
                    "Quando o cadastro ou o recadastro facial é concluído, a foto aprovada passa a ser também a foto do perfil, substituindo a anterior. A foto biométrica continua guardada à parte, com hash, para auditoria. Quem já tinha facial cadastrado não é alterado agora: a foto só muda no próximo cadastro ou recadastro."),
            }),
        new(
            Versao: "5.51.0",
            Titulo: "Lista de funcionários com mais informação",
            DataPublicacao: new DateTime(2026, 10, 7, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Nova tabela de funcionários em Pessoas",
                    "A lista mostrava só o nome (com matrícula e função em letra pequena) e uma coluna de situação.",
                    "A lista agora tem as colunas Nome, Matrícula, Função, Regime (CLT, Terceirizado etc.) e ASO, com o resultado e a validade do último ASO, ou o aviso de ASO vencido ou sem ASO. A foto ficou maior e o nome aparece completo, em uma linha."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Botões de foto, Excluir e digital saíram da lista",
                    "Cada linha da lista tinha botões de foto, Excluir e cadastro de digital.",
                    "Esses botões não aparecem mais na lista, para evitar cliques por engano. A foto e o cadastro de digital ficam no perfil do funcionário."),
            }),
        new(
            Versao: "5.52.0",
            Titulo: "Foto do funcionário na ficha de EPI",
            DataPublicacao: new DateTime(2026, 10, 8, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Foto 3x4 na ficha de EPI",
                    "A ficha de EPI mostrava a foto pequena, dentro de uma moldura e com o texto \"Foto de cadastro\".",
                    "A foto agora aparece solta, no formato 3x4, sem moldura e sem o texto, ao lado dos dados do trabalhador."),
            }),
        new(
            Versao: "5.53.0",
            Titulo: "Localização das fotos mais rápida",
            DataPublicacao: new DateTime(2026, 10, 8, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Correcao,
                    "Localização da foto no iPhone e no computador",
                    "No iPhone e no computador, a localização da foto demorava e muitas vezes terminava em \"Tempo de localização esgotado\".",
                    "A localização começa a ser buscada assim que a câmera abre e fica se atualizando sozinha. A tela mostra se ainda está buscando, se a precisão ainda passa de 100 m ou se a localização está pronta, e explica como liberar a permissão no iPhone e no Windows."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Sem o campo \"Local da foto\"",
                    "Para tirar a foto era preciso escrever o local (ex.: galpão 2) e, sem isso, a foto ficava com pendência.",
                    "O campo saiu da tela da câmera e não é mais exigido. Fotos antigas continuam mostrando o local que foi escrito."),
            }),
        new(
            Versao: "5.54.0",
            Titulo: "Suporte IA: abra chamado falando",
            DataPublicacao: new DateTime(2026, 10, 8, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Relatar por voz na Central de Suporte IA",
                    "Para abrir um chamado era preciso digitar e escolher tipo, severidade, título, módulo e descrição.",
                    "Clique em \"Relatar por voz\", fale o problema e clique em \"Parar e preencher\". A IA preenche o chamado inteiro; você confere, corrige se quiser e clica em \"Abrir chamado\". O áudio não é salvo."),
            }),
        new(
            Versao: "5.55.0",
            Titulo: "Ocorrências: relate e a IA monta o registro e o plano de ação",
            DataPublicacao: new DateTime(2026, 10, 9, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Relato por voz ou por escrito no registro de ocorrência",
                    "O registro de acidente ou incidente era preenchido campo a campo.",
                    "Escolha a obra, clique em \"Relatar por voz\" ou \"Escrever relato\" e conte o que aconteceu. A IA preenche tipo, gravidade, atividade, local, data, hora, lesão, atendimento e afastamento, localiza os funcionários citados no cadastro da obra e pergunta o que faltou. Você revisa e registra."),
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Análise de causas e plano de ação já prontos para revisar",
                    "A investigação e o plano de ação eram montados à mão depois do registro.",
                    "A IA sugere a análise preliminar de causas e de 3 a 5 ações com responsável, prazo e a base de cada uma (PGR da obra, requisito legal cadastrado ou hierarquia de prevenção da NR-01). Ação sem base cadastrada aparece marcada para validação."),
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Tema de DDS obrigatório para o dia seguinte",
                    "Não havia ligação entre a ocorrência e o DDS da obra.",
                    "Toda ocorrência registrada por relato gera um tema e um roteiro de DDS para o próximo dia útil da obra. No DDS daquele dia o tema já vem fixo, e ao encerrar o DDS a ação do plano é concluída sozinha."),
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Reunião de análise no Teams em todo acidente",
                    "A reunião de análise do acidente era marcada por fora do sistema.",
                    "Em todo acidente e doença ocupacional, o sistema marca a reunião de análise no Teams no próximo dia útil, no primeiro horário livre da sua agenda, com o Engenheiro de Segurança, o Gestor de Obra e o Gestor QSMS. O link fica na tela da ocorrência."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Aviso de prazo da ação vai para o responsável",
                    "O alerta de ação de plano atrasada ia para um responsável fixo do módulo.",
                    "O aviso de prazo das ações de plano (ocorrências e não conformidades) vai para o responsável da própria ação. Ação sem responsável continua avisando o responsável do módulo."),
            }),
        new(
            Versao: "5.56.0",
            Titulo: "Requisitos Legais: texto oficial das NRs pronto para validar",
            DataPublicacao: new DateTime(2026, 10, 9, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "59 requisitos das NRs já carregados para revisão",
                    "O cadastro de requisitos legais começava vazio e cada item era digitado à mão.",
                    "Os principais itens das NR-01, 06, 07, 10, 11, 12, 18, 33 e 35 para canteiro de obras já estão cadastrados com o texto oficial do gov.br e o link do PDF. Eles entram como \"Em revisão\" e já vêm ligados aos perigos do PGR correspondentes (ex.: NR-35 ao trabalho em altura)."),
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Validar e ativar requisito legal",
                    "Não havia como registrar que o QSMS conferiu o requisito.",
                    "Em Gestão SST › Requisitos Legais, abra o requisito, confira o texto oficial e os perigos ligados e clique em \"Validar e ativar\". Fica registrado quem validou e quando, e só então o requisito passa a ser usado no plano de ação sugerido pela IA nas ocorrências."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Filtro por status e edição do texto do requisito",
                    "A lista mostrava todos os requisitos juntos e o texto não aparecia na tela.",
                    "A lista abre filtrada no que falta validar, com filtros por status. Ao abrir um requisito você vê o texto completo e pode ajustá-lo em \"Editar texto\"."),
            }),
        new(
            Versao: "5.57.0",
            Titulo: "GHE do PGR e exames por função do PCMSO",
            DataPublicacao: new DateTime(2026, 10, 9, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Aba GHE no PGR da obra",
                    "Os grupos homogêneos de exposição só existiam no PDF do PGR.",
                    "Em Gestão SST › PGR, a nova aba \"GHE\" mostra cada grupo com as funções expostas, o ambiente e os riscos do mais grave ao mais leve, com EPI e EPC. Clique no GHE para abrir os riscos."),
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Exames por função no PCMSO",
                    "O quadro de exames do PCMSO só podia ser consultado no PDF.",
                    "No PCMSO da obra, a nova aba \"Exames por função\" mostra cada função com os exames e a periodicidade do periódico. Clique na função para ver em quais ASOs cada exame é pedido."),
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "GHE e exames no perfil do trabalhador",
                    "Era preciso vincular os riscos de cada trabalhador à mão.",
                    "O perfil do trabalhador mostra o GHE e os exames previstos pela função dele na obra, sem vínculo manual: o GHE na aba \"Riscos & OS\" e os exames na aba \"Geral & ASO\"."),
            }),
        new(
            Versao: "5.58.0",
            Titulo: "Alerta de exames do PCMSO pela função",
            DataPublicacao: new DateTime(2026, 10, 10, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Campo \"Exame do PCMSO\" no exame complementar",
                    "O exame complementar era registrado só com a categoria (ex.: Laboratoriais), sem dizer qual exame foi feito.",
                    "Ao registrar um exame complementar, escolha o exame na lista do PCMSO da função do funcionário. O tipo é preenchido e a validade é sugerida pela periodicidade; os dois continuam editáveis."),
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Alerta de exames da função",
                    "Não havia aviso de exame periódico vencendo pelo PCMSO.",
                    "A tela de Alertas mostra, por trabalhador, os exames do PCMSO da função que estão vencidos, vencendo ou nunca registrados. Para receber no Teams, escolha o responsável do módulo \"Exames da função (PCMSO)\" em Configurações."),
            }),
        new(
            Versao: "5.59.0",
            Titulo: "PGR e PCMSO: nova revisão e leitura com IA",
            DataPublicacao: new DateTime(2026, 10, 10, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Nova revisão guarda o PDF anterior",
                    "Substituir o PDF do PGR ou do PCMSO apagava o arquivo anterior, sem histórico.",
                    "O botão \"Substituir documento\" virou \"Nova revisão\": você informa data e motivo, e o PDF anterior fica guardado. A aba \"Revisões\" (agora também no PCMSO) mostra quem registrou cada revisão e abre o PDF de cada uma."),
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Ler PGR e PCMSO com IA",
                    "A estrutura de SST da obra (GHE, funções, riscos e exames) era digitada à mão a partir do PDF.",
                    "Com o PDF anexado, clique em \"Ler com IA\". A leitura roda em segundo plano e avisa no sininho quando termina. Na tela de revisão você confere o que foi lido, as divergências encontradas e o que muda em relação à estrutura atual, escolhe a função do sistema para cada função do documento e só então clica em \"Cadastrar estrutura\"."),
            }),
        new(
            Versao: "5.60.0",
            Titulo: "Assinatura facial sem travar o botão Capturar",
            DataPublicacao: new DateTime(2026, 10, 11, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Correcao,
                    "Botão Capturar sempre disponível na câmera facial",
                    "Com pouca luz, câmera de baixa resolução ou rosto fora do centro, o quadrado não ficava verde e o botão Capturar continuava bloqueado, impedindo a assinatura.",
                    "O quadrado e a mensagem continuam orientando (aproximar, centralizar, melhorar a luz), mas o botão Capturar fica sempre liberado. Se a foto não servir, o reconhecimento facial recusa e informa o motivo para tentar de novo."),
                new NovidadeSeedItem(CategoriaNovidade.Correcao,
                    "Reconhecimento facial de quem muda de obra",
                    "Quando o funcionário era transferido de obra (pela edição do cadastro ou pelo G-RH), o rosto dele continuava cadastrado só na obra antiga e a assinatura facial respondia \"Rosto não reconhecido\" na obra nova.",
                    "Na troca de obra, o cadastro facial agora é levado para a obra nova com a mesma foto já aprovada, sem nova captura. Para quem foi transferido antes desta versão, use \"Refazer cadastro facial\" no perfil do funcionário."),
                new NovidadeSeedItem(CategoriaNovidade.Correcao,
                    "Documentos assinados passam a ser finalizados",
                    "Nenhum documento era fechado na prática: continuava aceitando assinaturas para sempre, e o comprovante e o código de verificação eram refeitos a cada exportação.",
                    "A inspeção é finalizada assim que é assinada, o DDS ao ser encerrado e o certificado de treinamento ao encerrar a turma. Nos demais documentos (entrega e devolução de EPI, uniforme, APR, PT, termo) aparece o botão \"Finalizar documento\" na tela de assinatura. Ao finalizar, o comprovante é gerado com todas as assinaturas, com o código de verificação do arquivo, e o QR de validação já impresso continua valendo. Quem assinou e depois foi desligado continua no comprovante."),
                new NovidadeSeedItem(CategoriaNovidade.Correcao,
                    "Leitura de digital protegida contra falsificação",
                    "O resultado da leitura de digital (quem foi reconhecido e com que nota) passava pelo navegador sem proteção e podia ser alterado antes de chegar ao servidor.",
                    "Cada leitura agora é assinada pelo próprio Agente Biométrico do computador da obra, com uma chave que nunca sai daquele computador, e vale uma única vez. O servidor confere essa assinatura antes de aceitar. É preciso atualizar o Agente Biométrico em cada computador com leitor; enquanto isso, os leitores ainda não atualizados continuam funcionando como antes."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Reconhecimento facial com modelo mais preciso",
                    "O reconhecimento usava o modelo mais antigo do Azure, e funcionários com cadastro válido ficavam abaixo da confiança exigida e precisavam tentar várias vezes.",
                    "Os cadastros faciais passam para o modelo mais recente do Azure automaticamente, de madrugada, usando as fotos de cadastro já aprovadas — ninguém precisa ser fotografado de novo. Se a foto de algum funcionário não for aceita pelo modelo novo, o cadastro dele fica liberado para ser refeito."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Captura automática desligada por padrão e só no treinamento e no DDS",
                    "A foto podia ser tirada sozinha em qualquer tela de assinatura facial.",
                    "A chave \"Captura automática\" aparece apenas na confirmação de presença do treinamento e do DDS e começa desligada toda vez que a câmera abre. Nas demais telas (entrega de EPI, quiosque e cadastro facial) a foto é tirada só pelo botão Capturar. A fila facial do DDS continua funcionando como antes."),
            }),
        new(
            Versao: "5.61.0",
            Titulo: "Assinaturas mais confiáveis sem internet e mensagens mais claras",
            DataPublicacao: new DateTime(2026, 10, 11, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Correcao,
                    "Fila sem internet não perde mais a foto da assinatura",
                    "Quando o envio de uma assinatura feita sem internet falhava algumas vezes (login expirado, reconhecimento facial ocupado ou recusa), a ação era descartada e a foto se perdia.",
                    "Login expirado e falhas temporárias ficam na fila e são reenviados sozinhos. Uma recusa (ex.: rosto não reconhecido) aparece no aviso de sincronização com a mensagem do motivo e os botões \"Tentar de novo\" e \"Descartar\"."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Hora em que a foto foi tirada",
                    "A assinatura feita sem internet ficava registrada só com a hora em que chegou ao servidor, que podia ser horas depois.",
                    "O registro guarda também a hora em que a foto foi tirada no aparelho."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Mensagens do reconhecimento facial",
                    "As recusas não diziam o que fazer, e falhas do serviço apareciam como códigos técnicos (ex.: \"TooManyRequests\").",
                    "Cada mensagem diz o que fazer a seguir, incluindo usar a digital, e serviço ocupado ou fora do ar aparece com uma mensagem clara."),
                new NovidadeSeedItem(CategoriaNovidade.Correcao,
                    "Documento \"adulterado\" por engano",
                    "Quando quem assinou era desligado ou mudava de obra, a verificação de integridade acusava o documento como adulterado, e a pessoa sumia da página pública de validação.",
                    "Quem assinou continua contando como signatário mesmo depois de desligado ou transferido."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Confiança de cada assinatura registrada",
                    "Só as recusas do reconhecimento ficavam registradas, sem saber com que margem as assinaturas aceitas passaram.",
                    "Cada assinatura guarda a confiança da identificação (facial) ou a nota da leitura (digital)."),
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Falhas do reconhecimento facial e alerta para refazer o cadastro",
                    "Para ver quem estava falhando no reconhecimento facial, e com que confiança, era preciso consultar o banco de dados.",
                    "Na página Pessoas, o botão \"Ver falhas do reconhecimento facial\" mostra cada falha com data, obra, funcionário, motivo e confiança, com filtro e exportação para planilha. Funcionário com 3 ou mais falhas em 30 dias gera o alerta \"Cadastro facial para refazer\" (módulo Cadastro facial, em Alertas)."),
                new NovidadeSeedItem(CategoriaNovidade.Correcao,
                    "Registro assinado não pode mais ser alterado",
                    "Uma entrega de EPI já assinada ainda podia ser editada ou excluída, e a assinatura passava a valer para um conteúdo diferente.",
                    "Entrega e devolução de EPI, entrega de uniforme e inspeção travam assim que são assinadas; APR, PT, DDS e certificado de treinamento travam quando o documento é finalizado. Para corrigir, registre um novo."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Consentimento de biometria com revogação (LGPD)",
                    "O consentimento era só uma data, sem a versão do termo, e não havia como o trabalhador retirá-lo.",
                    "O aceite guarda a versão do termo e, na aba Assinatura do funcionário, o botão \"Revogar consentimento\" desativa a digital e o facial dele (com o motivo registrado). O consentimento também passa a ser conferido na hora de assinar pelo facial."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Proteção das fotos biométricas (LGPD)",
                    "Fotos de rosto e de digital ficavam sem criptografia no banco, e o cadastro facial de quem era desligado continuava ativo.",
                    "As fotos passam a ser guardadas criptografadas, inclusive as antigas. Funcionário desligado ou excluído tem o cadastro facial removido e as digitais e fotos de cadastro arquivadas. Cada assinatura também registra o usuário que conduziu a assinatura."),
            }),
        new(
            Versao: "5.62.0",
            Titulo: "ASOs: situação de hoje separada do parecer do médico",
            DataPublicacao: new DateTime(2026, 10, 13, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Coluna \"Situação hoje\" na lista de ASOs",
                    "A linha mostrava \"Vencido\" na validade e \"Apto\" no resultado lado a lado, e parecia que o trabalhador estava liberado.",
                    "A nova coluna \"Situação hoje\" diz se o trabalhador pode trabalhar: Vencido, Não liberado, Aguardando parecer, Vence em X dias, Liberado com restrição ou Liberado. A coluna \"Resultado\" passou a se chamar \"Parecer do médico\" e, quando o exame venceu, aparece apagada com a data do exame."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "ASOs repetidos do G-RH numa linha só",
                    "Quando o G-RH tinha o mesmo ASO em vários documentos, a lista mostrava uma linha igual para cada um.",
                    "O mesmo exame (mesmo funcionário, tipo, data e validade) aparece numa linha só, com a indicação de quantos documentos iguais existem. Nenhum registro é apagado."),
            }),
        new(
            Versao: "5.63.0",
            Titulo: "ASO dentro da validade aparece como Apto",
            DataPublicacao: new DateTime(2026, 10, 13, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Correcao,
                    "ASO do G-RH sem aptidão não fica mais \"Pendente\"",
                    "ASOs vindos do G-RH sem o campo de aptidão apareciam como \"Pendente\" ou \"Aguardando parecer\", mesmo dentro da validade.",
                    "Na lista de ASOs, esses exames aparecem como \"Apto\", e a situação de hoje mostra \"Liberado\" enquanto o ASO estiver válido. O cadastro manual de ASO também começa com o resultado \"Apto\"."),
            }),
        new(
            Versao: "5.64.0",
            Titulo: "Motivo do bloqueio por ASO no Início",
            DataPublicacao: new DateTime(2026, 10, 16, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Por que o funcionário está sem ASO válido",
                    "O card \"Podem trabalhar hoje\" mostrava só o total \"sem ASO válido\", sem dizer o que faltava.",
                    "Agora o card separa em: ASO sem aptidão no G-RH, ASO vencido, inaptos e sem ASO. Cada funcionário entra em um só motivo."),
            }),
        new(
            Versao: "5.65.0",
            Titulo: "PGR e PCMSO preenchidos pela IA",
            DataPublicacao: new DateTime(2026, 10, 16, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Envie o PDF e a IA preenche o cadastro",
                    "Para cadastrar um PGR ou PCMSO era preciso digitar nome, datas e responsáveis à mão e só depois anexar o PDF.",
                    "Agora o primeiro passo é enviar o PDF: a IA lê a capa e preenche obra, nome, datas, revisão e responsável (no PCMSO, médico e CRM). Confira os campos marcados e clique em Adicionar — o PDF já fica salvo e a leitura completa começa sozinha."),
            }),
        new(
            Versao: "5.66.0",
            Titulo: "Painéis dos módulos com o mesmo visual da tela Início",
            DataPublicacao: new DateTime(2026, 10, 16, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Indicadores numa faixa única",
                    "Nos painéis de APR, PT, Inspeções, Ocorrências, Não conformidades, Riscos, PGR, Pessoas, Alertas e Identificação, cada indicador era um card separado com borda vinho.",
                    "Os indicadores agora ficam juntos numa faixa única, igual à tela Início. Nenhum número ou gráfico mudou."),
            }),
        new(
            Versao: "5.67.0",
            Titulo: "ASOs do G-RH com a classificação certa",
            DataPublicacao: new DateTime(2026, 10, 19, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Correcao,
                    "Admissional, periódico e demissional vindos do G-RH",
                    "Todo ASO importado do G-RH aparecia como Periódico, mesmo quando era admissional ou demissional.",
                    "O SST agora usa a classificação do exame cadastrada no G-RH. ASOs antigos sem classificação continuam como estavam."),
                new NovidadeSeedItem(CategoriaNovidade.Correcao,
                    "Funcionário apto não aparece mais como \"Pendente\"",
                    "Exames complementares (como a Audiometria Tonal) cadastrados no G-RH junto com o ASO entravam no SST como um segundo ASO sem resultado, e o funcionário aparecia como \"Pendente\" mesmo estando apto.",
                    "Esses exames não contam mais como ASO. A lista de Pessoas e os painéis passam a mostrar o resultado do ASO de verdade."),
            }),
        new(
            Versao: "5.68.0",
            Titulo: "Novo modelo de certificado por NR",
            DataPublicacao: new DateTime(2026, 10, 19, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Certificado de treinamento com novo visual",
                    "O certificado tinha cabeçalho de documento e a norma num selo azul no canto.",
                    "Agora tem moldura AAHBRANT, o nome do colaborador e a NR em destaque (número e nome da norma) e, no verso, o conteúdo programático com carga horária, data e local."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Conteúdo programático padrão para cada NR",
                    "Curso sem conteúdo programático cadastrado gerava certificado sem verso.",
                    "Ao digitar a NR no cadastro do curso (NR-05, 06, 10, 12, 18, 33 e 35), o sistema preenche o conteúdo, a carga horária e a validade da norma. Cursos já cadastrados sem conteúdo usam o padrão da NR no certificado."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Turma já vem preenchida com o padrão da NR",
                    "Na nova turma era preciso digitar data, carga horária e instrutor, e qualquer perfil podia mudar esses dados.",
                    "Ao escolher o curso, a turma já vem com a data do dia, carga horária mínima, validade, conteúdo e local. Só o Técnico de Segurança altera, e a carga horária nunca fica abaixo do mínimo da NR."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Fila contínua de presença na turma",
                    "Na turma era preciso clicar a cada participante para ler a digital.",
                    "Agora tem Abrir fila (digital) e Abrir fila facial, igual ao DDS: cada participante registra a presença um após o outro, sozinho."),
                new NovidadeSeedItem(CategoriaNovidade.Correcao,
                    "Número de certificado próprio para cada participante",
                    "Todos os participantes da turma recebiam o mesmo número de certificado.",
                    "Cada certificado tem número único, com a NR no prefixo (ex.: AAH-NR35-2026-0001), e mostra o hash de cada assinatura."),
            }),
        new(
            Versao: "5.69.0",
            Titulo: "DDS com próprios e terceirizados na mesma semana",
            DataPublicacao: new DateTime(2026, 10, 20, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Nova opção \"Empregados Próprios e Terceirizados\" no DDS semanal",
                    "Ao abrir a semana de DDS era preciso escolher entre empregados próprios ou terceirizados.",
                    "Agora dá para escolher os dois ao mesmo tempo no campo Tipo. Basta informar a empresa terceirizada na abertura e o responsável dela no encerramento."),
            }),
        new(
            Versao: "5.70.0",
            Titulo: "Contrato de empresa terceirizada cadastrado pelo técnico",
            DataPublicacao: new DateTime(2026, 10, 21, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Novo contrato na ficha da empresa",
                    "O contrato da empresa terceirizada só chegava pelo G-Juri. Sem contrato, não havia vagas e ninguém conseguia cadastrar as pessoas da empresa.",
                    "Na ficha da empresa, o botão Novo contrato abre o cadastro com obra, número, vigência e vagas por função. Depois é só cadastrar as pessoas em cada vaga."),
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Editar e encerrar o contrato",
                    "Não havia como corrigir vigência, ajustar vagas ou encerrar um contrato pelo SST.",
                    "O contrato cadastrado no SST pode ser editado e encerrado na tela do contrato. Encerrar não desliga ninguém: o sistema avisa quantas pessoas continuam ativas. Contratos vindos do G-Juri continuam só para consulta."),
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Cadastro pelo contrato em PDF, lido pela IA",
                    "Cadastrar uma terceirizada exigia digitar empresa, contrato, vagas e cada pessoa à mão.",
                    "Em Terceirizado > Empresas, o botão Cadastrar pelo contrato (PDF) lê o contrato com IA e preenche empresa, contrato, vagas e as pessoas listadas. O técnico confere, completa o que faltar e cadastra tudo de uma vez. Contrato digitalizado (sem texto) continua sendo preenchido à mão."),
            }),
        new(
            Versao: "5.71.0",
            Titulo: "Avaliação dos riscos e medidas de prevenção por fase no PGR",
            DataPublicacao: new DateTime(2026, 10, 20, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Medidas de prevenção separadas em antes, durante e após o trabalho",
                    "Os controles de cada risco do PGR ficavam num texto corrido, sem dizer em que momento do trabalho cada um se aplica.",
                    "Em PGR › Inventário de riscos, clique no risco e em \"Separar em antes / durante / após\". O que já estava escrito no PGR entra validado; o que a IA acrescentar aparece em amarelo como sugestão, para a SST aceitar, editar ou descartar. O texto original do PGR continua guardado."),
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Confirmação da avaliação do risco",
                    "Não havia registro de quem conferiu a probabilidade e a severidade de um risco.",
                    "Riscos lançados à mão ganham o botão \"Confirmar avaliação\", que registra quem confirmou e quando. Riscos vindos da leitura do PGR já entram como avaliados. Se a probabilidade, a severidade ou a consequência mudarem, a confirmação é apagada."),
            }),
        new(
            Versao: "5.72.0",
            Titulo: "Procedimentos, políticas e detalhes da atividade para a Ordem de Serviço",
            DataPublicacao: new DateTime(2026, 10, 20, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Procedimentos, instruções de trabalho e políticas em Documentos & Procedimentos",
                    "A tela só guardava materiais de apoio, sem código, revisão ou situação.",
                    "Ao enviar um documento, escolha o tipo (procedimento, instrução de trabalho, política ou material de apoio) e informe o código SGI, a revisão e a situação. Só documentos vigentes vão para a Ordem de Serviço, e a política marcada com \"Incluir em todas as Ordens de Serviço\" entra em todas. Os materiais de apoio que já existiam continuam iguais."),
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Detalhes da atividade para a Ordem de Serviço",
                    "Não havia onde registrar as condições, ferramentas, EPCs, procedimentos e situações de parada de cada atividade.",
                    "Em PGR › Inventário de riscos, clique em \"Detalhes para a OS\" na atividade. As condições já vêm do GHE do PGR e os treinamentos da Matriz de Treinamento. Você vincula EPCs e procedimentos vigentes e registra quando interromper o trabalho, o que não fazer sem autorização e as liberações exigidas. A IA pode sugerir esses itens, que aparecem em amarelo até a SST aceitar, editar ou descartar."),
            }),
        new(
            Versao: "5.73.0",
            Titulo: "Ordem de Serviço no perfil do trabalhador",
            DataPublicacao: new DateTime(2026, 10, 20, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Aba Ordem de Serviço no perfil do trabalhador",
                    "O sistema não montava a Ordem de Serviço de SST exigida pela NR-01.",
                    "No perfil do trabalhador, a aba \"Ordem de Serviço\" monta a OS da obra dele com as atividades da função conforme o PGR, os riscos e as medidas validadas, os EPIs, os treinamentos, o ASO e as políticas. Clique em \"Ver prévia\" para ler a OS completa."),
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Pendências que impedem a emissão",
                    "Não havia como saber o que faltava para orientar o trabalhador por escrito.",
                    "Enquanto faltar algo (risco sem avaliação, sugestão da IA sem validação, procedimento não vinculado, treinamento vencido ou ASO sem aptidão), a OS fica como minuta e um pop-up explica cada pendência, por que ela bloqueia, quem resolve e onde corrigir."),
            }),
        new(
            Versao: "5.74.0",
            Titulo: "Gerar o PGR pela EAP da obra",
            DataPublicacao: new DateTime(2026, 10, 21, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "PGR montado a partir da EAP",
                    "O PGR só entrava no sistema pelo PDF da consultoria.",
                    "Em Gestão SST › PGR, clique em \"Gerar pela EAP\" e envie a EAP da obra (Excel, XML do MS Project ou PDF). A IA lê as etapas, agrupa as atividades em GHE com as funções do cadastro, escreve a descrição das atividades de cada função e monta o inventário de riscos com as medidas antes, durante e após o trabalho. Você confere e ajusta em 5 passos."),
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Aprovação do Engenheiro de Segurança",
                    "Não havia uma etapa formal de aprovação do PGR dentro do sistema.",
                    "Tudo o que a IA gera fica como sugestão até o Engenheiro de Segurança aprovar ou devolver para ajustes. Na aprovação, o PGR passa a vigente, com os riscos avaliados e as medidas validadas, e começa a alimentar a Ordem de Serviço. O PGR pelo PDF da consultoria continua funcionando igual."),
            }),
        new(
            Versao: "5.75.0",
            Titulo: "Logo da AAHBRANT no topo do sistema",
            DataPublicacao: new DateTime(2026, 10, 21, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Cabeçalho com a marca AAHBRANT",
                    "O topo mostrava só o ícone do colete e o nome \"SST\", sem a logo da empresa.",
                    "Agora o canto esquerdo mostra a logo oficial da AAHBRANT e o nome G-SST, no mesmo padrão do G-QUALI. Clique na marca para voltar ao Início."),
            }),
        new(
            Versao: "5.76.0",
            Titulo: "Cursos obrigatórios por função saem do PGR",
            DataPublicacao: new DateTime(2026, 10, 21, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Cursos obrigatórios por obra, a partir do PGR",
                    "Os cursos obrigatórios eram marcados à mão, função por função, e valiam igual para todas as obras.",
                    "Em Treinamentos › Cursos obrigatórios por obra, o sistema lê os riscos e atividades do PGR e sugere os cursos pelas NRs, com o motivo de cada um. O Engenheiro de Segurança aprova ou recusa com justificativa. Só o aprovado conta na Aptidão por treinamento do Início."),
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Regras por NR editáveis pelo QSMS",
                    "Não havia como dizer ao sistema quando uma NR passa a ser obrigatória.",
                    "Em Treinamentos › Regras por NR fica a tabela: NR-06 e NR-18 para todas as funções e, para as demais, as palavras do PGR que tornam o curso obrigatório (altura → NR-35, choque elétrico → NR-10 e outras)."),
            }),
        new(
            Versao: "5.77.0",
            Titulo: "Escopo do PCMSO para o médico, a partir do PGR",
            DataPublicacao: new DateTime(2026, 10, 21, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Escopo para o médico elaborar o PCMSO",
                    "Para o médico começar o PCMSO era preciso juntar à mão as funções, os GHE e os riscos do PGR da obra.",
                    "Em Saúde Ocupacional › Escopo para o médico, escolha a obra: o sistema monta o documento com a identificação da obra, as funções por GHE, o inventário de riscos e as atividades críticas. Dá para visualizar, baixar o PDF ou enviar ao médico por e-mail. Exames, periodicidade e critérios de aptidão ficam com o médico."),
            }),
        new(
            Versao: "5.78.0",
            Titulo: "Relatar por voz com o ditado do próprio aparelho",
            DataPublicacao: new DateTime(2026, 10, 22, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Ditado por voz direto no navegador",
                    "No Suporte IA e nas Ocorrências, a fala era gravada e enviada ao servidor para virar texto.",
                    "Agora o próprio Teams/navegador transforma a fala em texto enquanto você fala; o áudio não sai do aparelho. A IA continua preenchendo o formulário a partir do texto. Se o seu aparelho não tiver ditado, escreva o relato."),
            }),
        new(
            Versao: "5.79.0",
            Titulo: "Câmera do reconhecimento facial mais simples",
            DataPublicacao: new DateTime(2026, 10, 23, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Clique e capture, sem posicionamento",
                    "A câmera do facial mostrava círculo, quadrado verde e avisos de luz e posição, capturava sozinha e tinha uma fila facial no DDS e no Treinamento.",
                    "Agora a câmera abre, você clica em Capturar e pronto. A fila facial saiu: cada funcionário confirma a presença pelo próprio botão. O sistema continua conferindo o rosto depois da foto; se não servir, é só tirar outra. A fila da digital continua igual."),
            }),
        new(
            Versao: "5.80.0",
            Titulo: "Fotos também em incidentes e quase-acidentes",
            DataPublicacao: new DateTime(2026, 10, 23, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Fotos do local em todas as ocorrências",
                    "Só o acidente tinha espaço para fotos do local.",
                    "Agora incidentes e quase-acidentes também aceitam até três fotos do local, com data e localização. Nesses dois tipos as fotos são opcionais e não travam o encerramento. No acidente continuam as três fotos obrigatórias."),
            }),
        new(
            Versao: "5.81.0",
            Titulo: "Relato por voz não para mais sozinho",
            DataPublicacao: new DateTime(2026, 10, 23, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Correcao,
                    "Ditado continua até você clicar em parar",
                    "No Relatar por voz, uma pausa na fala fazia o ditado se desligar sozinho.",
                    "Agora o ditado segue ouvindo mesmo com pausas e só termina quando você clica em parar."),
            }),
        new(
            Versao: "5.82.0",
            Titulo: "Relato por voz volta a gravar o áudio",
            DataPublicacao: new DateTime(2026, 10, 23, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Transcrição mais precisa",
                    "O ditado feito pelo próprio navegador errava muitas palavras.",
                    "O Relatar por voz voltou a gravar o áudio e transcrever no servidor, que entende melhor a fala. Grave, clique em parar e a IA preenche o formulário."),
            }),
        new(
            Versao: "5.83.0",
            Titulo: "Leitura do contrato de terceirizada pela IA voltou",
            DataPublicacao: new DateTime(2026, 10, 23, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Correcao,
                    "Cadastro pelo contrato preenche de novo",
                    "Ao enviar o PDF do contrato no Terceirizado, aparecia \"A IA não conseguiu analisar o relato agora\" e nada era preenchido.",
                    "Agora a IA volta a ler o contrato e preencher empresa, vigência, efetivo e pessoas. Confira os campos antes de cadastrar."),
            }),
        new(
            Versao: "5.84.0",
            Titulo: "Importar a pasta inteira da terceirizada",
            DataPublicacao: new DateTime(2026, 10, 23, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Uma pasta, tudo cadastrado",
                    "Cada documento da terceirizada (contrato, PGR, ASO, certificados) era cadastrado um por um.",
                    "Em Terceirizado > Empresas, clique em Importar pasta e arraste a pasta da empresa, mesmo misturada. A IA separa o contrato, os documentos da empresa e o ASO e os certificados de cada funcionário. Você confere tudo e clica em Cadastrar tudo. O ASO agora também guarda o PDF."),
            }),
        new(
            Versao: "5.85.0",
            Titulo: "Reunião de análise em toda ocorrência e relatório em PDF",
            DataPublicacao: new DateTime(2026, 10, 23, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Reunião de análise na tela da ocorrência",
                    "A reunião de análise só aparecia no relato com IA de acidente e doença ocupacional. Num quase acidente, por exemplo, não havia onde marcar.",
                    "Toda ocorrência agora tem o cartão Reunião de análise. Agende pelo Teams, remarque se precisar e, depois, registre que aconteceu com os presentes e a ata. A investigação só pode ser finalizada com a reunião realizada."),
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "A investigação vira documento",
                    "A investigação de acidentes, incidentes e quase acidentes ficava só na tela, sem um documento para imprimir ou arquivar.",
                    "Abra a ocorrência e clique em Visualizar relatório ou Baixar PDF. Sai tudo num documento só: identificação, descrição, consequências, causas, plano de ação, reunião de análise com a ata, fotos e espaço para as assinaturas do técnico e do engenheiro."),
            }),
        new(
            Versao: "5.86.0",
            Titulo: "Plano de ação da ocorrência: concluir com confirmação e reabrir",
            DataPublicacao: new DateTime(2026, 10, 23, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Nada é concluído sem querer",
                    "O botão Validar das ações do plano concluía a ação com um clique, sem perguntar, e não havia como desfazer.",
                    "Agora cada ação manual tem Marcar como concluída, que pede para descrever o que foi feito e registra quem concluiu. Ações concluídas por engano podem ser reabertas com o botão Reabrir. A coluna Como se resolve mostra as ações que o sistema conclui sozinho, como o DDS do tema e a reunião de análise."),
            }),
        new(
            Versao: "5.87.0",
            Titulo: "Ações do plano que se resolvem sozinhas",
            DataPublicacao: new DateTime(2026, 10, 23, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Treinamento, inspeção e EPI concluem a ação",
                    "Ações como \"reciclar NR-35 dos envolvidos\" dependiam de alguém lembrar de marcar como concluída.",
                    "Ao criar uma ação na ocorrência, escolha Como se resolve: Treinamento concluído (curso), Inspeção finalizada (tipo) ou Entrega de EPI assinada (EPI). A ação só se conclui quando aquele fato acontece — turma do curso com os envolvidos presentes, inspeção do tipo na obra ou entrega assinada por cada envolvido. Ações já criadas podem ser vinculadas pelo botão Alterar."),
            }),
        new(
            Versao: "5.88.0",
            Titulo: "Trocar a logo da obra pelo arquivo",
            DataPublicacao: new DateTime(2026, 10, 26, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Correcao,
                    "Logo da obra abre o seletor de arquivos",
                    "Ao clicar na logo na tela de Obras, o sistema abria a câmera e não deixava escolher um arquivo.",
                    "Agora o clique abre direto o seletor de arquivos (PNG ou JPEG), para enviar de novo a logo que aparece no cabeçalho dos documentos."),
            }),
        new(
            Versao: "5.89.0",
            Titulo: "Reunião de análise volta a ser criada no Teams",
            DataPublicacao: new DateTime(2026, 10, 26, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Correcao,
                    "Reunião de análise de acidente criada pela caixa do SST",
                    "Ao registrar um acidente ou quase acidente, a reunião de análise aparecia como \"Fora do Teams\" com erro de acesso negado.",
                    "Agora o convite sai da caixa do SST, com o link do Teams, e os participantes entram como convidados. Reuniões que falharam podem ser criadas de novo pelo botão Tentar de novo no Teams."),
            }),
        new(
            Versao: "5.90.0",
            Titulo: "ASO que some do G-RH sai do SST e o técnico é avisado",
            DataPublicacao: new DateTime(2026, 10, 26, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Correcao,
                    "ASO apagado no G-RH deixa de aparecer como pendente no SST",
                    "Quando um ASO era apagado ou trocado no G-RH, o registro antigo ficava parado no SST como \"Pendente\" e a pessoa aparecia bloqueada mesmo com outro ASO apto válido.",
                    "A sincronização com o G-RH agora desativa o ASO que não existe mais lá. Nada é apagado do banco, e se o documento voltar ao G-RH o ASO é reativado sozinho. Se o G-RH devolver lista vazia ou muitos ASOs sumirem de uma vez, nada é desativado."),
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Aviso ao Técnico de Segurança quando um ASO é desativado",
                    "Ninguém ficava sabendo que um ASO tinha saído do G-RH.",
                    "O Técnico de Segurança da obra recebe um e-mail e um aviso no sininho do Teams com a lista das pessoas, a data do exame e da validade, se estava apto e se a pessoa continua com outro ASO válido ou ficou bloqueada."),
            }),
        new(
            Versao: "5.91.0",
            Titulo: "ASO: o exame mais recente manda, em todas as telas",
            DataPublicacao: new DateTime(2026, 10, 26, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Correcao,
                    "ASO antigo não aparece mais como vencido",
                    "Na aba ASOs, o ASO antigo de quem já tinha um exame novo aparecia como \"Vencido · Refazer exame\", e cada tela escolhia o ASO \"mais recente\" de um jeito, então o mesmo funcionário podia aparecer bloqueado numa tela e liberado em outra.",
                    "Agora vale uma regra só: o ASO vigente é o do exame mais recente. Os anteriores aparecem como \"Superado\", em cinza, com a data do exame que os substituiu, e nunca como vencidos nem bloqueiam. A mesma regra vale no Início, nos indicadores e na lista de Pessoas, no perfil, na liberação para trabalho, na Ordem de Serviço, no QR e nos alertas."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "ASO sem parecer deixa de aparecer como Apto",
                    "Na aba ASOs, o exame sem parecer do médico era mostrado como Apto.",
                    "O exame mais recente sem parecer aparece como \"Sem parecer\" e não libera a pessoa até o resultado ser lançado no G-RH ou editado no ASO."),
            }),
        new(
            Versao: "5.92.0",
            Titulo: "Início: veja quem está bloqueado e por quê",
            DataPublicacao: new DateTime(2026, 10, 26, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Lista de bloqueados no card \"Podem trabalhar hoje\"",
                    "O card mostrava só o número de bloqueados, sem dizer quem eram nem o motivo.",
                    "Clique no card (ou em \"Ver quem está bloqueado\") para abrir a lista com o nome, a função e a obra de cada pessoa e o motivo do bloqueio: ASO vencido, inapto, sem parecer ou ausente, e treinamento vencido ou nunca feito. É possível filtrar por ASO ou treinamento e abrir o perfil da pessoa."),
            }),
        new(
            Versao: "5.93.0",
            Titulo: "Gerar PGR pela EAP: sem GHE, atividade ou risco repetido",
            DataPublicacao: new DateTime(2026, 10, 26, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Correcao,
                    "GHEs e atividades não se repetem mais",
                    "Ao gerar o PGR pela EAP, a mesma atividade podia aparecer em dois GHEs, e GHEs com o mesmo nome ficavam separados, gerando o mesmo risco mais de uma vez.",
                    "Cada atividade da EAP fica em um único GHE e GHEs com o mesmo nome são unidos. A tela de aprovação avisa quando sobrar atividade sem GHE, atividade em mais de um GHE ou GHE com nome ou número repetido, e não deixa aprovar até resolver."),
                new NovidadeSeedItem(CategoriaNovidade.Correcao,
                    "Refazer os riscos não duplica o que você já revisou",
                    "Ao refazer os riscos de uma atividade, a IA sugeria de novo os perigos que o engenheiro já tinha revisado, e eles apareciam duas vezes.",
                    "O risco já revisado é mantido e o mesmo perigo não é sugerido de novo, nem repetido dentro da própria sugestão."),
            }),
        new(
            Versao: "5.94.0",
            Titulo: "Gerar PGR pela EAP: revisão por perigo e menos riscos por atividade",
            DataPublicacao: new DateTime(2026, 10, 27, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Revise cada perigo uma vez só",
                    "No inventário de riscos do PGR gerado pela EAP, o mesmo perigo aparecia em dezenas de atividades e era preciso revisar um por um.",
                    "A tela do passo 4 agora mostra os perigos de cada GHE agrupados, com as atividades onde aparecem. Um clique aceita as medidas do perigo em todas elas, e as atividades com nível ou medidas diferentes ficam marcadas para edição. A visão \"Por atividade\" continua disponível."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Perigos padronizados e no máximo 5 por atividade",
                    "A IA escrevia o mesmo perigo de formas diferentes e listava até 10 perigos por atividade, o que inflava o inventário.",
                    "A IA passa a usar uma lista de perigos padrão e entrega no máximo 5 por atividade, os de maior nível de risco."),
            }),
        new(
            Versao: "5.95.0",
            Titulo: "Gerar PGR pela EAP: excluir rascunho",
            DataPublicacao: new DateTime(2026, 10, 27, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Exclua rascunhos de PGR que não serão usados",
                    "Os rascunhos do gerador de PGR pela EAP ficavam na lista para sempre, mesmo os testes e os que foram refeitos.",
                    "O Administrador agora vê o botão \"Excluir\" nas gerações que ainda estão em elaboração e nunca foram enviadas para aprovação. Antes de excluir, o sistema pede confirmação. Gerações enviadas, devolvidas ou aprovadas não podem ser excluídas."),
            }),
        new(
            Versao: "5.96.0",
            Titulo: "Gerar PGR pela EAP: nova geração vira revisão do PGR",
            DataPublicacao: new DateTime(2026, 10, 27, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "A nova geração entra como revisão do PGR vigente",
                    "Ao aprovar um PGR gerado pela EAP numa obra que já tinha PGR vigente, o sistema criava outro PGR e encerrava o anterior, sem histórico de revisões.",
                    "Agora a aprovação cria a próxima revisão no mesmo PGR. Um PDF anexado antes fica guardado na revisão anterior, e as ações do plano de ação que já existiam são mantidas. Obras sem PGR vigente continuam criando o PGR novo."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "A marca \"fora do padrão\" agora diz o motivo",
                    "No inventário por perigo, atividades com o mesmo nível de risco apareciam como \"fora do padrão\" sem explicação.",
                    "A marca passa a mostrar se o nível é diferente ou se há medidas a mais ou a menos que o padrão, e ao abrir a atividade aparece o que difere. Diferença só de redação, com os mesmos números, não conta."),
            }),
        new(
            Versao: "5.97.0",
            Titulo: "PGR: cronograma de treinamentos",
            DataPublicacao: new DateTime(2026, 10, 27, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "O PGR agora traz o cronograma de treinamentos",
                    "A supervisão apontou que o PGR não tinha um campo para as etapas de treinamento dos trabalhadores (NR-01, item 1.7).",
                    "O PDF do PGR ganhou a seção 7.1, \"Cronograma de treinamentos\", com os cursos obrigatórios de cada função, a carga horária mínima, a validade, o motivo tirado do PGR e a situação. Na tela de aprovação, depois de aprovar, aparece o mesmo cronograma, com o aviso de quantos cursos ainda estão a confirmar pelo engenheiro."),
            }),
        new(
            Versao: "5.98.0",
            Titulo: "Saúde Ocupacional: comparativo PGR × PCMSO e rascunho do PCMSO",
            DataPublicacao: new DateTime(2026, 10, 27, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Veja as funções do PGR e do PCMSO lado a lado",
                    "A supervisão apontou funções diferentes entre o PGR e o PCMSO, e não havia como ver isso no sistema.",
                    "A aba \"PGR × PCMSO\" em Saúde Ocupacional compara, por obra, as funções do PGR vigente com as funções que têm exames definidos no PCMSO e mostra quantos trabalhadores ativos há em cada uma. Aponta o que falta no PCMSO, o que falta no PGR e o que falta nos dois. Quando duas funções parecem a mesma, a correção é no cadastro de funções."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Crie o rascunho do PCMSO a partir do PGR",
                    "O PCMSO era sempre montado do zero, sem aproveitar as funções e os riscos do PGR.",
                    "O botão \"Criar rascunho do PCMSO\" cria o documento já com as funções e os riscos do PGR vigente. Exames, periodicidades e médico ficam em branco para o médico. O botão está na aba PGR × PCMSO, no escopo para o médico e na tela do PGR aprovado, e não cria se a obra já tiver PCMSO em vigor, em aprovação ou em rascunho."),
            }),
        new(
            Versao: "5.99.0",
            Titulo: "PGR: acompanhamento e aferição no plano de ação",
            DataPublicacao: new DateTime(2026, 10, 27, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Cada ação do plano diz como será acompanhada",
                    "A supervisão apontou que o plano de ação do PGR não indicava a forma de acompanhamento nem a aferição de resultados (NR-01, item 1.5.5.2).",
                    "No passo 4 de gerar o PGR pela EAP, cada ação do plano ganhou três campos: como acompanhar, periodicidade e como aferir o resultado. O botão \"Sugerir acompanhamento\" pede à IA uma sugestão só para as ações que ainda não têm, sem mexer no que você já preencheu. As sugestões ficam marcadas como \"Sugestão da IA, confira\" até alguém editar. O PDF do PGR traz a nova seção 7.2, \"Acompanhamento e aferição de resultados\"."),
            }),
        new(
            Versao: "5.100.0",
            Titulo: "PGR: assinatura eletrônica do técnico e do engenheiro",
            DataPublicacao: new DateTime(2026, 10, 27, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "O PGR agora é assinado no sistema",
                    "O PGR gerado pela EAP saía com as linhas de assinatura em branco, para assinar à mão depois de impresso.",
                    "No passo 4, o novo cartão \"Quem assina\" permite escolher o técnico de segurança da obra e o engenheiro de segurança, e digitar o registro profissional de cada um (ou marcar assinatura à mão). O técnico assina ao enviar para aprovação e o engenheiro ao aprovar, cada um com o próprio acesso ao sistema. Antes de aprovar, o engenheiro pode abrir a minuta em PDF, marcada como não assinada. O PDF final traz o carimbo de cada assinatura com nome, registro, data e hora, o QR e o código de verificação, e não muda mais depois de assinado. É assinatura por acesso autenticado ao sistema, não certificado digital ICP-Brasil."),
            }),
        new(
            Versao: "5.101.0",
            Titulo: "PGR: logomarca da obra em todas as páginas",
            DataPublicacao: new DateTime(2026, 10, 27, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Marca d'água com a logo da obra no PDF do PGR",
                    "O PDF do PGR mostrava a logo da obra só na capa, pequena, diferente dos outros documentos do sistema.",
                    "O PGR passa a ter a logomarca cadastrada na obra como marca d'água clara, centralizada, atrás do texto, na capa e em todas as páginas. Obra sem logo cadastrada sai sem marca d'água. O arquivo da logo no cadastro da obra não é alterado. Vale para os PGRs gerados daqui para frente; os já assinados não mudam."),
            }),
        new(
            Versao: "5.102.0",
            Titulo: "PGR: papel timbrado para logos largas",
            DataPublicacao: new DateTime(2026, 10, 27, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Logo larga e fina ganha papel timbrado no PGR",
                    "Com uma logo larga e fina, como a da AAHBRANT, a marca d'água ficava atrás das linhas de texto e atrapalhava a leitura.",
                    "Quando a logo cadastrada na obra é larga e baixa, o PGR usa um papel timbrado: capa com a logo no alto, \"PGR\" em traço leve e dados do documento em três colunas, barra vinho na lateral e logo no cabeçalho de todas as páginas. Nada fica atrás do texto. As demais logos continuam como marca d'água clara. Vale para os PGRs gerados daqui para frente."),
            }),
        new(
            Versao: "5.103.0",
            Titulo: "Treinamentos: o instrutor assina o certificado",
            DataPublicacao: new DateTime(2026, 10, 28, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Instrutor da turma com assinatura própria",
                    "O certificado saía assinado como \"instrutor\" por quem estivesse logado ao encerrar a turma, mesmo que o instrutor fosse outra pessoa, e o cargo impresso era sempre Técnico de Segurança.",
                    "Cada turma passa a ter um instrutor, escolhido entre os perfis de instrutor cadastrados pelo Administrador (formação, MTE ou CREA, número e UF). O instrutor encosta o dedo uma vez no leitor e assina todos os certificados da turma, mesmo que seja de outra obra e desde que esteja autorizado. O certificado mostra o nome, o cargo e o registro dele. A assinatura anterior continua no histórico."),
            }),
        new(
            Versao: "5.104.0",
            Titulo: "Treinamentos e entregas de EPI: sem data futura",
            DataPublicacao: new DateTime(2026, 10, 28, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "O sistema não aceita mais data futura em treinamento e entrega de EPI",
                    "Era possível lançar um certificado, uma turma ou uma entrega de EPI com data de amanhã, e o documento saía assinado hoje com a data errada.",
                    "A data de realização do treinamento (certificado, turma e alteração da data da turma) e a data de entrega de EPI não podem ser posteriores a hoje. O campo de data avisa na hora, em vermelho, e o sistema recusa o salvamento. Registros já existentes não mudam."),
            }),
        new(
            Versao: "5.105.0",
            Titulo: "Nova tela Início e botões em verde",
            DataPublicacao: new DateTime(2026, 10, 28, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Tela Início reorganizada e alinhada",
                    "Os cards tinham larguras e alturas diferentes e alguns sobravam sozinhos numa linha.",
                    "Todos os cards seguem a mesma grade, com a mesma altura em cada linha. O destaque \"Aptos para o campo\" vem primeiro, em verde. Os indicadores do dia agora são \"EPIs entregues hoje\" e \"DDS de hoje\"."),
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Dias sem acidente e pirâmide de segurança",
                    "O card de Ocorrências mostrava barras empilhadas por mês e uma lista dos últimos registros.",
                    "O card mostra os dias sem acidente da obra num calendário que vira a folha a cada dia, com comemoração quando a obra bate o recorde. As ocorrências aparecem na pirâmide de segurança; clique num nível para ver as ocorrências daquele tipo."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Agenda de renovações e itens clicáveis",
                    "Ao clicar em \"Próximos vencimentos\" ou \"Atividade recente\", abria-se a lista geral do módulo.",
                    "\"Próximos vencimentos\" virou \"Agenda de renovações\", separada por esta semana e próximas semanas. Nela e em \"Atividade recente\", cada item abre a própria página: a pessoa, o DDS, a inspeção ou a não conformidade."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Botões em verde em todo o sistema",
                    "Os botões principais eram vinho.",
                    "Todos os botões, incluindo o de Administração no menu lateral, usam o mesmo verde do botão \"Atalhos\". O ícone do Início virou uma casinha."),
            }),
        new(
            Versao: "5.106.0",
            Titulo: "Obra escolhida no topo vale para o sistema todo",
            DataPublicacao: new DateTime(2026, 10, 28, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Você sempre sabe em qual obra está",
                    "Cada tela tinha o próprio filtro de obra, que voltava para \"Todas as obras\" a cada troca de página.",
                    "O seletor \"Obra\" fica no topo, ao lado de \"Atalhos\", em todas as páginas. A obra escolhida vale para o Início e para os painéis de todos os módulos, aparece numa faixa verde no alto da página e fica lembrada no próximo acesso. Para voltar a ver tudo, use \"Ver todas as obras\"."),
            }),
        new(
            Versao: "5.106.1",
            Titulo: "Dias sem acidente: contagem começa em 28/10/2026",
            DataPublicacao: new DateTime(2026, 10, 28, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Contagem de dias sem acidente a partir de hoje",
                    "A contagem partia da data de início de cada obra e mostrava números como 737 dias.",
                    "A contagem de todas as obras começa em 28/10/2026. Um acidente registrado depois dessa data recomeça a contagem da obra a partir dele."),
            }),
        new(
            Versao: "5.107.0",
            Titulo: "Uniforme: entrega em carrinho com assinatura única",
            DataPublicacao: new DateTime(2026, 10, 28, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Carrinho de entrega de uniforme",
                    "A entrega de uniforme era uma peça por vez, com uma tela de assinatura para cada peça.",
                    "Em Operação › Uniforme › Entrega, clique em \"Nova entrega\", escolha o funcionário e adicione todas as peças da função dele ao carrinho. O tamanho vem do cadastro do funcionário. Peça sem tamanho cadastrado não entra no carrinho e mostra o atalho para cadastrar. Também é possível imprimir o canhoto de recibo antes de confirmar."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Uma assinatura por digital ou facial vale para todas as peças",
                    "Cada peça pedia uma assinatura própria do funcionário, e o quiosque era o único caminho.",
                    "Depois de confirmar o carrinho, o entregador assina uma vez e o funcionário assina com um toque no leitor de digital ou com uma foto (facial). Essa assinatura vale para todas as peças do carrinho. Na lista de entregas, o botão de assinatura de cada linha reabre a janela para assinar o que ficou pendente."),
            }),
        new(
            Versao: "5.107.1",
            Titulo: "Digital: cadastro pelo indicador esquerdo e direito",
            DataPublicacao: new DateTime(2026, 10, 29, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Indicador esquerdo à esquerda, indicador direito à direita",
                    "A ficha do funcionário pedia o polegar direito e o polegar esquerdo, com o direito aparecendo primeiro.",
                    "Na ficha do funcionário, o cartão Biometria digital agora pede o indicador esquerdo, na coluna da esquerda, e o indicador direito, na coluna da direita, na mesma posição das mãos. A janela de cadastro e o perfil também passaram a dizer \"indicador\"."),
            }),
        new(
            Versao: "5.108.0",
            Titulo: "PGR pela EAP: pré-visualização do rascunho e Administrativo padrão",
            DataPublicacao: new DateTime(2026, 10, 29, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Pré-visualizar o PGR antes de enviar para aprovação",
                    "A minuta do PGR só aparecia para o engenheiro, depois do envio para aprovação, e baixava um arquivo.",
                    "No gerador de PGR pela EAP, o botão \"Pré-visualizar PGR\" no topo salva o que está na tela e abre o PGR dentro do app, do jeito que vai sair, com a marca RASCUNHO. Na fila do engenheiro a marca é MINUTA."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Sugestão da IA que ninguém mexeu entra como padrão",
                    "Medida sugerida pela IA só entrava no PGR depois de aceita uma a uma, e a aprovação travava com \"medidas sem decisão\".",
                    "O que a IA sugeriu e ninguém descartou entra no PGR como padrão: na prévia, no PDF e na aprovação. O que foi editado sai editado, e o que foi descartado ou excluído não aparece."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Administrativo em toda obra e itens incluídos à mão",
                    "O passo \"Conferir a leitura\" só mostrava o que veio da EAP, sem a parte administrativa da obra.",
                    "Todo PGR novo já traz o item Administrativo / Canteiro, que vira o GHE Administrativo (dá para desmarcar). No mesmo passo, o botão \"Adicionar item\" inclui o que a EAP não trouxe."),
            }),
        new(
            Versao: "5.108.1",
            Titulo: "Assinatura facial de EPI e uniforme só com câmera ao vivo",
            DataPublicacao: new DateTime(2026, 10, 29, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Correcao,
                    "Foto da galeria não assina mais entrega de EPI e uniforme",
                    "Na entrega de EPI e de uniforme, a assinatura facial aceitava \"Anexar foto da galeria\", o que permitia assinar com uma foto guardada do funcionário.",
                    "A assinatura facial dessas entregas agora exige a câmera ao vivo, como já acontecia no cadastro facial, no quiosque, no DDS e nos treinamentos. O funcionário precisa estar na frente da câmera na hora da entrega."),
            }),
        new(
            Versao: "5.108.2",
            Titulo: "PGR pela EAP: item incluído à mão não some mais dos GHEs",
            DataPublicacao: new DateTime(2026, 10, 29, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Correcao,
                    "Item incluído à mão entra nos GHEs",
                    "Item incluído à mão como Pacote não ia para a IA, e item que a IA deixava de fora sumia dos GHEs sem aviso.",
                    "Todo item marcado vai para a IA. O que ela não agrupar aparece no GHE \"Itens a conferir\", que precisa de funções antes da aprovação. Item com nome administrativo (escritório, almoxarifado, apontamento) vai sempre para o GHE Administrativo."),
            }),
        new(
            Versao: "5.108.3",
            Titulo: "PGR: riscos classificados pela tabela de cores",
            DataPublicacao: new DateTime(2026, 10, 29, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Cor do grupo de risco no PGR",
                    "O PGR mostrava o tipo de risco só como texto cinza no canto da ficha.",
                    "Os riscos seguem a tabela de cores do mapa de riscos: físico verde, químico vermelho, biológico marrom, ergonômico e psicossocial amarelo, acidente azul. O PDF traz a tabela na seção da matriz, o resumo por grupo, selos em cada GHE e a cor em cada ficha. No passo Inventário de riscos do gerador, cada risco também aparece com a cor do grupo."),
            }),
        new(
            Versao: "5.109.0",
            Titulo: "PGR: CBO das funções pela tabela oficial",
            DataPublicacao: new DateTime(2026, 10, 29, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "CBO escolhido na tabela oficial da CBO",
                    "Função criada pelo PGR saía sem CBO, e o CBO das outras vinha do RH, às vezes com o nome junto ou fora da tabela.",
                    "No passo Funções e GHE do gerador, cada função tem o CBO da tabela oficial do Ministério do Trabalho: a IA sugere entre os códigos da tabela, e dá para buscar por código, nome ou sinônimo. Função sem CBO ou com código fora da tabela não pode ser enviada para aprovação. Na aprovação, o CBO vai para o cadastro de funções, e o RH não sobrescreve mais."),
            }),
        new(
            Versao: "5.109.1",
            Titulo: "PGR: um só ajudante, o Ajudante Geral",
            DataPublicacao: new DateTime(2026, 10, 29, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Ajudante Geral em todos os GHEs",
                    "Cada GHE ganhava um nome diferente para o ajudante: Ajudante/Servente, Servente, Ajudante de obras.",
                    "O ajudante genérico se chama sempre Ajudante Geral, em todos os GHEs, e só a descrição das atividades muda de um GHE para outro. Ajudantes de ofício, como Ajudante de Eletricista e Auxiliar de Topógrafo, continuam com o nome próprio."),
            }),
        new(
            Versao: "5.109.2",
            Titulo: "PGR: funções padronizadas e CBO pela atividade",
            DataPublicacao: new DateTime(2026, 10, 29, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "CBO conferido pela atividade de cada função",
                    "O CBO que vinha do cadastro ficava mesmo quando não combinava com o que a função faz, como o Apontador com o código de servente.",
                    "A IA revisa o CBO de todas as funções pela descrição das atividades, inclusive o do cadastro. Quando sugere outro código, a função aparece com o selo amarelo para conferir."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Nomes das funções padronizados",
                    "A mesma função aparecia com nomes diferentes nos GHEs (Greidista e Greidista / Nivelador), alguns em caixa alta, e o encarregado sem o serviço.",
                    "A mesma função tem o mesmo nome em todos os GHEs, os nomes saem com iniciais maiúsculas e o encarregado leva o nome do serviço do GHE, como Encarregado de Terraplenagem. A descrição do Ajudante Geral que não começa com \"Auxilia\" ou que fala em dirigir ou operar aparece nas pendências. No PDF, os expostos do Ajudante Geral somam quem está no cadastro como Ajudante/Servente ou Servente."),
            }),
        new(
            Versao: "5.109.3",
            Titulo: "PGR: um só encarregado, o Encarregado de Obras",
            DataPublicacao: new DateTime(2026, 10, 29, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Encarregado de Obras em todos os GHEs",
                    "Cada GHE ganhava um encarregado com nome diferente, como Encarregado de Serviços Preliminares e Demolições ou Encarregado de Pavimentação.",
                    "O encarregado se chama sempre Encarregado de Obras, com o mesmo CBO (7102-05) em todos os GHEs, e só a descrição muda, focada no serviço de cada GHE. Encarregado de área administrativa, como o de almoxarifado, continua separado."),
            }),
        new(
            Versao: "5.109.4",
            Titulo: "PGR: alerta do risco pelo nível da matriz",
            DataPublicacao: new DateTime(2026, 10, 30, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Correcao,
                    "Só o risco Crítico pisca no inventário",
                    "No passo Inventário de riscos, a tag P × S piscava em vermelho a partir de 20, mesmo quando a matriz classificava o risco como Alto.",
                    "A tag segue a matriz do PGR, a mesma do PDF, e mostra o nível junto, como \"P × S = 20 · Alto\". Só o Crítico fica vermelho e pisca; Alto aparece em laranja."),
            }),
        new(
            Versao: "5.109.5",
            Titulo: "PGR: ficha de risco mais fácil de ler",
            DataPublicacao: new DateTime(2026, 10, 30, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Ficha de risco do PDF reorganizada",
                    "Na ficha de risco do PDF, rótulos e textos ficavam soltos lado a lado, a avaliação vinha no fim e a fase da medida aparecia entre parênteses no fim da frase.",
                    "A ficha mostra o perigo, o GHE, o grupo e o nível no topo, logo seguidos da avaliação (severidade, probabilidade, nível e conduta). A identificação vem numa tabela de rótulo e conteúdo, e as medidas numa tabela com o tipo de medida, o que fazer e quando, na ordem da NR-01."),
            }),
        new(
            Versao: "5.109.6",
            Titulo: "PGR: emergência fica no PAE",
            DataPublicacao: new DateTime(2026, 10, 30, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Contatos e rotas de emergência saíram do PGR",
                    "O PGR trazia contatos de hospital, SAMU, bombeiros e polícia, rotas a partir da obra e cenários de emergência, e exigia o telefone do hospital para aprovar.",
                    "Essas informações ficam no Plano de Atendimento a Emergências (PAE) da obra. O PGR traz só a seção Resposta a emergências, que remete ao PAE, e o cartão Plano de emergência saiu do gerador."),
            }),
        new(
            Versao: "5.109.7",
            Titulo: "PGR: relação de EPIs por função e jornada padrão",
            DataPublicacao: new DateTime(2026, 10, 30, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Relação de EPIs por função no PDF",
                    "O PGR citava EPIs só dentro das medidas de cada risco, sem uma relação por função.",
                    "No fim da seção de GHEs, o PDF traz a relação de EPIs de cada função, com os GHEs em que ela atua, o CA e a validade. Entram todas as funções do PGR, inclusive as que ainda não estão no cadastro. A lista junta a matriz de EPI da função no cadastro e os EPIs citados nas medidas dos riscos dos GHEs em que ela atua. CA ausente ou vencido aparece em destaque."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Jornada padrão de 44 horas semanais",
                    "A jornada de cada GHE ficava em branco até alguém preencher, e o PDF mostrava \"—\".",
                    "GHE sem jornada recebe \"44 horas semanais\". Onde for diferente, como na vigilância em 12x36, é só trocar no passo Funções e GHE."),
            }),
        new(
            Versao: "5.109.8",
            Titulo: "PGR: relação de EPIs com um EPI por linha",
            DataPublicacao: new DateTime(2026, 10, 30, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Relação de EPIs por função sem frases repetidas",
                    "A relação copiava a frase inteira de cada medida de EPI, repetindo o mesmo capacete ou luva várias vezes, com \"sem CA\" em quase todas as linhas.",
                    "Cada função lista cada EPI uma vez, com a especificação técnica e os riscos que o exigem. A relação sai só do PGR, sem depender do catálogo nem da matriz do cadastro. O CA não aparece no PGR: ele é do produto entregue e fica registrado na ficha de entrega."),
            }),
        new(
            Versao: "5.110.0",
            Titulo: "Fotos com data, hora e local gravados na imagem",
            DataPublicacao: new DateTime(2026, 10, 30, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Carimbo na foto igual ao do G-QUALI",
                    "A data, a hora e a posição da foto ficavam só nos dados do sistema; a imagem baixada ou impressa não mostrava nada.",
                    "Toda foto tirada pela câmera no G-SST sai com o carimbo no canto superior direito: data e hora, endereço, latitude e longitude, altitude, obra e local. Fotos da galeria e do reconhecimento facial não recebem carimbo."),
            }),
        new(
            Versao: "5.111.0",
            Titulo: "Treinamento: fila facial de volta e detector de rosto na câmera",
            DataPublicacao: new DateTime(2026, 10, 30, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Abrir fila facial na turma de treinamento",
                    "Na turma, a presença pelo rosto era confirmada só pelo botão de cada participante.",
                    "O botão \"Abrir fila facial\" volta à turma, igual ao DDS. A fila agora abre num pop-up nas cores da AAHBRANT: câmera com guia oval, contador de confirmados e, ao lado, a lista de quem já passou. Cada participante que olha para a câmera é identificado e tem a presença confirmada, com cartão verde e bipe quando dá certo e cartão marsala quando o rosto não é reconhecido."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Detector de rosto na câmera facial",
                    "A câmera facial era só \"clica e captura\", sem ajuda para posicionar o rosto.",
                    "A câmera facial volta a mostrar a guia oval e o quadrado que acompanha o rosto, com a mensagem do que ajustar (aproximar, centralizar, luz). No DDS e no treinamento dá para ligar a captura automática quando o rosto fica verde. O botão Capturar continua sempre liberado."),
            }),
        new(
            Versao: "5.111.1",
            Titulo: "Inspeção de alojamento com uma foto por item",
            DataPublicacao: new DateTime(2026, 10, 30, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Alojamento no padrão do checklist",
                    "A inspeção de alojamento pedia duas fotos em cada item, uma antes e outra depois.",
                    "Cada item pede uma foto obrigatória, igual às demais inspeções. As fotos posteriores já registradas continuam no histórico e no PDF."),
                new NovidadeSeedItem(CategoriaNovidade.Correcao,
                    "Foto da inspeção no iPhone",
                    "No iPhone, ao tirar a foto de um item, aparecia o erro \"Error preparing Blob/File data to be stored in object store\" e a foto não era salva.",
                    "A foto é salva normalmente no iPhone, no navegador e dentro do Teams."),
            }),
        new(
            Versao: "5.111.2",
            Titulo: "Inspeções: fotos no relatório e troca do responsável",
            DataPublicacao: new DateTime(2026, 10, 30, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Correcao,
                    "Fotos das inspeções por tema no PDF",
                    "Nas inspeções por tema, o PDF só mostrava a foto dos itens Não Conforme.",
                    "A foto de cada item agora sai no relatório sempre que foi registrada, em qualquer resultado."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Responsável da inspeção pode ser trocado",
                    "O responsável era sempre quem abriu a inspeção.",
                    "No resumo da inspeção, o campo Responsável agora permite escolher a pessoa certa, até a inspeção ser assinada."),
            }),
        new(
            Versao: "5.112.0",
            Titulo: "Reconhecimento facial: cadastro sem vínculo identificado",
            DataPublicacao: new DateTime(2026, 10, 30, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Correcao,
                    "Rosto reconhecido, mas presença recusada",
                    "Quando o cadastro facial de um funcionário ficava sem ligação com ele, o rosto era reconhecido e mesmo assim recusado, aparecendo só como \"rosto não reconhecido\".",
                    "A falha agora aparece como \"Cadastro facial sem vínculo com o funcionário\": basta refazer o cadastro facial dessa pessoa. O sistema também deixou de criar cadastros soltos quando uma foto de cadastro, a troca de obra ou a atualização do modelo de reconhecimento falham no meio."),
            }),
        new(
            Versao: "5.112.1",
            Titulo: "Inspeções: 2 fotos por item e relatório sem item cortado",
            DataPublicacao: new DateTime(2026, 10, 30, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Até 2 fotos por item",
                    "Cada item da inspeção por tema ou de veículo aceitava uma foto só.",
                    "Depois da primeira foto, aparece o quadro da 2ª foto, que é opcional. No PDF, as duas saem lado a lado."),
                new NovidadeSeedItem(CategoriaNovidade.Correcao,
                    "Item inteiro na mesma página do PDF",
                    "No relatório, o título do item podia ficar numa página e a foto na seguinte.",
                    "Cada item sai inteiro na mesma página, com título, observação e fotos juntos."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Itens salvos automaticamente",
                    "Depois de responder ou tirar a foto, era preciso clicar em Salvar item.",
                    "O botão Salvar item saiu. Ao escolher o status, escrever a observação ou tirar a foto, o item é salvo sozinho."),
            }),
        new(
            Versao: "5.113.0",
            Titulo: "Leitor de digital explica quando o posto não tem digitais",
            DataPublicacao: new DateTime(2026, 10, 30, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Correcao,
                    "Mensagem clara quando o posto não reconhece ninguém",
                    "Quando o posto não tinha digitais carregadas, a assinatura mostrava a mensagem técnica \"Rode /api/sincronizar primeiro\".",
                    "O posto tenta buscar as digitais de novo antes de pedir o dedo. Se não conseguir, a tela diz o motivo (por exemplo, chave de criptografia diferente da do servidor) ou pede para cadastrar a digital. Vale a partir do agente 1.1.3."),
            }),
        new(
            Versao: "5.113.1",
            Titulo: "Técnico com função abreviada pode assinar inspeção",
            DataPublicacao: new DateTime(2026, 10, 30, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Correcao,
                    "Função \"Tec. Segurança do Trabalho\" reconhecida",
                    "Técnicos cadastrados no RH com a função abreviada recebiam \"Apenas Técnico de Segurança ou Engenheiro de Segurança podem assinar inspeções\".",
                    "O sistema entende \"Tec.\" como Técnico e \"Eng.\" como Engenheiro em todas as regras de técnico de segurança."),
            }),
        new(
            Versao: "5.114.0",
            Titulo: "Selo de assinatura digital em todos os documentos",
            DataPublicacao: new DateTime(2026, 10, 30, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Selo de assinatura do técnico no PDF da inspeção",
                    "A assinatura da inspeção só aparecia numa página separada no fim, e só depois de assinada.",
                    "O fim do relatório mostra o técnico responsável com o mesmo selo do certificado: \"Assinado digitalmente\", nome, data, método e hash. Antes da assinatura, o selo aparece como \"Aguardando assinatura\"."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Mesmo selo em APR, PT, DDS, ficha de EPI, ata e reposição de EPI",
                    "Cada assinatura nesses PDFs era só o nome sobre uma linha e uma legenda miúda.",
                    "Todos passam a usar o selo vinho do certificado acima da linha, com nome e cargo embaixo. As listas de presença continuam com a legenda curta em cada linha."),
            }),
        new(
            Versao: "5.115.0",
            Titulo: "14 temas de inspeção prontos, conforme as NRs",
            DataPublicacao: new DateTime(2026, 10, 30, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Checklists padrão para todas as obras",
                    "Cada tema de inspeção precisava ser criado à mão, com os itens digitados um a um.",
                    "Inspeções já traz 14 temas prontos, com até 20 itens cada, baseados nas NRs: Extintores, Andaimes, Escadas, Trabalho em Altura, Instalações Elétricas, Máquinas e Equipamentos, Ferramentas, Proteções Coletivas, EPI, Escavações, Içamento de Cargas, Espaço Confinado, Trabalho a Quente e Produtos Químicos. Valem para todas as obras e pedem foto em cada item, igual ao Canteiro."),
            }),
        new(
            Versao: "5.115.1",
            Titulo: "Documentos assinados passam a ser finalizados",
            DataPublicacao: new DateTime(2026, 10, 30, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Correcao,
                    "Inspeção assinada sai com o selo no PDF",
                    "A finalização dos documentos de assinatura falhava sem aviso; a inspeção assinada continuava mostrando \"Aguardando assinatura\" no PDF.",
                    "A finalização volta a funcionar. Inspeções já assinadas são finalizadas na próxima vez que o PDF for gerado e saem com o selo, o hash e o QR de validação."),
            }),
        new(
            Versao: "5.116.0",
            Titulo: "Pop-up de pendências da obra: facial e digitais",
            DataPublicacao: new DateTime(2026, 11, 3, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Lista de quem precisa de novo cadastro facial",
                    "Não havia um lugar que mostrasse quem ficou sem cadastro facial depois da renovação das biometrias.",
                    "Ao entrar no sistema, o Técnico de Segurança vê os funcionários das obras dele que precisam cadastrar o rosto, com o botão para cadastrar na hora. O Administrador vê todas as obras."),
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Digitais: uma de cada mão",
                    "Cada funcionário podia ficar com uma única digital e não havia aviso de quem faltava.",
                    "O pop-up lista quem ainda não tem as 2 digitais, uma de cada mão, e mostra qual mão falta. Se um dedo estiver machucado ou seco, o funcionário assina com o outro."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Administrador controla os avisos",
                    null,
                    "Em Administração > Pendências automáticas, o Administrador liga ou desliga cada aviso e escolhe se ele abre toda vez que a pessoa entra ou uma vez por dia, e se pode ser fechado."),
            }),
        new(
            Versao: "5.118.0",
            Titulo: "Confirmação de assinatura em tela cheia",
            DataPublicacao: new DateTime(2026, 11, 3, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Tela verde com o nome de quem assinou",
                    "Depois da digital ou do facial aparecia só uma linha pequena \"Assinatura registrada\", difícil de ver de longe.",
                    "A tela fica verde por 2,5 segundos com o ✓ e o nome do funcionário em letra grande, no quiosque e na assinatura em lote de EPI e de uniforme. Depois some sozinha para o próximo."),
            }),
        new(
            Versao: "5.119.0",
            Titulo: "Biometria num lugar só no perfil do funcionário",
            DataPublicacao: new DateTime(2026, 11, 3, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Facial junto das digitais",
                    "A digital e a facial podiam ser cadastradas em dois lugares diferentes do perfil.",
                    "O card Biometria, na coluna da esquerda do perfil, reúne os dois indicadores e a captura facial. A aba Assinaturas fica só com o cofre e os termos."),
                new NovidadeSeedItem(CategoriaNovidade.Correcao,
                    "Card de biometria inteiro no tablet",
                    "No tablet, o fim do card de biometria ficava cortado.",
                    "A coluna da esquerda agora rola junto com a página e o card aparece inteiro."),
            }),
        new(
            Versao: "5.120.0",
            Titulo: "Cronograma de DDS: cliente sempre Supervisão",
            DataPublicacao: new DateTime(2026, 11, 3, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Cliente do cronograma mensal de DDS",
                    "O PDF mostrava \"Cliente / Fiscalização\" com o cliente do cadastro da obra.",
                    "O PDF do cronograma mensal de DDS agora mostra sempre \"Cliente: Supervisão\"."),
            }),        new(
            Versao: "5.121.0",
            Titulo: "Inspeções: só ficam concluídas depois de assinadas",
            DataPublicacao: new DateTime(2026, 11, 3, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Finalizar inspeção leva direto para a assinatura",
                    "A inspeção ficava Concluída assim que era finalizada, e a assinatura podia ficar para depois ou nunca acontecer.",
                    "Ao clicar em \"Finalizar inspeção\", quem realizou a inspeção assina automaticamente, em um clique, e a inspeção fica \"Concluída\". Se não for possível assinar na hora (o usuário não é Técnico ou Engenheiro de Segurança, ou outra pessoa fez a inspeção), ela fica \"Aguardando assinatura\", com o checklist travado e o botão \"Assinar inspeção\". Vale para inspeções de alojamento, veículo, tema e demais tipos."),
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Reabrir para ajustes antes de assinar",
                    "Se alguém finalizasse com um erro, não havia como corrigir.",
                    "Enquanto ninguém assinou, o botão \"Reabrir para ajustes\" devolve a inspeção para \"Em andamento\". Depois da primeira assinatura não é mais possível reabrir. Enquanto uma inspeção aguarda assinatura, o alojamento, veículo ou item não abre outra, e o cartão mostra \"Assinar inspeção\"."),
            }),
        new(
            Versao: "5.121.0",
            Titulo: "Atribuir perfil a usuário voltou a funcionar",
            DataPublicacao: new DateTime(2026, 11, 3, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Correcao,
                    "Erro ao atribuir de novo um perfil já removido",
                    "Atribuir a um usuário um perfil que já tinha sido removido dele na mesma obra mostrava \"Ocorreu um erro inesperado\".",
                    "O perfil é atribuído normalmente, inclusive quando já foi removido antes."),
            }),
        new(
            Versao: "5.122.0",
            Titulo: "PGR pela EAP: plano de ação com melhorias",
            DataPublicacao: new DateTime(2026, 11, 3, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Ações de melhoria no plano de ação",
                    "O plano de ação do PGR só tinha o que o técnico digitava, além do cronograma de treinamentos.",
                    "Ao gerar o inventário, o plano já sai com as ações de melhoria tiradas das medidas dos riscos de nível alto ou acima. Defina responsável e prazo. O botão \"Sugerir ações de melhoria\" atualiza a lista."),
            }),
        new(
            Versao: "5.123.0",
            Titulo: "Ordem de Serviço emitida e assinada",
            DataPublicacao: new DateTime(2026, 11, 3, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Emitir a OS com número e assinaturas",
                    "A aba Ordem de Serviço mostrava só a minuta e as pendências; o botão Emitir OS ainda não funcionava.",
                    "Sem pendências, Emitir OS gera o número (OS-2026-0001) e abre a assinatura: primeiro o funcionário, por digital ou facial; depois o técnico de segurança, com o próprio login. A OS só fica Válida com as duas."),
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "PDF da OS com a logo da obra",
                    null,
                    "O PDF tem a logo cadastrada na obra no cabeçalho, as nove seções da OS e os dois carimbos de assinatura. O histórico da aba lista cada OS emitida com a situação e o botão Ver PDF."),
            }),
        new(
            Versao: "5.124.0",
            Titulo: "Ações do plano: marcar como resolvido",
            DataPublicacao: new DateTime(2026, 11, 3, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Botão \"Resolvido\" nas ações do plano da ocorrência",
                    "Ações automáticas ou sem vínculo só concluíam quando o fato vinculado acontecia.",
                    "Toda ação pode ser marcada como resolvida, descrevendo como foi resolvida; o texto, o nome e a data ficam registrados."),
            }),
        new(
            Versao: "5.125.0",
            Titulo: "PGR pela EAP: remover um GHE do rascunho",
            DataPublicacao: new DateTime(2026, 11, 3, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Remover um GHE sem refazer todos",
                    "Para tirar um GHE do rascunho era preciso pedir a sugestão de GHEs de novo, que trocava todos e perdia os ajustes.",
                    "No passo Funções e GHE, cada GHE tem o botão Remover GHE. Você escolhe mover as atividades para outro GHE (os riscos vão junto) ou descartá-las. As funções, os riscos e as ações do plano geradas desses riscos saem junto; ações escritas ou editadas por você, com responsável ou com prazo, ficam."),
            }),
        new(
            Versao: "5.125.0",
            Titulo: "Carimbo da foto no rodapé e sem corte no relatório",
            DataPublicacao: new DateTime(2026, 11, 3, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Correcao,
                    "Data, hora e local da foto sempre visíveis no PDF",
                    "O carimbo ficava no canto superior da foto e o relatório recortava a imagem; em fotos tiradas com o celular em pé, o carimbo era cortado.",
                    "O carimbo passa para o canto inferior direito da foto. Nos relatórios de inspeção e de investigação de ocorrência a foto aparece inteira, sem recorte. Vale para as fotos tiradas daqui para frente; fotos antigas mantêm o carimbo em cima, mas também deixam de ser cortadas no PDF."),
            }),
        new(
            Versao: "5.126.0",
            Titulo: "Inspeção: envio do relatório por e-mail",
            DataPublicacao: new DateTime(2026, 11, 3, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Enviar o relatório da inspeção por e-mail",
                    "Para mandar o relatório de uma inspeção, era preciso baixar o PDF e anexar num e-mail à parte.",
                    "Depois de encerrada e assinada, a inspeção mostra o bloco \"Enviar relatório por e-mail\". Marque os contatos salvos (padrão da obra ou seus), digite outros e-mails se quiser e salve-os para as próximas vezes, escreva uma mensagem opcional e clique em Enviar relatório. O PDF assinado vai em anexo pela caixa sst@aahbrant.com, e a inspeção guarda o histórico de quem enviou, para quem e quando."),
            }),
        new(
            Versao: "5.127.0",
            Titulo: "Registro profissional no usuário e prestador PJ",
            DataPublicacao: new DateTime(2026, 11, 4, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Registro profissional na edição do usuário",
                    "O registro profissional (MTE/CREA) do instrutor só era cadastrado dentro da turma, e no PGR era digitado a cada documento.",
                    "Em Administração > Controle de acesso, o usuário passa a ter a seção Registro profissional (formação, conselho, número e UF). Com o número preenchido, a pessoa aparece na escolha de instrutor das turmas, o registro sai no certificado e vem preenchido no \"Quem assina\" do PGR."),
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Prestador de serviço (PJ) pode assinar",
                    "Quem não era funcionário (engenheiro ou instrutor PJ) não podia assinar pelo sistema, porque o usuário precisava estar vinculado a um cadastro de funcionário.",
                    "Em \"Funcionário vinculado\", a opção \"Prestador (PJ), não é funcionário\" cria o cadastro dele com CPF, obra base e função e já vincula o usuário. O prestador assina e dá curso, mas fica fora do efetivo, dos indicadores, do DDS e das pendências de ASO, treinamentos, EPI e biometria."),
            }),
        new(
            Versao: "5.128.0",
            Titulo: "Assinatura facial sem precisar enquadrar o rosto",
            DataPublicacao: new DateTime(2026, 11, 4, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Fila facial do DDS e do treinamento captura com o rosto em qualquer posição",
                    "A fila só tirava a foto com o rosto inteiro dentro do oval e perto da câmera. No tablet, muitas vezes nada acontecia e a tela não dizia o motivo.",
                    "Basta uma pessoa olhar para a câmera por cerca de 1 segundo, em qualquer lugar do quadro. Se não capturar, a tela avisa: \"Aproxime-se da câmera\" ou \"Mais de um rosto no quadro\"."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Botão Capturar liberado na assinatura e confirmação por facial",
                    "Na assinatura (DDS, quiosque, entrega de EPI e uniforme, treinamento), o botão Capturar só liberava com o rosto inteiro dentro do círculo.",
                    "Na assinatura, o círculo é só um guia e o botão libera assim que a câmera encontra um rosto. O enquadramento no círculo continua exigido apenas no cadastro da foto facial."),
            }),
        new(
            Versao: "5.129.0",
            Titulo: "Botão Assinar em destaque e assinatura da ocorrência",
            DataPublicacao: new DateTime(2026, 11, 4, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Botão Assinar em vinho, fácil de achar",
                    "O botão de assinar era igual aos outros e muita gente não o encontrava.",
                    "Em todas as telas onde dá para assinar (inspeção, DDS, APR, PT, treinamento, entrega de EPI e de uniforme), o botão agora é vinho e se destaca dos demais, que são verdes. Nas telas de detalhe ele é maior e pulsa de leve; nas listas fica no tamanho normal da linha."),
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Assinar a ocorrência depois de concluída",
                    "Uma ocorrência concluída (acidente, incidente, quase acidente ou não conformidade) ficava sem opção de assinatura.",
                    "Ao abrir uma ocorrência concluída que ainda não foi assinada, aparece no topo a faixa \"Falta a assinatura desta ocorrência\" com o botão \"Assinar ocorrência\". Ela leva à tela de assinatura por digital ou facial. Quem assina é o Técnico ou o Engenheiro de Segurança, uma vez só."),
            }),
        new(
            Versao: "5.130.0",
            Titulo: "Foto facial no padrão 3×4",
            DataPublicacao: new DateTime(2026, 11, 4, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Moldura 3×4 no lugar do círculo",
                    "A câmera do reconhecimento facial mostrava um círculo, e a foto saía deitada e em tamanhos diferentes conforme o aparelho.",
                    "A câmera agora mostra uma moldura 3×4 em pé, no padrão de foto de documento. No cadastro da foto facial, o botão Capturar só libera com o rosto inteiro dentro da moldura. Na assinatura (DDS, fila facial, quiosque, entrega de EPI e uniforme, treinamento), a moldura é um guia: basta um rosto só na câmera."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Foto sempre em 3×4, centralizada no rosto",
                    "No tablet deitado, a foto do rosto ficava pequena e com espaço sobrando dos lados.",
                    "Toda foto facial é salva em 3×4 em pé, centralizada no rosto, com o tablet deitado no teclado, o celular em pé ou deitado e o notebook."),
                new NovidadeSeedItem(CategoriaNovidade.Correcao,
                    "Fotos maiores no PDF da Ficha de EPI",
                    "Na página de evidências da assinatura facial, a foto saía pequena e a marca d'água \"CONFIDENCIAL\" ficava fora dela.",
                    "As fotos de cadastro e da assinatura aparecem lado a lado em 3×4 em pé, do mesmo tamanho, com a marca d'água sobre a foto. As fotos antigas, salvas deitadas, são cortadas no centro."),
            }),
        new(
            Versao: "5.131.0",
            Titulo: "Catálogo e matriz de EPI por obra",
            DataPublicacao: new DateTime(2026, 11, 4, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Cada obra tem o seu catálogo de EPI",
                    "O catálogo de EPI era um só para todas as obras, e o CA e a foto de um item valiam em todo lugar.",
                    "O item agora é cadastrado na obra ativa, com o CA e a foto dela. A lista mostra os itens da obra e os antigos, que continuam valendo para todas as obras enquanto a obra não tiver o seu. Para cadastrar, escolha a obra ativa no topo da tela."),
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "A aprovação do PGR monta a matriz de EPI da obra",
                    "A matriz de EPI por função era montada à mão e valia para todas as obras.",
                    "Ao aprovar o PGR, o sistema liga o tipo de EPI que o PGR exige para cada função ao item que já está no catálogo da obra. O que não tiver item correspondente não é criado: vira uma ação no plano do PGR pedindo para cadastrar o item da obra. A matriz de cada obra é independente das outras."),
            }),
        new(
            Versao: "5.132.0",
            Titulo: "Busca rápida e caminho de volta nas telas",
            DataPublicacao: new DateTime(2026, 11, 4, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Busca rápida com Ctrl+K",
                    "Para achar um funcionário, uma APR ou uma tela era preciso abrir o módulo e procurar na lista.",
                    "Clique na lupa no topo ou aperte Ctrl+K e digite o nome, a matrícula, o CPF, o número da APR ou o nome da tela. A busca mostra só o que você já pode ver nas suas obras."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Caminho no topo das telas de detalhe",
                    "Quem abria um registro por um alerta, e-mail ou QR code não sabia em que módulo estava.",
                    "As telas de detalhe mostram no topo o módulo e a seção, por exemplo Operação › Inspeções. Um clique volta para a lista. No celular aparece \"Voltar para\" com o nome da lista."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Menu mostra a seção aberta",
                    "O menu marcava só o módulo, sem dizer se você estava em DDS, EPI ou Inspeções.",
                    "Com o menu expandido, o módulo aberto mostra suas seções com a atual em destaque. Com o menu recolhido, a dica do ícone diz a seção."),
            }),
        new(
            Versao: "5.133.0",
            Titulo: "Perfil do funcionário mais completo",
            DataPublicacao: new DateTime(2026, 11, 4, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Lista de DDS no perfil",
                    "O perfil mostrava só o percentual de presença em DDS, sem dizer de quais DDS a pessoa participou.",
                    "Na aba Treinamentos, o card Participações em DDS lista cada DDS da obra desde a admissão, com tema, responsável e como a presença foi registrada (facial, digital ou foto). Filtre por presente ou ausente e clique na linha para abrir o DDS."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Treinamentos com carga horária e instrutor",
                    "A tabela de treinamentos do perfil mostrava só curso, datas e número do certificado.",
                    "Agora mostra também a carga horária, o instrutor com o registro profissional, o local e o link da turma, com as datas em dd/mm/aaaa."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Ficha de EPI no perfil",
                    "Para baixar a ficha de EPI era preciso sair do perfil e ir ao módulo EPI.",
                    "Na aba EPI do perfil, o card Ficha de EPI (NR-06) tem os botões Visualizar ficha e Baixar ficha (PDF)."),
            }),
        new(
            Versao: "5.134.0",
            Titulo: "Cabeçalho mais limpo",
            DataPublicacao: new DateTime(2026, 11, 5, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Topo da tela sem seletor de obra e sem busca",
                    "O seletor de obra do topo não mudava telas como Requisitos legais e Documentos, e a busca Ctrl+K pouco ajudava.",
                    "Os dois saíram do topo. Para ver uma obra específica, use o filtro Obra de cada painel."),
            }),
        new(
            Versao: "5.135.0",
            Titulo: "Lista de presença dos treinamentos no perfil",
            DataPublicacao: new DateTime(2026, 11, 5, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Lista de presença no perfil",
                    "A lista de presença assinada do treinamento só abria dentro da turma.",
                    "Na aba Treinamentos do perfil, os treinamentos feitos por turma têm o botão Lista de presença, que abre o PDF com as assinaturas. Os treinamentos agora ficam no topo da aba, antes dos DDS."),
            }),
        new(
            Versao: "5.136.0",
            Titulo: "Lista de presença do treinamento em grade",
            DataPublicacao: new DateTime(2026, 11, 5, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Dados da turma organizados em grade",
                    "Na lista de presença do treinamento, os dados da turma ficavam soltos em linhas de texto.",
                    "Curso, data, carga horária, certificado, instrutor e status agora ficam em uma grade com bordas, no mesmo padrão dos outros documentos. A tabela de participantes também ganhou bordas em todas as células."),
            }),
        new(
            Versao: "5.137.0",
            Titulo: "Documentos com dados em grade",
            DataPublicacao: new DateTime(2026, 11, 5, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Mesmo padrão de grade nos PDFs",
                    "No DDS, na Inspeção, na Permissão de Trabalho, nas atas da CIPA e na Solicitação de reposição de EPI, os dados de identificação ficavam soltos em linhas de texto.",
                    "Agora todos usam a mesma grade com bordas: o nome do campo em letra pequena em cima e o valor embaixo. Os temas do DDS, os itens da inspeção, as deliberações e a lista de presença da reunião da CIPA também ficaram em grade."),
            }),
        new(
            Versao: "5.138.0",
            Titulo: "Ficha de EPI e Relatório de Fiscalização com prova de assinatura mais clara",
            DataPublicacao: new DateTime(2026, 11, 5, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Selo de assinatura em cada linha da ficha",
                    "As linhas de entrega e devolução diziam só \"Assinado digitalmente\" com a data.",
                    "Cada linha mostra o selo ASSINADO ELETRONICAMENTE com o nome, a função e o CBO do funcionário (ou o registro MTE do técnico), a data, o método e o código da assinatura. A função na identificação traz o CBO."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Foto do EPI na ficha",
                    "A ficha listava os EPIs só pelo nome.",
                    "As tabelas de entrega e devolução mostram a miniatura do EPI, tirada do catálogo, antes do nome."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Certificado de Assinaturas Eletrônicas",
                    "O certificado no fim da ficha tinha uma página de resumo que repetia as evidências e se chamava Certificado de Conclusão.",
                    "Agora é o Certificado de Assinaturas Eletrônicas: uma página por assinatura, com o resumo dela no topo, as imagens cadastrada e da assinatura lado a lado e um QR code para validar aquela assinatura."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Biometria lado a lado no Relatório de Fiscalização",
                    "O cofre de assinaturas mostrava uma miniatura pequena e deitada.",
                    "Cada assinatura mostra a biometria cadastrada (foto facial ou digital) ao lado da capturada na assinatura, em 3×4."),
            }),
        new(
            Versao: "5.139.0",
            Titulo: "Presença no treinamento com prova completa",
            DataPublicacao: new DateTime(2026, 11, 5, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Presença guarda a foto ou a digital",
                    "A presença na turma confirmava a pessoa, mas não guardava a foto do rosto nem a imagem da digital, e o certificado saía como \"digital\" para todos.",
                    "A presença passa a guardar a imagem capturada, o IP, o aparelho e a localização, como na entrega de EPI. Ao encerrar a turma, a assinatura do certificado sai com o método certo (facial ou digital) e com essa evidência."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Lista de presença com selo e certificado de assinaturas",
                    "A lista de presença mostrava só \"Assinado digitalmente\" em cada linha.",
                    "Cada participante tem o selo ASSINADO ELETRONICAMENTE com função e CBO, o instrutor assina no fim da lista e o PDF termina com o Certificado de Assinaturas Eletrônicas, com a biometria cadastrada ao lado da capturada na presença."),
            }),
        new(
            Versao: "5.140.0",
            Titulo: "DDS com selo de assinatura e certificado",
            DataPublicacao: new DateTime(2026, 11, 5, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Lista de presença do DDS com selo",
                    "A lista de presença do DDS mostrava só \"Assinado digitalmente\" com a data.",
                    "Cada participante tem o selo ASSINADO ELETRONICAMENTE com função e CBO, e o PDF do DDS termina com o Certificado de Assinaturas Eletrônicas: a biometria cadastrada ao lado da capturada na presença, com um QR para validar cada assinatura."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Presença no DDS guarda a localização",
                    "A presença no DDS guardava a foto ou a digital, mas não onde o aparelho estava.",
                    "A localização do aparelho passa a ir junto com a presença, como na entrega de EPI. Se o aparelho não autorizar, a presença é registrada mesmo assim."),
            }),
        new(
            Versao: "5.141.0",
            Titulo: "APR assinada por biometria",
            DataPublicacao: new DateTime(2026, 11, 5, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Todo mundo assina a APR com digital ou facial",
                    "Na APR, a assinatura dos envolvidos, da elaboração e da supervisão era um registro feito por clique, sem prova de quem estava presente.",
                    "Na aba Assinaturas, defina quem elabora e quem supervisiona; cada pessoa assina com a digital ou o reconhecimento facial e o sistema grava o papel dela. Quem não está na APR é recusado. O registro por clique saiu; os antigos continuam, marcados como \"sem biometria\"."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "PDF da APR com selo e certificado de assinaturas",
                    "O PDF da APR mostrava só \"Assinado\" ou \"Pendente\" na lista de envolvidos.",
                    "Cada envolvido tem função, CBO e o selo ASSINADO ELETRONICAMENTE; elaboração e supervisão saem com o selo da assinatura biométrica; o Certificado de Assinaturas Eletrônicas, com a biometria cadastrada ao lado da capturada e um QR por assinatura, fica no botão Certificado de assinaturas, à parte da APR."),
            }),
        new(
            Versao: "5.142.0",
            Titulo: "PT com selo de assinatura e certificado à parte",
            DataPublicacao: new DateTime(2026, 11, 5, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Equipe da PT com selo de assinatura",
                    "A ciência da equipe na PT mostrava só \"Assinado\" ou \"Pendente\".",
                    "Cada executante aparece com função, CBO e o selo ASSINADO ELETRONICAMENTE com o método e o código da assinatura. Na tela da PT, o botão Certificado de assinaturas abre as evidências de cada assinatura (biometria cadastrada ao lado da capturada e QR), à parte da PT."),
            }),
        new(
            Versao: "5.143.0",
            Titulo: "Dossiê completo do funcionário",
            DataPublicacao: new DateTime(2026, 11, 5, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Baixar dossiê completo",
                    "Para reunir os documentos de um funcionário era preciso baixar um por um.",
                    "No perfil do funcionário, o botão Baixar dossiê completo gera um único PDF com o Relatório de Fiscalização, um índice e todos os documentos na íntegra (certificados, listas de presença, DDS, APR, PT, Ficha de EPI e ASO), cada um com o seu Certificado de Assinaturas Eletrônicas trazendo só as evidências desse funcionário."),
            }),
        new(
            Versao: "5.144.0",
            Titulo: "DDS: lista de presença com quem assinou e temas com as medidas do PGR",
            DataPublicacao: new DateTime(2026, 11, 6, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Correcao,
                    "Lista de presença do DDS",
                    "Quem assinava pelo botão Assinar DDS não aparecia na lista de presença nem no PDF.",
                    "Toda assinatura feita no DDS conta como presença: o funcionário aparece na lista, no PDF e no certificado de assinaturas."),
                new NovidadeSeedItem(CategoriaNovidade.Correcao,
                    "Temas do DDS com as medidas de controle",
                    "Nas obras com PGR gerado pela EAP, o tema do DDS vinha só com perigo e consequência, sem as medidas e sem o checklist.",
                    "O tema traz as medidas de prevenção aprovadas no PGR e elas viram itens do checklist do DDS."),
            }),
        new(
            Versao: "5.145.0",
            Titulo: "DDS: técnico assina na fila e o DDS só encerra com a assinatura dele",
            DataPublicacao: new DateTime(2026, 11, 6, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Uma fila para todas as assinaturas do DDS",
                    "O DDS tinha a fila de presença e, à parte, o botão Assinar DDS, o que confundia quem assinava.",
                    "O botão Assinar DDS saiu. Funcionários e o técnico responsável assinam na mesma fila, pela digital ou pelo rosto. Quando o técnico passa, a tela avisa que é a assinatura do responsável, e o card mostra se ela já foi feita."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Encerrar DDS exige a assinatura do técnico",
                    "Era possível encerrar o DDS sem a assinatura do técnico responsável.",
                    "O Encerrar DDS só libera depois que o técnico responsável assinar na fila. No PDF ele aparece só no bloco do responsável, e não repetido na lista de presença."),
            }),
        new(
            Versao: "5.146.0",
            Titulo: "PDF do DDS volta a abrir",
            DataPublicacao: new DateTime(2026, 11, 6, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Correcao,
                    "PDF do DDS com assinaturas pelo botão antigo",
                    "Em DDS assinados pelo antigo Assinar DDS, o PDF não abria e mostrava um aviso de conflito (\"alterado por outra pessoa enquanto você estava offline\").",
                    "O PDF abre normalmente, com todos que assinaram na lista de presença."),
            }),
        new(
            Versao: "5.147.0",
            Titulo: "DDS: sua obra e obras que você acompanha",
            DataPublicacao: new DateTime(2026, 11, 6, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Separação entre a sua obra e as obras que você acompanha",
                    "A lista de DDS misturava todas as obras e mostrava botões de criar e assinar até em obras de outros técnicos.",
                    "Escolha a obra no topo da lista, em \"Minhas obras\" ou \"Supervisão\". Nas obras que você acompanha, dá para consultar e baixar os PDFs, e as alterações ficam com o técnico responsável."),
            }),
        new(
            Versao: "5.148.0",
            Titulo: "Gestão de SST mais enxuta, revisão do PGR e certificado lido pela IA",
            DataPublicacao: new DateTime(2026, 11, 8, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "PGR vigente de cada obra no lugar do dashboard",
                    "A aba PGR / GRO abria num dashboard e a lista misturava todos os PGRs.",
                    "Cada obra mostra o card do PGR vigente, com a barra de vigência, Abrir PDF e Ver PGR completo. O card fica laranja a 60 dias da revisão. Importar PGR em PDF ficou só para o Admin."),
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Nova revisão do PGR: mudança na obra ou periódica",
                    "Toda revisão exigia enviar a EAP de novo e refazer o PGR inteiro.",
                    "Na mudança na obra, o que já foi aprovado aparece como Mantido e só os itens novos passam pela IA. Na revisão periódica, o engenheiro confirma que reavaliou os riscos (NR-01) e segue para aprovação. A próxima revisão é sempre 1 ano após a elaboração."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Detalhe do PGR abre num resumo",
                    "O detalhe abria num visualizador de PDF.",
                    "Abre num Resumo com atividades, riscos e plano de ação. O PDF fica no botão Abrir PDF e a aba Inventário passou a se chamar Riscos e medidas."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Atividades e ASO só para consulta",
                    "Dava para cadastrar atividade à mão e editar ou lançar ASO na lista.",
                    "As atividades vêm do PGR vigente, agrupadas por GHE. Os ASOs vêm do G-RH, com busca por nome ou matrícula e filtro por situação."),
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Certificado externo lido pela IA no perfil do funcionário",
                    "Os certificados ficavam numa aba separada em Treinamentos, e foto de cabeça para baixo ficava assim.",
                    "No perfil (aba Treinamentos), envie a foto ou o PDF: a IA endireita a imagem e preenche os dados para conferir. Certificado já anexado pode ser corrigido com IA, e o que falta comprovante aparece como Pendente de anexo. Na lista de Pessoas há um filtro por certificado vencendo, vencido ou sem anexo."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Regras por NR com perigo do PGR e botão Simular",
                    "As regras só procuravam palavras soltas no PGR e não dava para testar antes de salvar.",
                    "A regra pode usar o perigo padronizado do PGR. O botão Simular mostra quais funções de quais obras receberiam o curso. NR-20 incluída, com valores a validar pelo QSMS."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Cursos exigidos seguem o PGR da obra",
                    "A Ordem de Serviço e a liberação para o trabalho usavam a Matriz por Função.",
                    "Valem os cursos obrigatórios aprovados pelo PGR da obra. A Matriz por Função fica só para obra sem PGR aprovado."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Telas mais limpas na Gestão de SST",
                    "Havia dashboards e abas sem uso, e algumas telas abriam pedindo a obra.",
                    "Saíram o dashboard de Treinamentos, a importação em lote e as abas Exames Complementares, Aptidões e Certificados. As telas abrem na obra escolhida por último. Catálogo, Regras por NR e Matriz estão em Configurações, só para o Admin."),
            }),
        new(
            Versao: "5.149.0",
            Titulo: "Crie reuniões do Teams pelo Calendário",
            DataPublicacao: new DateTime(2026, 11, 9, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Nova reunião direto no Calendário",
                    "Para marcar uma reunião era preciso sair do sistema e abrir o Teams ou o Outlook.",
                    "No Calendário, clique em Nova reunião, escolha o tipo (DDS, CIPA, Reunião de obra, Alinhamento), a data, o horário, a obra e os convidados. A reunião vai para o seu Teams/Outlook com o link, e os convidados (inclusive externos, pelo e-mail) recebem o convite."),
            }),
        new(
            Versao: "5.150.0",
            Titulo: "Reunião que se repete pelo Calendário",
            DataPublicacao: new DateTime(2026, 11, 9, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Repetir toda semana, a cada 2 semanas ou todo mês",
                    "A Nova reunião do Calendário criava só uma reunião por vez.",
                    "Em Repetir, escolha toda semana, a cada 2 semanas ou todo mês e informe até quando (no máximo 1 ano). O Teams cria a série inteira com o mesmo link, e os convidados recebem um convite só."),
            }),
        new(
            Versao: "5.151.0",
            Titulo: "Reunião criada em seu nome",
            DataPublicacao: new DateTime(2026, 11, 9, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Você é o organizador da reunião que cria pelo Calendário",
                    "A reunião saía pela caixa do SST, e quem criou não conseguia adiar nem cancelar pelo Outlook.",
                    "A reunião vai para a sua agenda com você como organizador, e dá para adiar, cancelar ou cancelar só um dia direto pelo Outlook ou pelo Teams. Até a liberação pela TI, ela continua saindo pela caixa do SST."),
            }),
        new(
            Versao: "5.152.0",
            Titulo: "Certificado de outra empresa abre o arquivo original",
            DataPublicacao: new DateTime(2026, 11, 9, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Correcao,
                    "Certificado de terceiro não vira mais modelo AAHBRANT",
                    "Certificado de outra empresa lançado como curso da AAHBRANT aparecia, ao ver ou baixar, no modelo da AAHBRANT.",
                    "Ver e baixar abrem o certificado original anexado, e o botão Assinar não aparece nesses casos. Para anexar o certificado de outra empresa, a origem precisa ser Externo."),
            }),
        new(
            Versao: "5.153.0",
            Titulo: "DDS com até 3 temas e 1 tema livre",
            DataPublicacao: new DateTime(2026, 11, 9, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "DDS mais objetivo: até 3 temas por dia",
                    "Era possível marcar quantas atividades quisesse, e o DDS do dia ficava longo demais.",
                    "Cada dia aceita até 3 atividades (temas da Matriz de Riscos) e mais 1 tema livre opcional. Um contador mostra quantos temas já foram escolhidos."),
            }),
        new(
            Versao: "5.154.0",
            Titulo: "Aviso na tela quando falta preencher algo",
            DataPublicacao: new DateTime(2026, 11, 9, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Pop-up com o que falta preencher",
                    "Ao salvar com algum campo em branco, o aviso aparecia só no topo da página e quem estava no fim do formulário não via.",
                    "Agora abre na hora uma janela com a lista do que falta. O botão Ir leva direto ao campo. Vale para entrega de EPI, entrega de uniforme, nova inspeção e nova ocorrência."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Motivo do erro ao salvar em qualquer tela",
                    "Quando o sistema recusava salvar, enviar ou excluir, a mensagem podia ficar escondida no topo.",
                    "Agora o motivo aparece numa janela no centro da tela, e o que você preencheu continua lá."),
            }),
        new(
            Versao: "5.155.0",
            Titulo: "Entrega de uniforme com visual novo",
            DataPublicacao: new DateTime(2026, 11, 9, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Foto da frente de cada peça, sem corte",
                    "Na entrega de uniforme, a foto da peça aparecia recortada e mostrava só um pedaço do tecido.",
                    "Cada peça mostra a foto da frente inteira, com a cor e o tecido. Clique em Ampliar para ver maior."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Tamanho e saldo num clique",
                    "Escolher o tamanho exigia abrir uma lista e conferir o saldo em outro lugar do card.",
                    "Os tamanhos viram botões com o saldo da obra embaixo de cada um, e a quantidade tem botões de mais e menos. O carrinho fica sempre visível ao lado."),
            }),
        new(
            Versao: "5.156.0",
            Titulo: "Quem criou e quem alterou cada registro",
            DataPublicacao: new DateTime(2026, 11, 10, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Responsável por cada revisão do PGR e do PCMSO",
                    "A tabela de revisões não mostrava quem tinha criado cada revisão.",
                    "Cada revisão nova mostra o nome de quem a criou, o que facilita conferir o histórico do documento."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Aviso no Teams ao fim da leitura com IA",
                    "Quem pedia a leitura do PGR ou do PCMSO com IA precisava voltar à tela para saber se ela tinha terminado.",
                    "Agora você recebe um aviso no Teams quando a leitura ficar pronta ou quando ela não conseguir terminar."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Registro de quem criou e de quem alterou",
                    "Os registros não guardavam quem os criou nem quem fez a última alteração.",
                    "O sistema passa a guardar quem criou e quem fez a última alteração de cada registro, para facilitar a conferência."),
            }),
        new(
            Versao: "5.157.0",
            Titulo: "Excluir turma de treinamento",
            DataPublicacao: new DateTime(2026, 11, 10, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Excluir turma criada por engano",
                    "Não havia como apagar uma turma de treinamento criada por engano.",
                    "Quem é Administrador da obra da turma (ou Administrador geral) pode excluir a turma pelo detalhe dela ou marcar várias turmas na lista e excluir de uma vez. Antes de apagar, o sistema mostra o que vai junto (inscrições, presenças e fotos) e pede para digitar EXCLUIR. A exclusão é definitiva e fica registrada na trilha de auditoria."),
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Turma com certificado ou documento assinado não é excluída",
                    "Certificado e documento assinado precisam continuar valendo.",
                    "Se a turma já tiver certificado emitido ou documento com assinatura, o sistema mostra o motivo e mantém a turma."),
            }),
        new(
            Versao: "5.158.0",
            Titulo: "Fichas de entrada mais organizadas",
            DataPublicacao: new DateTime(2026, 11, 11, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Um aviso por obra e por dia para o técnico de segurança",
                    "Cada ficha de entrada gerava um aviso separado para o técnico, e o calendário do Teams recebia um evento para cada uma.",
                    "O técnico recebe um único aviso por obra, com o total de pessoas que entram ou mudam de função no dia. O aviso é atualizado a cada nova ficha e o Teams avisa só no primeiro do dia."),
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Terceirizados passam a ter ficha de entrada",
                    "Pessoas terceirizadas não geravam ficha de entrada, por isso não apareciam no pop-up \"Funcionário novo\".",
                    "Terceirizados aparecem no pop-up \"Funcionário novo\". O kit de integração deles continua seguindo o contrato da empresa."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Troca de função ou obra sem ficha repetida",
                    "Quem mudava de função ou de obra gerava uma ficha nova, mesmo já tendo NR-06, NR-18 e NR-35 em dia.",
                    "Se a pessoa já tem essas três NRs em dia, nenhuma ficha nova é aberta. O sistema registra a dispensa, agenda só os cursos que a nova função ou obra exige e que ainda faltam, separa o kit e avisa o técnico."),
            }),
        new(
            Versao: "5.159.0",
            Titulo: "Realizar integração em etapas",
            DataPublicacao: new DateTime(2026, 11, 11, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Integração conduzida em etapas, na ordem das NRs",
                    "A integração dos funcionários novos dependia de turmas agendadas à parte e de datas combinadas com antecedência.",
                    "O técnico inicia a integração da obra e segue em etapas, sempre na mesma ordem: NR-06, NR-12, NR-18, NR-35 e Ordem de Serviço. Etapa de NR que ninguém do grupo precisa é pulada, e a pessoa que já tem a NR em dia não repete o curso."),
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Cada NR tem carga horária, fotos e assinatura próprias",
                    "O certificado de uma NR podia aproveitar fotos e assinaturas de outra.",
                    "Cada etapa de curso exige a carga mínima da NR, 3 fotos tiradas na hora pela câmera e uma assinatura biométrica (digital ou facial) por curso de cada participante. A mesma foto não vale para duas etapas, e a etapa só avança quando tudo está completo. O sistema mostra o que ainda falta."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Ordem de Serviço assinada ao final da integração",
                    "A Ordem de Serviço era emitida à parte, e a Integração de Segurança gerava um certificado.",
                    "Na última etapa cada pessoa lê e assina a própria Ordem de Serviço, com as pendências iguais agrupadas na tela. Ao concluir, o perfil recebe o registro \"Integração realizada\", sem certificado. Os certificados antigos continuam no histórico."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Funcionário novo sem data de turma",
                    "O pop-up \"Funcionário novo\" agendava as turmas da integração e pedia a data de cada uma.",
                    "O pop-up passa a mostrar se a integração está pendente, em andamento (com a etapa) ou feita, e leva direto para \"Iniciar integração\" ou \"Continuar integração\". Não há mais data de turma para a integração."),
            }),
        new(
            Versao: "5.160.0",
            Titulo: "Ordem de Serviço sem bloqueio pela NR-01",
            DataPublicacao: new DateTime(2026, 11, 11, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Correcao,
                    "A Ordem de Serviço deixa de ser bloqueada pelo curso NR-01",
                    "Quando o PGR exigia o curso \"NR-01 - Ordem de Serviço\" para a função, a OS ficava travada pela pendência \"Treinamento não realizado\", como se fosse preciso ter a OS para emitir a OS.",
                    "A própria Ordem de Serviço assinada cumpre a NR-01. O curso não trava mais a emissão e não ganha turma. Na liberação para o trabalho, a NR-01 fica cumprida quando a pessoa assina a OS vigente da obra."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "A Ordem de Serviço mostra o CPF completo do trabalhador",
                    "A tela e o PDF da Ordem de Serviço traziam o CPF com asteriscos, só com os dois últimos dígitos.",
                    "A Ordem de Serviço passa a mostrar o CPF completo do trabalhador, na tela e no PDF, inclusive nas OS já emitidas. As demais telas e documentos continuam com o CPF protegido."),
            }),
        new(
            Versao: "5.161.0",
            Titulo: "Estoque de uniforme pelo card de cada peça",
            DataPublicacao: new DateTime(2026, 11, 12, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Entrada e ajuste de estoque ficam no card de cada peça",
                    "Para dar entrada ou ajustar o saldo de uniforme era preciso usar formulários separados, longe da peça.",
                    "Cada peça tem o botão \"Registrar entrada\". Ao tocar num tamanho, aparecem Entrada, Ajustar saldo e Histórico, sem sair da tela. O lançamento abre numa janela (na base da tela, no celular) e mostra a obra antes de gravar."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Histórico de movimentações abaixo do estoque",
                    "O histórico de cada tamanho ocupava espaço dentro da própria tabela de saldos.",
                    "O histórico abre em painel de largura total, logo abaixo dos cards, com as entradas, saídas e ajustes do tamanho escolhido."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Catálogo mostra quando uma peça está em edição",
                    "Ao editar uma peça do catálogo, não havia um sinal claro de que a alteração estava em andamento.",
                    "O card em edição ganha o selo \"Editando\", com os botões Cancelar e Salvar. Se houver alterações não salvas, o sistema pergunta antes de descartá-las."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Tamanhos do uniforme vindos do G-RH",
                    "Os tamanhos do uniforme eram mantidos no perfil, sem ligação com o cadastro do G-RH.",
                    "Os tamanhos passam a vir do cadastro do G-RH e aparecem só para leitura no perfil. Na entrega, os tamanhos são sincronizados uma vez antes de gravar o lote."),
            }),
        new(
            Versao: "5.162.0",
            Titulo: "Câmera IP no cadastro de Câmeras",
            DataPublicacao: new DateTime(2026, 11, 12, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Câmera da obra como origem da imagem",
                    "A imagem das câmeras vinha só do tablet ou do navegador que estava monitorando.",
                    "No cadastro da câmera, em \"Origem da imagem\", escolha \"Câmera IP\", o equipamento, a lente (1 ou 2) e a qualidade (Principal ou Secundária). Uma câmera de duas lentes vira duas câmeras no mesmo equipamento. Escolhendo \"Tablet ou navegador\", nada muda."),
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Nova aba \"Equipamentos e agentes\"",
                    "Não havia onde cadastrar o PC da obra que lê as câmeras nem os dados de acesso de cada câmera.",
                    "Em Câmeras, a aba \"Equipamentos e agentes\" cadastra o agente (o PC da obra) e cada equipamento, com endereço, porta, usuário e senha. A senha é só gravada e nunca aparece em nenhuma tela. Ao trocar o endereço de um equipamento, o sistema pede a senha de novo."),
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Botão \"Testar conexão\"",
                    "Só dava para saber se a câmera estava funcionando depois de ligar o monitoramento.",
                    "Antes de salvar, \"Testar conexão\" pede ao agente da obra uma imagem de teste e mostra o resultado em poucos instantes. Se algo falhar, a mensagem explica o que conferir: usuário e senha, endereço, lente ou qualidade, ou o PC da obra. A imagem do teste é só para conferir o enquadramento e não fica guardada."),
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Situação da conexão na lista e no Mosaico",
                    "Não dava para ver se uma câmera da obra estava mandando imagem.",
                    "A lista de câmeras e o Mosaico mostram a situação de cada câmera IP: \"Recebendo imagem\", \"Aguardando sinal\" ou \"Agente sem contato\", para o técnico saber logo se precisa olhar a câmera ou o PC da obra."),
            }),
        new(
            Versao: "5.163.0",
            Titulo: "Câmera IP quase ao vivo",
            DataPublicacao: new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Câmeras: veja a câmera IP da obra quase ao vivo dentro do sistema",
                    "Para ver o que a câmera da obra estava filmando, era preciso usar o aplicativo do fabricante.",
                    "Na câmera IP, abra a imagem quase ao vivo direto no sistema: o quadro se renova algumas vezes por segundo e fecha sozinho depois de alguns minutos ou quando ninguém está olhando. O sistema não grava vídeo, e a última imagem recebida é apagada quando a transmissão termina."),
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Câmeras: escolha a parte da imagem e desligue o aviso no Telegram por câmera",
                    "Câmeras de duas lentes mostram as duas imagens empilhadas, e a mesma pessoa podia ser contada duas vezes. Também não dava para silenciar o Telegram de uma câmera sem desligar a análise dela.",
                    "No cadastro da câmera IP, escolha \"Parte da imagem\": inteira, metade de cima ou metade de baixo. Assim dá para cadastrar a mesma câmera duas vezes, uma para cada lente. O interruptor \"Avisar no Telegram\" desliga só o aviso daquela câmera: a análise continua e as ocorrências seguem registradas."),
            }),
        new(
            Versao: "5.164.0",
            Titulo: "Câmeras: só julga o que aparece",
            DataPublicacao: new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Câmeras: a análise de EPI só julga o que aparece na imagem",
                    "Quando só parte da pessoa aparecia (por exemplo, só as pernas), a análise podia dar capacete como correto sem ter visto a cabeça.",
                    "Câmeras: a análise de EPI só julga capacete quando a cabeça aparece e colete quando o tronco aparece; o que não dá para ver fica como não conferido e não gera alerta."),
            }),
        new(
            Versao: "5.165.0",
            Titulo: "Câmeras: óculos e cor do capacete",
            DataPublicacao: new DateTime(2026, 11, 14, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Câmeras: análise de óculos de proteção e aviso quando a cor do capacete não é a da função",
                    "A câmera conferia só capacete e colete, e não havia como saber se o capacete era da cor certa para a função de quem o usava.",
                    "Câmeras: a análise passa a conferir os óculos de proteção, inclusive de lente escura, e avisa em ordem de gravidade. Pessoa sem óculos, com o rosto visível, gera ocorrência e alerta no Telegram como a falta de capacete ou de colete; quando o rosto não aparece, os óculos ficam como não conferidos. Se a pessoa for identificada pelo rosto e o capacete tiver cor diferente da definida para a função dela, a aba Alertas de EPI mostra um aviso de padrão, sem Telegram. A aba ganha o filtro \"Tipo\" (capacete, colete, óculos ou cor)."),
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Funções: cor do capacete com padrão AAHBRANT",
                    "As funções não tinham a cor do capacete esperada, então o sistema não conseguia comparar com o que a câmera via.",
                    "Funções: cada função ganha o campo \"Cor do capacete\". O botão \"Aplicar padrão de cores\" sugere a cor pelo nome da função (branco, amarelo, azul, verde, vermelho ou laranja) e mostra um quadro de conferência: nada é salvo antes de você confirmar, e funções sem padrão, como Almoxarife, ficam para você decidir."),
            }),
        new(
            Versao: "5.166.0",
            Titulo: "Câmeras: alerta confirmado e modo sombra",
            DataPublicacao: new DateTime(2026, 11, 15, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Câmeras: alerta só depois de confirmar, sem repetir, e modo sombra para testar",
                    "Quem apenas passava na frente da câmera podia disparar um alerta no Telegram, a mesma pessoa podia gerar alertas repetidos e não havia como testar uma câmera nova sem enviar mensagens.",
                    "Câmeras: o alerta só sai quando a falta de EPI se confirma por alguns segundos, a mesma pessoa não gera alerta repetido e há o modo sombra para testar uma câmera sem enviar mensagens. A aba Alertas de EPI ganha o filtro \"Registro\" e mostra se cada ocorrência foi confirmada. Câmeras novas começam em modo sombra; as que já existem continuam avisando como antes."),
            }),
        new(
            Versao: "5.167.0",
            Titulo: "Integração: você escolhe quem participa",
            DataPublicacao: new DateTime(2026, 11, 16, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Na integração, você escolhe quem participa de cada uma",
                    "Todos os admitidos da obra entravam na integração, sem como deixar alguém de fora da rodada atual.",
                    "Na tela de início da integração, marque quem participa desta rodada (todos vêm marcados). Quem ficar sem marcar fica para a próxima integração, e o botão de começar mostra o motivo quando ninguém está marcado."),
            }),
        new(
            Versao: "5.168.0",
            Titulo: "Integração: assinatura do instrutor, carga automática e fotos automáticas",
            DataPublicacao: new DateTime(2026, 11, 17, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "O instrutor assina a etapa por digital ou facial",
                    "A assinatura do instrutor era feita pelo próprio login, sem confirmação biométrica.",
                    "Em cada etapa da integração, o instrutor confirma com a digital ou com o rosto, junto dos colaboradores. Sem digital ou facial cadastrada no perfil dele, a etapa não avança. O mesmo vale para as turmas comuns de treinamento, antes de encerrar."),
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "A carga horária da etapa é lançada sozinha",
                    "Era preciso lançar à mão o período de cada etapa da integração.",
                    "Ao abrir uma etapa, o sistema lança o período com a carga mínima do curso. O botão Avançar só libera depois do horário de término, e a tela mostra quanto tempo falta. Se precisar, é possível ajustar o horário."),
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Fotos de evidência podem ser tiradas automaticamente",
                    "As fotos da etapa eram tiradas somente à mão, uma a uma.",
                    "Ative \"Fotografar automaticamente\" e a câmera pede a 1ª foto após 1 minuto e as seguintes a cada 5 minutos. As fotos são tiradas pela câmera do aparelho, e ainda é possível tirar à mão."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Fila única de assinaturas na etapa",
                    null,
                    "A etapa mostra uma fila com o instrutor primeiro e depois os colaboradores, indicando quem já assinou, quem falta e quem precisa cadastrar biometria."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Pendências da etapa levam direto ao ponto que falta",
                    null,
                    "Cada pendência da etapa é clicável: ao tocar nela, a tela leva ao ponto que falta resolver. Quando o botão Avançar está bloqueado, a tela mostra o motivo."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Aviso ao escolher o instrutor sem biometria cadastrada",
                    null,
                    "Ao escolher o instrutor, a tela informa se ele tem digital ou facial cadastrada. Sem nenhuma das duas, a integração não começa."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Destaque visual na integração",
                    null,
                    "O cabeçalho da integração, as etapas concluídas e a barra de carga horária ganharam o destaque em verde-esmeralda, no mesmo padrão dos indicadores da tela Início."),
            }),
        new(
            Versao: "5.169.0",
            Titulo: "Técnico e administrador aprovam cursos e atividades por função",
            DataPublicacao: new DateTime(2026, 11, 17, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "O técnico de segurança já pode aprovar os cursos obrigatórios por função",
                    "Só o engenheiro de segurança podia aprovar ou recusar as sugestões de cursos.",
                    "O técnico, o engenheiro de segurança e o administrador da obra aprovam, recusam e adicionam cursos obrigatórios por função, e decidem as atividades por função da ordem de serviço. Vale só nas obras em que a pessoa tem esse perfil; quem não tem vê o aviso no lugar dos botões."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Nova versão da matriz de risco pelo técnico",
                    null,
                    "O técnico de segurança também pode publicar uma nova versão da matriz de risco, junto do engenheiro. Aprovar ou devolver o PGR continua só com o engenheiro."),
            }),
        new(
            Versao: "5.170.0",
            Titulo: "Integração: carga horária da etapa sempre automática",
            DataPublicacao: new DateTime(2026, 11, 17, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "A carga horária da etapa de curso é contada sozinha",
                    "A carga podia ser lançada, ajustada e removida à mão, o que fazia o tempo registrado diferir do tempo real da etapa.",
                    "A carga começa a contar no momento em que a etapa é aberta. Os botões Ajustar horário, Lançar período, Lançar outro período e Remover período saíram da tela, e o sistema não aceita mais lançamento manual."),
                new NovidadeSeedItem(CategoriaNovidade.Correcao,
                    "Etapas abertas a partir de 16/11 voltaram a contar pelo tempo real",
                    "Etapas que tiveram o horário ajustado à mão ficavam com esse horário, mesmo fora do tempo real.",
                    "A carga dessas etapas é recalculada sozinha: começa na abertura e termina depois da carga prevista do curso. As etapas abertas antes de 16/11 continuam como estavam."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Curso sem carga prevista é registrado ao avançar",
                    null,
                    "Quando o curso não tem carga prevista, a carga é registrada no momento em que você clica em Avançar, contando da abertura da etapa até esse momento."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Você vê se o período é automático ou manual",
                    null,
                    "Cada período da etapa mostra se foi contado automaticamente pelo sistema ou lançado à mão, para deixar claro de onde vem a carga."),
            }),
        new(
            Versao: "5.171.0",
            Titulo: "Registre pessoas externas e testemunhas nas ocorrências",
            DataPublicacao: new DateTime(2026, 11, 17, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Pessoas que não são funcionárias podem ser registradas na ocorrência",
                    "A ocorrência só registrava funcionários.",
                    "Terceiros, visitantes e outras pessoas envolvidas entram na ocorrência com vínculo, lesão, atendimento e resultado. Os dados pessoais ficam protegidos e só aparecem para quem tem permissão."),
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Testemunhas e o status Aguardando laudo",
                    null,
                    "Funcionários podem ser registrados como testemunhas, sem entrar na taxa de gravidade. Quando a investigação depende de um laudo, use o status Aguardando laudo e retome de onde parou quando ele chegar. Em caso de óbito, a ocorrência traz um checklist de providências e o sistema avisa o que estiver em aberto."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Conclusão com justificativa e 3 fotos nas ocorrências novas",
                    null,
                    "Ao concluir a investigação sem ação no plano, informe a justificativa. Toda ocorrência nova passa a ter 3 fotos obrigatórias, de qualquer tipo."),
            }),
        new(
            Versao: "5.172.0",
            Titulo: "Padronização de sigilo nas fotos de assinatura, certificados e documentos",
            DataPublicacao: new DateTime(2026, 11, 17, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Marca CONFIDENCIAL nas fotos de assinatura do Relatório de Fiscalização e na abertura de foto avulsa",
                    "As fotos comparativas de assinatura no Relatório de Fiscalização e a imagem aberta pelo Cofre de Assinaturas saíam sem a marca d'água CONFIDENCIAL.",
                    "Todas as fotos biométricas de assinatura — tanto no Relatório de Fiscalização quanto ao abrir a foto pelo Cofre de Assinaturas — agora trazem a marca d'água diagonal CONFIDENCIAL com a data e hora da assinatura (LGPD)."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Certificado de Assinaturas padrão na Inspeção e na Ordem de Serviço",
                    "A Inspeção assinada usava uma folha simples antiga sem as fotos comparativas e a Ordem de Serviço não anexava o Certificado de Assinaturas.",
                    "Inspeção de Segurança e Ordem de Serviço (OS) agora anexam o Certificado de Assinaturas Eletrônicas no mesmo padrão da Ficha de EPI, DDS, Treinamento, APR e PT."),
                new NovidadeSeedItem(CategoriaNovidade.Correcao,
                    "Nomes dos documentos em português no Cofre de Assinaturas e paginação nos rodapés",
                    "O Cofre de Assinaturas mostrava códigos internos (como EntregaEpi e SessaoTreinamento) e alguns relatórios saíam sem número de página.",
                    "Os documentos aparecem com seus nomes em português (Entrega de EPI, Lista de Presença de Treinamento, Ordem de Serviço) e todos os relatórios trazem a identificação G-SST e a numeração de páginas no rodapé."),
            }),
        new(
            Versao: "5.173.0",
            Titulo: "PGR pela EAP: queda de altura e inclusão de risco pelo técnico",
            DataPublicacao: new DateTime(2026, 11, 17, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "O técnico pode adicionar um risco no inventário do PGR",
                    "Se a IA deixasse um risco de fora, não havia como incluí-lo na tela.",
                    "No passo Inventário de riscos, o botão \"Adicionar risco\" aparece em cada atividade e no cabeçalho de cada GHE. Você escolhe o perigo da lista padrão ou digita o seu, define probabilidade e severidade e marca em quais atividades o risco vale. O risco entra revisado, com o selo \"Incluído pelo técnico\", e as medidas você inclui em seguida. \"Gerar de novo\" não apaga os riscos incluídos por você."),
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Aviso de função que costuma trabalhar em altura",
                    null,
                    "Quando um GHE tem função como pedreiro, carpinteiro, armador, pintor ou serralheiro e nenhuma atividade tem Queda de altura, a tela pede para você confirmar se há trabalho acima de 2 m (NR-35). Você pode adicionar a Queda de altura em um clique ou marcar \"Não se aplica\"; o aviso só volta se as funções ou as atividades do GHE mudarem."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "A IA avalia a queda de altura pelas funções do GHE",
                    null,
                    "Ao gerar os riscos de uma atividade, a IA agora considera as funções do GHE para avaliar a queda de altura, e esse risco não sai mais da lista por causa do limite de cinco riscos por atividade."),
            }),
        new(
            Versao: "5.174.0",
            Titulo: "Início, cabeçalho e Gestão de SST padronizados",
            DataPublicacao: new DateTime(2026, 11, 17, 23, 55, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Correcao,
                    "Nome do usuário logado e data completa no cabeçalho superior",
                    "No navegador fora do Teams, o topo mostrava 'Usuário' (US) e cortava o ano da data por falta de espaço.",
                    "O topo agora exibe o nome real do usuário autenticado (com as iniciais corretas) e a data por extenso completa."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Filtro por obra nos ASOs e datas no padrão brasileiro no PCMSO",
                    "A aba ASOs não filtrava pela obra selecionada e a tabela de PCMSOs mostrava datas no formato americano (AAAA-MM-DD).",
                    "A aba ASOs agora compartilha o filtro de obra da Gestão de SST, usa linguagem positiva ('Renovação pendente' / 'A renovar') e o PCMSO exibe datas em DD/MM/AAAA."),
                new NovidadeSeedItem(CategoriaNovidade.Correcao,
                    "Painel de Início alinhado ao fuso do Brasil e exclusão restrita ao Administrador",
                    "Após as 21h o calendário e o card de Taxa de Gravidade viravam o dia antes da hora, e botões de excluir apareciam para perfis não administradores em algumas abas da Gestão de SST.",
                    "Todas as datas da tela de Início e do PGR usam o horário local do Brasil, prestadores de serviço não distorcem a conformidade por obra e apenas Administradores veem ações de exclusão."),
            }),
        new(
            Versao: "5.175.0",
            Titulo: "Menu Operação padronizado (APR, PT, Inspeções, CIPA, EPI, Uniforme, EPC, DDS e Áreas)",
            DataPublicacao: new DateTime(2026, 11, 18, 0, 15, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Datas no formato brasileiro em todas as tabelas da Operação",
                    "As listas de APR, PT, Inspeções, CIPA, EPI, Uniforme, EPC e DDS exibiam datas no formato americano (AAAA-MM-DD).",
                    "Todas as tabelas da Operação agora mostram as datas de emissão, validade, mandato, reunião, entrega e semana em DD/MM/AAAA."),
                new NovidadeSeedItem(CategoriaNovidade.Correcao,
                    "Exclusão restrita a Administrador e datas no fuso do Brasil na Operação",
                    "Botões de excluir apareciam para perfis não administradores em catálogos e abas da CIPA, e entregas de EPI/Uniforme/EPC sugeriam o dia seguinte após as 21h.",
                    "Apenas Administradores veem ações de exclusão em todos os sub-módulos da Operação, e os formulários de entrega/instalação usam sempre a data local do Brasil."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Áreas de SST com painel de criação recolhível e EPC integrado à Obra Ativa",
                    "A aba de Áreas de SST mantinha o formulário sempre aberto no layout antigo e a aba Instalações de EPC não acompanhava a obra selecionada.",
                    "Áreas de SST agora usa o mesmo painel recolhível e chips de status das demais telas, e Instalações de EPC compartilha a obra ativa do módulo."),
            }),
        new(
            Versao: "5.176.0",
            Titulo: "Módulo Pessoas e Ficha do Trabalhador padronizados",
            DataPublicacao: new DateTime(2026, 11, 18, 0, 30, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Correcao,
                    "KPIs e filtro de obra sincronizados entre a lista de Funcionários e o painel de Análise",
                    "A faixa de obras da lista de funcionários não atualizava o painel 'Ver análise' e os KPIs contavam prestadores de serviço como bloqueados.",
                    "A escolha da obra agora vale para a lista e para a análise simultaneamente, e os KPIs de aptidão/bloqueio usam a mesma regra em toda a tela."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Linguagem positiva nos indicadores de ASO, NRs e EPIs e clique nas ocorrências da ficha",
                    "Textos de prazo e gráficos do módulo Pessoas ainda exibiam 'vencido'/'vencendo' e a aba Ocorrências da ficha mostrava datas em AAAA-MM-DD sem abrir o registro.",
                    "Todos os indicadores usam 'Renovação pendente' / 'A renovar', a aba Ocorrências exibe datas em DD/MM/AAAA e clicar na linha abre o detalhe da ocorrência."),
                new NovidadeSeedItem(CategoriaNovidade.Correcao,
                    "Exclusão e higienização de Funções e Cursos restritas a Administrador",
                    "Ações administrativas de exclusão de funções e cursos apareciam para perfis não administradores.",
                    "Apenas Administradores visualizam as ferramentas de exclusão e mesclagem em Funções e no Catálogo de Cursos."),
            }),
        new(
            Versao: "5.177.0",
            Titulo: "Troca de função com histórico",
            DataPublicacao: new DateTime(2026, 11, 17, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "O sistema guarda o histórico de função do funcionário",
                    "O cadastro guardava só a função atual. Quando alguém trocava de função, não ficava registrado qual era a anterior nem quando a troca aconteceu.",
                    "Cada troca de função, feita na tela ou vinda do G-RH, fica registrada com a função anterior, a nova e a data. Treinamentos, entregas de EPI, ASOs e documentos assinados continuam no cadastro do funcionário, como antes."),
                new NovidadeSeedItem(CategoriaNovidade.Correcao,
                    "Ficha de EPI e Ordem de Serviço mostram a função da época",
                    "Depois de uma troca de função, as assinaturas antigas da ficha de EPI e da Ordem de Serviço passavam a aparecer com a função nova.",
                    "Cada assinatura aparece com a função que o funcionário exercia na data em que assinou. Vale para as trocas registradas a partir de agora."),
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Alerta de troca de função sem ASO de mudança de risco",
                    "Quando um funcionário trocava de função, nada avisava que podia ser necessário o ASO de mudança de risco.",
                    "A troca de função sem ASO de mudança de função lançado gera um alerta para o SESMT avaliar com o médico do PCMSO. O alerta não bloqueia o funcionário: some quando o ASO é lançado ou quando alguém o encerra por não haver mudança de risco. O responsável que recebe o aviso no Teams é escolhido em Configurações."),
            }),
        new(
            Versao: "5.178.0",
            Titulo: "Padronização do módulo Ocorrências e Não Conformidades",
            DataPublicacao: new DateTime(2026, 11, 18, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Correcao,
                    "Filtro de obra sincronizado entre análise e tabelas de Ocorrências, HHT e Não Conformidades",
                    "Escolher uma obra no topo da tela filtrava os gráficos, mas as tabelas de Ocorrências, HHT mensal e Não Conformidades continuavam listando todas as obras (e não conformidades vinculadas diretamente à obra sem atividade não entravam na análise).",
                    "A obra escolhida agora filtra tanto os painéis de análise quanto as três tabelas simultaneamente, incluindo não conformidades vinculadas diretamente à obra."),
                new NovidadeSeedItem(CategoriaNovidade.Correcao,
                    "Taxa de Gravidade (NBR 14280) e gráfico mensal no fuso local",
                    "O card de Taxa de Gravidade somava dias perdidos sem filtrar apenas acidentes, e ocorrências do dia 1º do mês apareciam no mês anterior no gráfico de evolução.",
                    "A Taxa de Gravidade considera exclusivamente acidentes (NBR 14280) e o gráfico de evolução mensal respeita o mês local sem deslocamento de fuso."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Datas em padrão brasileiro, navegação corrigida e exclusão de HHT restrita a Administrador",
                    "As colunas de data e prazo exibiam AAAA-MM-DD, o botão 'Voltar' da ficha de ocorrência apontava para uma seção inexistente e o botão de excluir HHT aparecia para todos os perfis.",
                    "Todas as datas aparecem em DD/MM/AAAA, o botão 'Voltar' retorna corretamente para Ocorrências e apenas Administradores visualizam a exclusão de HHT."),
            }),
        new(
            Versao: "5.179.0",
            Titulo: "Padronização do módulo Terceirizado",
            DataPublicacao: new DateTime(2026, 11, 18, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Correcao,
                    "Filtro de obra sincronizado entre análise e abas de Empresas, Pessoas e Pendências",
                    "A escolha de obra no painel de análise de Terceirizado não filtrava as abas de Empresas, Pessoas e Pendências nem ficava sincronizada com a obra ativa do sistema.",
                    "A obra escolhida agora filtra o painel de análise e as três abas simultaneamente, exibindo apenas empresas, pessoas e pendências vinculadas aos contratos da obra."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Linguagem positiva, datas em padrão brasileiro e abertura direta ao clicar nas linhas",
                    "Gráficos e checklist de adequação exibiam 'Vencidos'/'Vence em breve', datas de vigência e alertas apareciam em AAAA-MM-DD e as tabelas não abriam o detalhe ao clicar na linha.",
                    "Os indicadores usam 'Renovação pendente' / 'A renovar', vigências e alertas aparecem em DD/MM/AAAA e clicar em qualquer linha abre a ficha da empresa, contrato ou funcionário."),
                new NovidadeSeedItem(CategoriaNovidade.Correcao,
                    "Inativação de empresa e remoção de documento restritas a Administrador",
                    "Botões de inativar empresa e remover documento enviado no checklist apareciam para perfis não administradores.",
                    "Apenas Administradores visualizam as ações destrutivas de inativação de empresa e exclusão de documento enviado."),
            }),
        new(
            Versao: "5.180.0",
            Titulo: "Padronização de Calendário, Alertas e Relatórios",
            DataPublicacao: new DateTime(2026, 11, 18, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Calendário migrado para PageHeader e Card com suporte completo ao modo escuro",
                    "A tela de Calendário ainda usava classes antigas de barra de topo e cores fixas de fundo claro no diálogo de Nova Reunião.",
                    "O Calendário usa o cabeçalho padrão PageHeader, tokens de tema compatíveis com o modo escuro e linguagem positiva ('Prazo SST')."),
                new NovidadeSeedItem(CategoriaNovidade.Correcao,
                    "Filtro de obra sincronizado na lista de Alertas e em Relatórios, com datas em DD/MM/AAAA",
                    "A aba Lista de Alertas e a tela de Relatórios não filtravam pela obra ativa, e os prazos de alertas apareciam em formato AAAA-MM-DD.",
                    "As listagens de Alertas e Relatórios respeitam a obra selecionada, os prazos aparecem em DD/MM/AAAA e a exclusão de alertas e regras fica restrita a Administrador."),
            }),
        new(
            Versao: "5.181.0",
            Titulo: "Padronização de Câmeras e Central de Suporte IA",
            DataPublicacao: new DateTime(2026, 11, 18, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Correcao,
                    "Filtro de obra sincronizado entre Mosaico de Câmeras, Alertas de EPI e Equipamentos/Agentes",
                    "Trocar de obra na aba Câmeras ou Alertas de EPI não sincronizava com as demais abas de Câmeras nem com a obra ativa do sistema.",
                    "A obra escolhida vale simultaneamente para Câmeras, Alertas de EPI e Equipamentos e agentes."),
                new NovidadeSeedItem(CategoriaNovidade.Correcao,
                    "Identificação real do solicitante e horário de Brasília na Central de Suporte IA",
                    "O rascunho de chamado na Central de Suporte IA mostrava fixo 'CL / Usuário do SST' e as datas dos chamados podiam aparecer com fuso UTC.",
                    "O rascunho exibe o nome e as iniciais reais do usuário logado no G-SST, com seletores padronizados e datas no horário de Brasília."),
            }),
        new(
            Versao: "5.182.0",
            Titulo: "Padronização do módulo Administração e Crachá Público",
            DataPublicacao: new DateTime(2026, 11, 18, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Telas de Tags (NFC/QR), Leitor NFC e Novidades migradas para componentes @ui padronizados",
                    "As abas de Tags e Leitor NFC usavam estilos antigos de formulário e a aba Novidades usava seletor nativo e data em fuso UTC.",
                    "Todas as abas de Administração usam Card, FormSection, FormGrid e Select padronizados, com datas em DD/MM/AAAA no fuso local."),
                new NovidadeSeedItem(CategoriaNovidade.Correcao,
                    "Ações de exclusão e revogação em Administração restritas a Administrador e datas pt-BR no Crachá Público",
                    "Botões de exclusão em Obras, Controle de Acesso, Tags, Leitores de Digital, Destinatários e Novidades apareciam sem checagem de perfil no frontend, e o Crachá Público exibia datas em AAAA-MM-DD.",
                    "Apenas Administradores visualizam botões de exclusão/revogação e o Crachá Público exibe datas em DD/MM/AAAA com linguagem positiva."),
            }),
        new(
            Versao: "5.183.0",
            Titulo: "Enquadramento e endereço da obra centralizados no cadastro",
            DataPublicacao: new DateTime(2026, 11, 18, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "CEP, CNAE e Grau de Risco (NR-04) centralizados em Administração › Obras e edição de CNPJ liberada",
                    "CEP, CNAE e Grau de Risco ficavam restritos ao passo 4 do PGR, o CNPJ não podia ser editado depois da criação da obra e o campo Cliente aparecia sem necessidade.",
                    "O cadastro e a edição da obra concentram CNPJ, CEP, CNAE e Grau de Risco (sem Cliente), migrando automaticamente os dados já informados em PGRs e dimensionamentos de CIPA."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "PGR, Ordem de Serviço, Escopo do PCMSO e CIPA puxam os dados direto da Obra",
                    "O técnico precisava repetir CNAE, Grau de Risco, CEP e CREA no card complementar do PGR, e a OS e o Escopo do PCMSO não traziam esse enquadramento.",
                    "O passo 4 do PGR ficou mais enxuto (usando o CREA de Quem assina), a OS e o Escopo do PCMSO exibem CNAE, Grau de Risco e CEP da obra, e o dimensionamento da CIPA já abre pré-preenchido."),
            }),
        new(
            Versao: "5.185.0",
            Titulo: "Fardamento Auxiliar de Serviços no catálogo de uniformes",
            DataPublicacao: new DateTime(2026, 11, 18, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Fardamento Auxiliar de Serviços Manga Longa disponível como modelo visual, nas cores Marsala e Cinza claro",
                    "O fardamento das equipes de limpeza e apoio não tinha um modelo visual AAHBRANT no catálogo de uniformes.",
                    "Ao cadastrar a peça, escolha o modelo Fardamento Auxiliar de Serviços (Marsala ou Cinza claro) e a foto da frente aparece automaticamente."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Ampliar a foto de um uniforme agora mostra a ficha original completa",
                    "Ao clicar em Ampliar, aparecia apenas o recorte da frente da peça.",
                    "Ao clicar em Ampliar, a ficha original do modelo abre inteira, sem cortes, com frente, costas e detalhes."),
            }),
        new(
            Versao: "5.186.0",
            Titulo: "Documento finalizado abre direto em PDF nas listas",
            DataPublicacao: new DateTime(2026, 11, 18, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Clique na linha de um documento finalizado e veja o PDF na hora",
                    "Nas listas de Ocorrências, Inspeções, APR, PT, DDS e CIPA, clicar na linha sempre abria a tela de preenchimento, mesmo com o documento já finalizado.",
                    "Documento finalizado (ocorrência concluída, inspeção concluída, APR aprovada, PT autorizada, semana de DDS concluída, ata registrada) abre o PDF ao clicar na linha. A tela de detalhe continua no botão Abrir de cada linha, e documento em preenchimento segue abrindo a tela de preencher."),
            }),
        new(
            Versao: "5.187.0",
            Titulo: "SST IA: tire dúvidas do G-SST em qualquer tela, escrevendo ou falando",
            DataPublicacao: new DateTime(2026, 11, 18, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Botão SST IA no canto da tela responde dúvidas sobre o uso do G-SST com base nas NRs",
                    "Para tirar uma dúvida era preciso sair da tela e abrir um chamado no Suporte IA, que só registrava o pedido.",
                    "O botão SST IA aparece em todas as telas: pergunte como usar uma tela, o que significa uma mensagem ou o que a NR pede, e a resposta chega na hora. Se não resolver, o chamado já sai preenchido com a conversa."),
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Pergunte falando e ouça a resposta",
                    "As dúvidas só podiam ser digitadas.",
                    "Toque no microfone e fale: a resposta é lida em voz alta pela voz do próprio aparelho. Cada resposta tem o botão Ouvir, e o botão Voz no topo do painel liga ou desliga a leitura."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Suporte IA passa a se chamar SST IA, com um botão discreto que não cobre a tela",
                    "O item se chamava Suporte IA e ficava só no menu lateral.",
                    "O item do menu lateral virou SST IA. O botão flutuante encolhe depois de alguns segundos, sobe acima de barras fixas, some quando abre uma janela e pode ser escondido até o dia seguinte em Esconder por hoje."),
            }),
        new(
            Versao: "5.188.0",
            Titulo: "Reconhecimento facial mais estável nas assinaturas e na fila do DDS",
            DataPublicacao: new DateTime(2026, 11, 19, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Correcao,
                    "Facial não fica mais indisponível pela manhã",
                    "Em alguns dias, a assinatura pelo rosto mostrava \"O reconhecimento facial está indisponível no momento\" logo cedo, e era preciso usar a digital.",
                    "Uma rotina noturna do sistema refazia o cadastro facial das obras sem necessidade e podia deixar o reconhecimento parado. Ela foi corrigida, e, se o reconhecimento da obra não estiver pronto, o sistema o prepara na hora e conclui a assinatura."),
                new NovidadeSeedItem(CategoriaNovidade.Correcao,
                    "Fila facial do DDS deixa de confundir a pessoa com ela mesma",
                    "A fila facial recusava algumas pessoas com \"Rosto parecido com o de outra pessoa\", mesmo de frente para a câmera.",
                    "Cadastros repetidos da mesma pessoa não são mais tratados como outra pessoa, e a presença é confirmada normalmente. Rostos realmente parecidos com o de um colega continuam pedindo a digital."),
            }),
        new(
            Versao: "5.189.0",
            Titulo: "Inspeções: 2 fotos obrigatórias em cada item",
            DataPublicacao: new DateTime(2026, 11, 19, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Toda inspeção agora exige 2 fotos em cada item do checklist",
                    "A foto variava conforme o tipo: no tema era 1 foto por item, no veículo só no item Não conforme e nas demais só em alguns itens.",
                    "Em qualquer inspeção, cada item do checklist precisa de 2 fotos, seja Conforme, Não conforme ou Não aplicável. A inspeção só pode ser finalizada com as 2 fotos de todos os itens."),
            }),
        new(
            Versao: "5.190.0",
            Titulo: "SST IA com voz natural e painel que pode ser ampliado",
            DataPublicacao: new DateTime(2026, 11, 19, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "O botão Ouvir do SST IA agora lê a resposta com uma voz natural",
                    "A resposta era lida pela voz instalada no aparelho, que no Teams soava robótica.",
                    "A resposta é lida por uma voz natural em português do Brasil, igual no computador, no celular e no tablet. Se a voz natural não estiver disponível, a leitura continua com a voz do aparelho."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Botão Ampliar deixa o painel do SST IA maior no computador",
                    "O painel do SST IA tinha tamanho fixo e as respostas longas ficavam apertadas.",
                    "O botão de setas no topo do painel amplia a conversa para quase toda a altura da tela, e um novo clique volta ao tamanho normal. O sistema lembra a escolha. No celular o painel continua em tela cheia."),
            }),
        new(
            Versao: "5.191.0",
            Titulo: "Fotos da ocorrência por arquivo e acesso dos técnicos ao detalhe",
            DataPublicacao: new DateTime(2026, 11, 19, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Fotos do local da ocorrência também podem ser enviadas de arquivo",
                    "As três fotos do local só podiam ser tiradas pela câmera do sistema, mesmo quando a foto do acidente tinha sido feita no celular de outra pessoa.",
                    "A câmera ganhou o botão Escolher arquivo. A foto entra com o selo Enviada de arquivo, com data e GPS lidos da própria imagem quando houver, e o relatório de investigação indica a origem."),
                new NovidadeSeedItem(CategoriaNovidade.Correcao,
                    "Detalhe da ocorrência abre para todos os perfis com acesso a ela",
                    "Quem não tinha permissão de ver usuários recebia erro 403 ao abrir a ocorrência, a não conformidade e outras telas.",
                    "A tela abre normalmente; só a lista de responsáveis fica vazia para quem não tem essa permissão."),
            }),
        new(
            Versao: "5.192.0",
            Titulo: "Coluna da direita dos detalhes não corta mais os cards",
            DataPublicacao: new DateTime(2026, 11, 23, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Correcao,
                    "Resumo e Ações disponíveis aparecem inteiros na coluna da direita",
                    "No computador, quando a coluna da direita tinha muito conteúdo (ex.: ocorrência com óbito), os cards Resumo e Ações disponíveis ficavam espremidos e cortados, sem como ver o resto.",
                    "Os cards mantêm o tamanho e a coluna da direita rola quando passa da altura da tela."),
            }),
        new(
            Versao: "5.193.0",
            Titulo: "PGR: resumo por função",
            DataPublicacao: new DateTime(2026, 11, 23, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Veja os riscos, EPIs e treinamentos de cada função do PGR",
                    "O PGR mostrava os riscos só por GHE. Para saber o que uma função tinha, era preciso procurar o GHE dela, e quem estava em vários GHEs (como o Ajudante Geral) não tinha a soma em lugar nenhum.",
                    "No gerador do PGR (passo 4, botão Por função) e no PGR aprovado (aba Por função), cada função mostra seus riscos do mais alto para o mais baixo, os EPIs das medidas e os treinamentos pelas regras Risco → NR. Risco sem medida de prevenção aparece em destaque, com o GHE para corrigir."),
            }),
        new(
            Versao: "5.194.0",
            Titulo: "PGR: o que falta aparece antes de enviar",
            DataPublicacao: new DateTime(2026, 11, 23, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Correcao,
                    "O PGR só vai para aprovação sem pendências",
                    "O PGR podia ser enviado com itens faltando (por exemplo, ação do plano sem responsável) e o engenheiro só via os erros ao tentar assinar.",
                    "No passo 4, o cartão Antes de enviar para aprovação lista o que falta, e o botão de enviar só libera com a lista vazia. Salvar e conferir atualiza a lista."),
            }),
        new(
            Versao: "5.195.0",
            Titulo: "Relatório de investigação mostra quem assinou",
            DataPublicacao: new DateTime(2026, 11, 23, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Correcao,
                    "A assinatura da ocorrência aparece no PDF",
                    "Depois de assinar a ocorrência, o relatório de investigação continuava com as linhas de assinatura em branco na seção Responsáveis pela investigação.",
                    "Quem assinou aparece com o selo Assinado digitalmente, nome, função, data e forma de assinatura. A linha do engenheiro continua para assinatura à mão."),
            }),
        new(
            Versao: "5.196.0",
            Titulo: "Relatório de investigação com certificado de assinaturas",
            DataPublicacao: new DateTime(2026, 11, 23, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Certificado de assinaturas no relatório da ocorrência",
                    "O relatório de investigação mostrava quem assinou, mas sem as evidências da assinatura, diferente de DDS, APR, PT e Inspeção.",
                    "Depois de assinada, a ocorrência sai com o Certificado de Assinaturas Eletrônicas no fim do PDF: método, data, local, foto ou digital de cada assinatura e o QR Code de validação."),
            }),
        new(
            Versao: "5.197.0",
            Titulo: "Ocorrência assinada pelo técnico e pelo engenheiro",
            DataPublicacao: new DateTime(2026, 11, 23, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "O engenheiro de segurança também assina a ocorrência",
                    "A ocorrência concluída era assinada só por uma pessoa, e a linha do engenheiro no relatório ficava em branco.",
                    "A faixa de assinatura agora tem dois botões: Assinar como técnico, por digital ou facial, e Assinar como engenheiro, com o login do Teams. A ocorrência só fecha com as duas assinaturas, e o relatório mostra cada uma no seu lado."),
            }),
        new(
            Versao: "5.198.0",
            Titulo: "EAP grande lida pela IA no gerador de PGR",
            DataPublicacao: new DateTime(2026, 11, 25, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Correcao,
                    "Ler EAP com IA funciona com EAP grande",
                    "Ao enviar uma EAP extensa (como o PDF da Ponte Rio Cuiabá) e clicar em Ler EAP com IA, aparecia \"Ocorreu um erro inesperado\".",
                    "A IA agora lê a EAP em partes e junta os itens na ordem original. Se um documento ainda passar do limite da IA, a tela explica o motivo e pede para dividir o arquivo."),
            }),
        new(
            Versao: "5.199.0",
            Titulo: "Listas com visual novo, filtros rápidos e busca",
            DataPublicacao: new DateTime(2026, 11, 25, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Todas as listas do sistema ficaram mais fáceis de ler",
                    "As linhas eram cartões separados, sem destaque da linha sob o mouse, e as ações ficavam soltas em vários círculos.",
                    "As linhas ganharam divisórias leves, um destaque que acompanha o mouse, uma faixa colorida com a situação do registro e as ações agrupadas num só bloco."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Entregas de EPI com filtro por situação e busca",
                    "A lista mostrava só o nome do funcionário e do EPI, sem filtro nem busca, e era preciso rolar centenas de entregas para achar uma.",
                    "Cada entrega mostra matrícula, função, CA e uma barra do prazo de validade. Os filtros Válidas, Vencem em breve, Vencidas e Devolvidas trazem a contagem, e a busca acha funcionário, EPI ou CA."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Turmas de treinamento com presença e fotos de relance",
                    "A data da turma aparecia como 2026-09-04 e presença e fotos eram só números, como 0/7 e 0/3.",
                    "A data aparece como 04/09/2026, a norma do curso ganha um selo, a presença vira um anel de progresso e as fotos viram três pontos. Há filtro por situação e busca por curso, obra ou certificado."),
            }),
        new(
            Versao: "5.200.0",
            Titulo: "Foto do funcionário nas Entregas de EPI",
            DataPublicacao: new DateTime(2026, 11, 25, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Entregas de EPI mostram a foto do cadastro do funcionário",
                    "A lista de entregas mostrava só as iniciais do funcionário.",
                    "Quem tem foto no cadastro aparece com a foto, como na tela de Pessoas. Quem ainda não tem continua com as iniciais."),
            }),
        new(
            Versao: "5.201.0",
            Titulo: "Escolha de pessoas mais rápida e com foto",
            DataPublicacao: new DateTime(2026, 11, 25, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Responsáveis, participantes, envolvidos e inscritos escolhidos numa lista nova",
                    "A lista mostrava até 202 nomes em três colunas, só com o nome, sem mostrar quem já estava marcado e com um Marcar todos que marcava todo mundo.",
                    "Cada pessoa aparece com foto, matrícula e função, em ordem alfabética. Os escolhidos ficam no topo com um × para tirar, e há filtros de um toque por obra, equipe e função. Vale para APR, PT, Turmas, Acidentes e CIPA."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "APR e PT começam só com quem é da obra da atividade",
                    "Apareciam funcionários de todas as obras.",
                    "Escolhida a atividade, a lista mostra só quem é daquela obra. Para ver os outros, é só desligar o filtro Só desta obra. Na APR, Salvar como equipe fica junto dos escolhidos."),
            }),
        new(
            Versao: "5.202.0",
            Titulo: "OS do técnico de segurança válida com a assinatura dele",
            DataPublicacao: new DateTime(2026, 11, 27, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Correcao,
                    "Ordem de Serviço de técnico ou engenheiro de segurança não fica mais esperando outro técnico",
                    "A OS do próprio técnico de segurança ficava em Aguardando técnico mesmo depois de ele assinar, porque o dono da OS não podia assinar como técnico.",
                    "Quando a OS é de um técnico ou engenheiro de segurança, a assinatura dele por digital ou reconhecimento facial já deixa a OS válida."),
            }),
        new(
            Versao: "5.203.0",
            Titulo: "Inspeções, DDS, APR e PT com listas mais úteis",
            DataPublicacao: new DateTime(2026, 11, 25, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "APR e PT abrem direto na lista",
                    "O formulário de nova APR e de nova PT ficava sempre aberto, com a lista de todas as pessoas, e a lista só aparecia no fim da página.",
                    "O formulário abre pelo botão \"Nova APR\" ou \"Nova PT\". A lista aparece logo no topo, com filtros por situação e busca."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Ação principal em cada linha",
                    "Cada linha tinha só o botão \"Abrir\", e era preciso entrar no registro para saber o que fazer.",
                    "A linha mostra a próxima ação: \"Continuar\" no que está em andamento, \"Aprovar\" na APR aguardando aprovação e \"PDF\" no que já foi concluído."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Avisos do que está pendente",
                    "Pendências como inspeção parada, semana de DDS não concluída ou PT sem horário só apareciam abrindo cada registro.",
                    "A lista avisa: inspeção em andamento há mais de 30 dias, \"tudo respondido, falta concluir\", semana de DDS que passou sem concluir, APR sem validade ou sem elaborador e PT sem horário ou sem responsável."),
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Aviso da semana atual no DDS",
                    "Não havia aviso quando a obra ainda não tinha aberto o DDS da semana.",
                    "O topo da tela de DDS mostra as obras sem a semana atual aberta, com o botão \"Abrir semana atual\". Os dias da semana viram quadradinhos de segunda a sexta."),
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "PT em vigor hoje",
                    "Para saber quais Permissões de Trabalho valiam no dia, era preciso conferir uma por uma.",
                    "Um filtro mostra as PTs autorizadas que estão em vigor hoje, com o horário de cada uma."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Inspeções: lista primeiro e temas compactos",
                    "A lista de inspeções ficava abaixo de 17 cartões grandes, a maioria com \"0 itens cadastrados\".",
                    "A lista vem primeiro. Alojamento e Veículos mostram a situação das inspeções, e os temas viram cartões compactos com aviso de item vencendo ou fora do prazo."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Foto do responsável nas listas",
                    "As listas de Inspeções, DDS, APR e PT mostravam só o nome do responsável.",
                    "Aparece a foto do cadastro do funcionário, como nas Entregas de EPI. Sem foto, ficam as iniciais."),
            }),
        new(
            Versao: "5.204.0",
            Titulo: "Boas festas! Decoração de Natal na Início",
            DataPublicacao: new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Decoração de Natal na tela Início",
                    "A tela Início não tinha nenhuma decoração de fim de ano.",
                    "De 1º a 26 de dezembro, uma bola de Natal fica pendurada no card \"Aptos para o campo\" e cai neve na tela por alguns segundos ao abrir. Passe o mouse ou clique na bola para ela balançar."),
            }),
        new(
            Versao: "5.205.0",
            Titulo: "CNO da obra e PGR com quadros separados",
            DataPublicacao: new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Cadastro da obra com o CNO (Receita Federal)",
                    "O número do CNO da obra não tinha onde ser registrado.",
                    "Em Obras, o cadastro ganhou o campo \"CNO\", ao lado de CNAE e grau de risco. O número sai no PGR."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Identificação do PGR em quadros separados",
                    "O PGR juntava obra, vigência e responsável técnico num só bloco.",
                    "O PDF do PGR mostra três quadros: identificação da obra, vigência e responsável pela elaboração."),
            }),
        new(
            Versao: "5.206.0",
            Titulo: "PCMSO avisa quando o PGR é revisado",
            DataPublicacao: new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Revisão do PGR mostra o que muda para o PCMSO",
                    "Depois de revisar o PGR, era preciso comparar os documentos à mão para saber se o PCMSO precisava de revisão.",
                    "A cada revisão do PGR o sistema compara com a anterior e lista o que entra no PCMSO: funções que entraram ou saíram, riscos novos, retirados ou com nível diferente e atividades críticas. Se mudou algo, o PCMSO fica com \"Revisão pendente\"."),
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Parecer da IA sobre a revisão do PCMSO",
                    null,
                    "A IA compara as mudanças com o quadro de exames atual e diz se o PCMSO precisa ser revisado, com o motivo. Ela não define exames nem fecha a pendência: a pendência termina com uma nova revisão do PCMSO ou com a confirmação do Engenheiro de Segurança."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "PGR × PCMSO dentro do próprio PCMSO",
                    "A comparação entre PGR e PCMSO ficava numa sub-aba separada em Saúde Ocupacional.",
                    "Cada PCMSO tem a aba \"PGR × PCMSO\", com as mudanças da última revisão do PGR e as outras divergências de hoje, sem repetir item. A sub-aba antiga saiu do menu."),
            }),
        new(
            Versao: "5.207.0",
            Titulo: "Capacetes do padrão de cores, com a foto oficial",
            DataPublicacao: new DateTime(2026, 12, 3, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Padrão de cores do capacete com 8 cores",
                    "O padrão tinha 6 cores, e operadores, visitantes e sinaleiros ficavam misturados em grupos que não correspondiam à tabela da empresa.",
                    "Branco (gestão e liderança), Amarelo (produção e execução), Azul (eletricistas), Marrom (motoristas, operadores e manutenção), Verde (SST, qualidade, meio ambiente e social), Vermelho (saúde e emergência), Laranja (sinaleiros) e Cinza (visitantes). A sugestão de cor por função e a leitura das câmeras seguem a nova tabela."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Catálogo de EPI com a foto oficial do capacete",
                    "Cada obra cadastrava o capacete com uma foto diferente, ou sem foto.",
                    "Todo item chamado \"Capacete <cor>\" usa a foto oficial daquela cor, com a logo AAHBRANT, em todas as obras."),
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Capacetes sugeridos para cada função, para aprovar",
                    "O capacete de cada função era ligado na matriz de EPI um por um.",
                    "Na Matriz de EPI, o sistema sugere o capacete da cor de cada função. O técnico ou o engenheiro de segurança aprova ou recusa, e aprovar já liga o capacete à função."),
            }),
        new(
            Versao: "5.208.0",
            Titulo: "Obras novas do G-NESIS aparecem para você decidir",
            DataPublicacao: new DateTime(2026, 12, 4, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Nova aba \"Obras novas do G-NESIS\" em Administração > Integrações",
                    "Uma obra nova no G-NESIS precisava ser cadastrada à mão no SST e ligada ao G-SUPRI em outra tela.",
                    "Toda obra nova do G-NESIS aparece uma única vez, aguardando a sua decisão. \"Ativar como obra\" cria a obra no SST com código, nome e endereço do G-NESIS e já a liga ao G-SUPRI. \"Não é obra\" tira o item da lista sem apagar nada, e dá para desfazer."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Obras arquivadas e de teste já chegam como \"Não é obra\"",
                    "Centros de custo arquivados ou de teste do G-NESIS apareciam misturados com as obras reais.",
                    "Os arquivados no G-NESIS e os que têm \"teste\" no nome já vêm marcados como \"Não é obra\". Matriz e Filiais ganham a etiqueta \"parece administrativo\" para você marcar com um clique."),
            }),
        new(
            Versao: "5.209.0",
            Titulo: "Aviso quando uma obra ativa é arquivada no G-NESIS",
            DataPublicacao: new DateTime(2026, 12, 5, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Obras arquivadas no G-NESIS ganham aviso em Administração > Integrações",
                    "Se uma obra ativa fosse arquivada no G-NESIS, o SST não percebia e ela continuava aparecendo como em andamento.",
                    "A aba \"Obras novas do G-NESIS\" agora mostra um aviso com o código e o nome da obra arquivada. Nada é desligado sozinho: você confere se a obra terminou e ajusta o status no cadastro."),
            }),
        new(
            Versao: "5.210.0",
            Titulo: "Recebimentos do G-NESIS: achar EPI, uniforme e EPC com menos trabalho",
            DataPublicacao: new DateTime(2026, 12, 5, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Itens comprados sem código também aparecem para vínculo",
                    "Um capacete comprado como item avulso, sem código de insumo no G-NESIS, ficava de fora do SST.",
                    "Se a descrição indicar EPI, uniforme ou EPC, o item aparece em Administração > Integrações > G-SUPRI para você vincular, e o mesmo item das próximas compras já vem reconhecido."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Ao vincular um material, o destino já vem sugerido",
                    "Era preciso escolher à mão se o material era EPI, EPC ou uniforme.",
                    "O botão \"Vincular material\" sugere o destino e o produto do catálogo pela descrição. Você confere e salva. Itens de obra com nome parecido, como bota-fora e luva de PVC, deixam de aparecer."),
            }),
        new(
            Versao: "5.211.0",
            Titulo: "Material recebido pede a sua confirmação ao entrar no sistema",
            DataPublicacao: new DateTime(2026, 12, 5, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Pop-up \"Material recebido para confirmar\" para o técnico de segurança da obra",
                    "Material novo vindo do G-NESIS precisava ser vinculado pela administração, em outra tela, antes de entrar no estoque.",
                    "Ao entrar no sistema, o técnico da obra vê o material recebido, com o destino já sugerido (EPI, EPC ou uniforme). Ele confere e confirma, e o material entra no estoque na hora. Depois da primeira confirmação, as próximas compras desse produto entram sozinhas. Se ninguém confirmar em 2 dias, a administração passa a ver o aviso."),
            }),
        new(
            Versao: "5.212.0",
            Titulo: "Documentos em PDF no padrão SGI da AAHBRANT",
            DataPublicacao: new DateTime(2026, 12, 6, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Cabeçalho e rodapé institucionais nos documentos gerados",
                    "Cada PDF do G-SST tinha um cabeçalho e um rodapé diferentes, fora do Manual de Padronização Documental do SGI.",
                    "Inspeções, APR, PT, DDS, OS, ficha de EPI, CIPA, treinamentos e demais documentos saem com o cabeçalho do SGI (logo, código, data, página, unidade, área e revisão), o rodapé \"Propriedade da AAHBRANT\" e a fonte Montserrat. O PGR continua com o layout próprio."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Relatório de inspeção mais claro",
                    "Os itens apareciam numa tabela e de novo em blocos, com fotos \"antes\" e \"depois\".",
                    "Cada item aparece uma vez só, com a situação destacada em cor e as duas fotos obrigatórias logo abaixo."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "DDS diário passa a se chamar Lista de Presença DDS",
                    "O PDF do DDS diário se chamava \"DDS — Diálogo Diário de Segurança\".",
                    "O título do PDF agora é \"Lista de Presença DDS\". O DDS semanal sai como \"Registro Semanal de DDS\"."),
            }),
        new(
            Versao: "5.213.0",
            Titulo: "EPI a caminho: pedidos do G-NESIS no estoque da obra",
            DataPublicacao: new DateTime(2026, 12, 6, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Veja o EPI, EPC e uniforme que está a caminho da obra",
                    "Não dava para saber, pelo G-SST, se já havia reposição comprada nem quando ela chegaria.",
                    "Em EPI > Estoque, a seção \"A caminho\" mostra os pedidos em entrega no G-NESIS: quanto falta chegar, o prazo, se está atrasado, quantas vezes o prazo foi adiado e o fornecedor. A lista vem ordenada por risco e é atualizada a cada 15 minutos. Preços não aparecem."),
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Alerta de EPI abaixo do mínimo sem reposição prevista",
                    "Um EPI abaixo do mínimo sem nenhum pedido feito só era percebido quando faltava.",
                    "No topo do estoque aparece a lista dos EPIs abaixo do mínimo que não têm pedido a caminho, com quantos dias o estoque ainda dura. O botão \"Avisar compras\" abre a solicitação de reposição."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Quantos dias o estoque dura",
                    "O estoque mostrava só a quantidade, sem dizer se aguentaria até o pedido chegar.",
                    "Cada item a caminho mostra por quantos dias o estoque atual dura, pela média de entregas dos últimos 90 dias, e avisa quando ele acaba antes do material chegar."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Pop-up de material recebido mostra o prazo do pedido",
                    "Ao confirmar o material recebido, o técnico não via de qual pedido ele veio.",
                    "O pop-up mostra o pedido de origem, a data prevista e se o material chegou antes, no dia ou depois do prazo."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Estoque de EPI sem campos para digitar",
                    "Era preciso escolher a obra e digitar o prazo de reposição, e o mínimo dos EPIs só era definido clicando em \"Aplicar sugestões\".",
                    "A tela abre na sua obra. O prazo de reposição passa a ser calculado sozinho, pelo tempo entre a ordem de compra e o recebimento dos pedidos da obra no G-NESIS (até lá, 15 dias). O EPI sem mínimo recebe a sugestão automaticamente, e um mínimo ajustado à mão nunca é trocado. Só a busca continua como campo."),
            }),
        new(
            Versao: "5.214.0",
            Titulo: "Prazo de reposição padrão em Administração",
            DataPublicacao: new DateTime(2026, 12, 6, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Ajuste o prazo de reposição padrão sem depender de atualização do sistema",
                    "As obras sem histórico de pedidos no G-NESIS usavam sempre 15 dias, valor fixo no sistema.",
                    "Em Administração > Integrações > Prazo de reposição, o Administrador define o prazo padrão em dias. Ele vale na hora para as obras sem histórico, e a mesma tela mostra o prazo de cada obra, se é calculado ou padrão e quantos pedidos foram medidos."),
            }),
        new(
            Versao: "5.215.0",
            Titulo: "Relatório de Registro de Ocorrência e evidência no plano de ação",
            DataPublicacao: new DateTime(2026, 12, 8, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Aba Relatório de Registro de Ocorrência",
                    "Um fato ocorrido fora da obra, nas proximidades, com pessoa sem vínculo, era lançado como acidente e zerava os dias sem acidente da obra.",
                    "Em Ocorrências, a nova aba Relatório de Registro de Ocorrência guarda esses registros. Eles não entram nos dias sem acidente nem em nenhum indicador, e o PDF sai com o título próprio, sem CAT, afastamento ou análise de causas."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Plano de ação com a prova da conclusão",
                    "A ação aparecia como concluída sem mostrar qual inspeção ou DDS a resolveu.",
                    "Na linha da ação, use Selecionar inspeção ou Selecionar DDS: só entram documentos finalizados e assinados da obra. A linha mostra o documento com o botão Abrir, e o PDF da ocorrência traz cada um completo como anexo."),
            }),
        new(
            Versao: "5.216.0",
            Titulo: "Funções padrão do PGR e CBO de cada colaborador",
            DataPublicacao: new DateTime(2026, 12, 8, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "CBO de cada colaborador ao lado da função",
                    "A mesma função aparecia com nomes diferentes em cada obra (vários tipos de Motorista), e o CBO era um só por função.",
                    "A função agora tem um nome só em todas as obras, como Motorista. O CBO do cargo de cada pessoa vem do G-RH, aparece numa etiqueta no perfil e na lista de colaboradores e sai na OS, na Ficha de EPI, no certificado e na ata."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Só funções do PGR nas obras com PGR",
                    "A sincronização com o G-RH criava funções novas quando o cargo não existia no PGR.",
                    "Nas obras com PGR, o cargo do G-RH entra pelo nome padrão da função. Se o cargo não existir no PGR, nenhuma função é criada: quem já está cadastrado mantém a função atual, e quem é novo só entra depois que o RH ajustar o cargo."),
            }),
        new(
            Versao: "5.217.0",
            Titulo: "Contatos da obra e envio da ocorrência",
            DataPublicacao: new DateTime(2026, 12, 9, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Contatos e envios em cada obra",
                    "A obra não tinha contatos cadastrados para receber documentos.",
                    "Em Obras › Editar há a aba Contatos e envios, com quatro contatos fixos: Gestor, Engenheiro, Encarregado e Cliente/Fiscal. Cada um tem e-mail, WhatsApp, canal preferido, o que recebe e um substituto."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Enviar ocorrência concluída",
                    "O relatório da ocorrência era baixado e encaminhado por fora do sistema.",
                    "Na ocorrência concluída, o botão Enviar ocorrência mostra a prévia com os contatos da obra já marcados e manda o PDF por e-mail. O histórico de envios fica registrado. O envio por WhatsApp chega em breve."),
            }),
        new(
            Versao: "5.218.0",
            Titulo: "Foto da galeria na inspeção",
            DataPublicacao: new DateTime(2026, 12, 9, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Inspeção aceita foto da galeria",
                    "A foto dos itens da inspeção só podia ser tirada na hora pela câmera do sistema.",
                    "Agora também dá para escolher uma foto da galeria ou de um arquivo, como já acontece nas ocorrências. A foto entra com o selo Enviada de arquivo, com data e localização lidas do próprio arquivo quando existirem."),
            }),
        new(
            Versao: "5.219.0",
            Titulo: "Novo ícone do G-SST",
            DataPublicacao: new DateTime(2026, 12, 9, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Ícone no padrão dos sistemas AAHBRANT",
                    "O ícone do app era só o colete, diferente dos outros sistemas da AAHBRANT.",
                    "Agora o G-SST usa o A da AAHBRANT em dourado sobre fundo verde, com o colete refletivo no selo, no mesmo padrão do G-QUALI e do Comunicados. Vale na aba do navegador, no atalho do celular e no WhatsApp oficial."),
            }),
        new(
            Versao: "5.220.0",
            Titulo: "Prazo da CAT na ocorrência",
            DataPublicacao: new DateTime(2026, 12, 9, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Prazo da CAT com contagem e aviso",
                    "A CAT era só um campo de texto, sem prazo nem aviso.",
                    "No acidente com funcionário, o bloco CAT mostra até quando emitir e quantos dias faltam. O Motor de Alertas avisa enquanto a CAT não for registrada, e a lista de ocorrências ganhou a coluna CAT."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Registrar CAT emitida com comprovante",
                    "Não havia onde guardar a data de emissão nem o comprovante da CAT.",
                    "Use Registrar CAT emitida para informar número, data, tipo e o PDF do comprovante. Se o prazo já passou, o motivo do atraso é pedido. A investigação só é finalizada depois da CAT registrada."),
            }),
        new(
            Versao: "5.221.0",
            Titulo: "Revisar registro da ocorrência",
            DataPublicacao: new DateTime(2026, 12, 9, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Revisão do texto antes da assinatura",
                    "A descrição e a conclusão da ocorrência não podiam ser corrigidas pela tela, e uma alteração não deixava registro do texto anterior.",
                    "O administrador tem o botão Revisar registro enquanto a ocorrência não estiver assinada. O motivo é obrigatório e o histórico mostra o texto antes e depois. Depois de assinada, a ocorrência não pode mais ser alterada."),
            }),
        new(
            Versao: "5.222.0",
            Titulo: "Ações do plano mais organizadas",
            DataPublicacao: new DateTime(2026, 12, 9, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Ações do plano com resumo e filtro",
                    "A tabela de ações era apertada, com botões espalhados e textos cortados.",
                    "Agora o plano mostra no topo quantas ações há, quantas foram concluídas, quantas estão fora do prazo e o andamento em %. Dá para filtrar por em andamento ou concluídas. Ação de DDS e a reunião de análise concluem sozinhas; as demais se comprovam pela inspeção."),
            }),
        new(
            Versao: "5.223.0",
            Titulo: "Contatos de segurança e trilha de assinatura",
            DataPublicacao: new DateTime(2026, 12, 9, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Novos contatos na obra",
                    "A aba Contatos e envios não tinha lugar para o Técnico nem para o Engenheiro de segurança, e o Engenheiro não dizia se era de produção ou de segurança.",
                    "A aba agora tem Engenheiro de produção, Engenheiro de segurança e Técnico de segurança. Quem tem perfil de acesso vinculado à obra já aparece sugerido, com nome e e-mail preenchidos; basta informar o WhatsApp e a autorização. O WhatsApp deixou de aparecer como em breve."),
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Trilha de assinatura",
                    "Não dava para saber se o aviso de assinatura no WhatsApp tinha chegado, se a pessoa leu ou se abriu o link.",
                    "Na inspeção, o botão Trilha de assinatura mostra para cada pessoa avisada: enviado, entregue, lido, abriu o link e assinou, com data e hora. Quem ainda não assinou pode receber o aviso de novo pelo botão Reenviar aviso. O aviso de assinatura passa a ir para o Técnico e o Engenheiro de segurança da obra."),
            }),
        new(
            Versao: "5.224.0",
            Titulo: "Sistema com mais vida: animações e tendências",
            DataPublicacao: new DateTime(2026, 12, 10, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Tendência nos cards do Início",
                    "Os cards do Início mostravam só o número de hoje, com um ícone decorativo no canto.",
                    "Obras, Funcionários, EPIs entregues e DDS agora mostram um minigráfico dos últimos 14 dias e se a semana subiu ou desceu, em verde quando a mudança é boa e em vermelho quando é ruim. Passe o mouse no gráfico para ver cada dia."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Relato por voz e leitura com IA",
                    "Enquanto o microfone gravava ou a IA lia um documento, só aparecia um ponto piscando ou um ícone girando.",
                    "O microfone ganhou um brilho que acompanha a sua voz, e a leitura com IA (EAP, PGR, PCMSO, ocorrências e Suporte IA) mostra o documento sendo lido. A EAP agora pode ser arrastada para a tela."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Botões com animação",
                    "Os botões não davam retorno do que estava acontecendo.",
                    "Baixar PDF enche de verde com a porcentagem; o envio da ocorrência é feito arrastando o botão; a lixeira abre a tampa e a linha excluída se desfaz; aprovar o PGR solta confete; a assinatura confirmada desenha o rabisco; o sininho balança com aviso novo; a digital e o rosto mostram a leitura acontecendo."),
            }),
        new(
            Versao: "5.225.0",
            Titulo: "Relato da ocorrência em destaque",
            DataPublicacao: new DateTime(2026, 12, 10, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Relato em card próprio",
                    "O texto do relato aparecia solto no meio da página, sem título.",
                    "Agora o relato fica no card Relato da ocorrência, antes das fotos, com destaque e texto justificado."),
            }),
        new(
            Versao: "5.226.0",
            Titulo: "Assinatura do técnico por reconhecimento facial",
            DataPublicacao: new DateTime(2026, 12, 10, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Fim da assinatura por login",
                    "Em vários documentos o técnico, o engenheiro ou o instrutor assinavam só com um clique, usando o login do sistema, sem comprovar quem estava assinando.",
                    "Na entrega e na devolução de EPI, na entrega de uniforme, no DDS semanal, no engenheiro da ocorrência e no instrutor do certificado, a assinatura agora é por reconhecimento facial. O sistema confere se o rosto é de um Técnico ou Engenheiro de Segurança (ou do instrutor). A inspeção deixou de se assinar sozinha ao finalizar. As assinaturas antigas continuam válidas. O PGR continua com a assinatura atual por enquanto."),
            }),
        new(
            Versao: "5.227.0",
            Titulo: "Documentos anexos na ocorrência",
            DataPublicacao: new DateTime(2026, 12, 10, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Anexar vistorias, atas, laudos e outros documentos",
                    "A ocorrência só aceitava as fotos do local; vistorias, atas e laudos ficavam fora do sistema.",
                    "O bloco Documentos anexos aceita PDF, imagem, Word e Excel de até 20 MB, com tipo, quem anexou e data. Antes da assinatura dá para remover; depois, só acrescentar com motivo, marcado como Após a assinatura. Cada anexo guarda o código SHA-256 e a lista sai no PDF da ocorrência."),
            }),
        new(
            Versao: "5.228.0",
            Titulo: "Enviar ocorrência para assinatura no WhatsApp",
            DataPublicacao: new DateTime(2026, 12, 10, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Assinatura pelo WhatsApp na ocorrência",
                    "Para o engenheiro ou o técnico de segurança assinar a ocorrência, era preciso avisá-lo por fora do sistema.",
                    "A faixa de assinatura da ocorrência ganhou o botão verde Enviar para assinatura no WhatsApp. Você escolhe o técnico ou o engenheiro de segurança cadastrado em Contatos da obra e ele recebe o aviso oficial da AAHBRANT com o botão Assinar documento, que abre a ocorrência. O envio aparece no Histórico de envios."),
            }),
        new(
            Versao: "5.229.0",
            Titulo: "WhatsApp no perfil do usuário e canal principal",
            DataPublicacao: new DateTime(2026, 12, 10, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "WhatsApp fica no perfil de cada usuário",
                    "O número do técnico e do engenheiro era cadastrado de novo numa aba de contatos da obra, repetindo nome e e-mail que já estavam no perfil.",
                    "Em Administração › Acesso & Auditoria, ao editar um usuário, há o campo WhatsApp e a autorização LGPD. A aba Contatos da obra saiu. Recebem só usuários do sistema (administrativo, técnico e engenheiro), nunca funcionário de campo."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "WhatsApp é o canal principal",
                    "Os relatórios saíam primeiro no Telegram e só a lista de presença ia ao WhatsApp.",
                    "Lista de presença, boletim semanal e ocorrência vão primeiro ao WhatsApp dos destinatários com número e autorização no perfil, depois sininho e Telegram. Pedido de assinatura e envio de ocorrência também usam o WhatsApp do perfil."),
            }),
        new(
            Versao: "5.230.0",
            Titulo: "Envios agendados: ligar, desligar e pausar",
            DataPublicacao: new DateTime(2026, 12, 10, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Liga, desliga e pausa dos envios automáticos",
                    "Para parar a lista de presença, o aviso de documentos ou o relatório de assinaturas num feriado era preciso pedir mudança na configuração do servidor.",
                    "Em Administração › Relatórios & Pendências › Envios agendados, cada envio tem o botão Ligado/Desligado e a pausa até uma data, escolhida no mini calendário. O quadro Pausar todos para tudo no recesso e, no dia seguinte ao fim, os envios voltam sozinhos. Fica registrado quem alterou e quando."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Assinaturas pendentes para o técnico da obra",
                    "O relatório de assinaturas pendentes ia só para o administrador.",
                    "Cada técnico ou engenheiro de segurança com WhatsApp e autorização no perfil recebe só as pendências das obras dele; o administrador continua recebendo o total. Começa desligado e é ligado na tela depois que a Meta aprovar o modelo."),
            }),
        new(
            Versao: "5.231.0",
            Titulo: "Enviar teste nos envios agendados",
            DataPublicacao: new DateTime(2026, 12, 10, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Botão Enviar teste",
                    "Para saber se o WhatsApp de alguém estava chegando, era preciso esperar o envio das 08:00 ou incluir a pessoa nos destinatários.",
                    "Em Envios agendados, cada envio de WhatsApp tem o botão Enviar teste. Você escolhe a pessoa (só aparece quem tem WhatsApp e autorização no perfil) e ela recebe na hora o último relatório. Os destinatários não mudam e o teste não entra no histórico."),
            }),
        new(
            Versao: "5.232.0",
            Titulo: "Envios automáticos: tudo numa tela só",
            DataPublicacao: new DateTime(2026, 12, 10, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Destinatários e Envios agendados viraram uma aba só",
                    "Quem recebia ficava numa aba e quando saía ficava em outra, com hora e dias fixos. Itens vencidos, assinaturas e documento para assinar iam pelos perfis, sem ninguém ver quem recebia.",
                    "Em Administração › Relatórios & Pendências › Envios automáticos, cada envio tem liga/desliga, hora, dias da semana, canais, pausa e quem recebe em cada obra, tudo editável. Quem já recebia pelos perfis continua recebendo e agora aparece na tabela."),
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Pausa por obra",
                    "Obra parada ou em férias coletivas continuava recebendo os envios.",
                    "Em cada obra, \"pausar até…\" no calendário: vale só para aquele envio ou, marcando a opção, para todos. No dia seguinte ao fim, volta sozinho."),
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Entregue, lido e aviso de falha",
                    "Não dava para saber se a mensagem do WhatsApp chegou, e uma falha só aparecia olhando a tela.",
                    "Cada envio mostra o último disparo pessoa por pessoa (✓ entregue, ✓✓ lido, ✗ não chegou). Se algo falhar, o Administrador é avisado na hora no sininho e no WhatsApp. O botão \"Ver como chega\" mostra a mensagem sem enviar nada."),
            }),
        new(
            Versao: "5.233.0",
            Titulo: "Entregas de EPI mostram o que falta assinar",
            DataPublicacao: new DateTime(2026, 12, 17, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Falta técnico / Falta funcionário",
                    "Na lista de entregas não dava para ver quem ainda precisava assinar.",
                    "A nova coluna Assinaturas mostra, lado a lado, Falta técnico (abre o reconhecimento facial do técnico) e Falta funcionário (abre a digital ou o rosto). Com as duas feitas, aparece o selo verde Assinado. O filtro Falta assinatura junta as pendências."),
            }),
        new(
            Versao: "5.234.0",
            Titulo: "Analista de Documentação nos Terceirizados",
            DataPublicacao: new DateTime(2026, 12, 18, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Parecer Apta / Não apta da empresa",
                    "Para saber se uma terceirizada podia trabalhar era preciso abrir a empresa e conferir item por item.",
                    "Em Terceirizados › Empresas, o botão Analisar chama o Analista de Documentação (IA), que confere os documentos da empresa e o ASO, os treinamentos e o EPI de cada pessoa. O resultado é Apta ou Não apta, com a lista do que bloqueia e do que é só aviso. Empresa Não apta fica bloqueada; o Administrador pode liberar por exceção, com motivo e prazo."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Empreiteira ou Prestador PJ",
                    "Não havia como separar empreiteira de prestador PJ.",
                    "Cada empresa agora tem o tipo (Empreiteira ou Prestador PJ) e a lista ganhou o filtro Todas, Empreiteiras, Prestador PJ e Não aptas. No prestador PJ, o próprio dono precisa ter ASO."),
            }),
        new(
            Versao: "5.235.0",
            Titulo: "Ficha de EPI mais enxuta",
            DataPublicacao: new DateTime(2026, 12, 18, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Várias entregas por folha",
                    "Com nome de EPI comprido, a ficha saía com uma entrega por folha (52 páginas para um funcionário).",
                    "As entregas agora ficam juntas na mesma folha, a assinatura nunca é cortada entre duas páginas e a coluna Motivo mostra o motivo com a observação logo abaixo."),
                new NovidadeSeedItem(CategoriaNovidade.Correcao,
                    "Nº da lista de NR-06 preenchido",
                    "A cláusula 2 da ficha saía com o nº da lista de presença de NR-06 em branco.",
                    "Quando o certificado não tem número próprio, a ficha usa o número da turma em que o funcionário fez o treinamento."),
            }),
        new(
            Versao: "5.236.0",
            Titulo: "Certificados sem número: a IA lê e sugere",
            DataPublicacao: new DateTime(2026, 12, 18, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Certificados sem número",
                    "Certificado lançado à mão ficava sem número, e a Ficha de EPI saía com o nº da lista de NR-06 em branco.",
                    "Em Treinamentos, um aviso mostra quantos certificados estão sem número. A IA lê o arquivo anexado, sugere o número e confere nome, curso e data com o cadastro. Você confirma um a um ou, nos confiáveis, todos de uma vez. Nada é gravado sem confirmação e fica registrado quem confirmou."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Leitura automática ao anexar",
                    "Era preciso lembrar de digitar o número de cada certificado anexado.",
                    "Ao anexar um certificado sem número, a IA já lê sozinha e deixa a sugestão pronta para conferir. Dá para desligar na própria tela."),
            }),
        new(
            Versao: "5.237.0",
            Titulo: "Obra paralisada fica fora dos indicadores",
            DataPublicacao: new DateTime(2026, 12, 20, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Paralisar e retomar obra",
                    "Para marcar uma obra como parada (recesso, chuva, embargo) bastava trocar o status, sem motivo nem período.",
                    "Na tela de Obras há os botões Paralisar obra e Retomar obra: você informa o motivo, o início e o retorno previsto (com retomada automática, se quiser). O histórico de paralisações fica guardado na obra."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Indicadores sem falsa falta",
                    "Com a obra parada, o sistema continuava cobrando DDS, alertas, pendências e envios como se ela estivesse trabalhando.",
                    "Os dias de obra paralisada saem das médias e indicadores: não contam como falta de DDS, a semana pode ser encerrada, os alertas da obra ficam congelados (exceto ocorrências) e os envios automáticos não saem para ela."),
            }),
        new(
            Versao: "5.239.0",
            Titulo: "PGR pela EAP: o sistema aponta o que falta",
            DataPublicacao: new DateTime(2026, 12, 22, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Conferência de escopo",
                    "O PGR saía só com o que estava no cronograma: apoio, equipamentos, terceiros e alguns serviços ficavam de fora sem aviso.",
                    "Ao conferir a leitura da EAP, envie a proposta, o contrato ou o memorial. O sistema compara e pergunta sobre o que falta, com o trecho do documento. Você responde Incluir ou Não se aplica; sem as respostas, o PGR não segue."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Título não vira atividade",
                    "Títulos da EAP entravam junto com os próprios subitens e sobravam num GHE \"a conferir\".",
                    "Agora só os subitens entram nos GHEs."),
            }),
        new(
            Versao: "5.240.0",
            Titulo: "Exigências da InterCement por obra",
            DataPublicacao: new DateTime(2026, 12, 23, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Envio mensal, documentos e desvios da InterCement",
                    "Os prazos do BancoDoc, a validade de ART, LTCAT e laudos e os desvios notificados pela InterCement eram controlados fora do sistema.",
                    "Em Gestão de SST há a aba Exigências InterCement: envio mensal até o dia 25 com atraso e multa estimada, documentos com validade e aviso, e desvios com prazo de defesa, reincidência e autodeclaração. Só vale para a obra com a opção ligada em Administração › Obras › Editar."),
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Modelos de inspeção da InterCement",
                    "Todas as obras usavam os mesmos checklists de inspeção, sem os itens que a InterCement pede.",
                    "Na obra com a opção InterCement ligada, a inspeção já abre com o checklist adaptado do formulário dela (extintores, andaimes, escavações, munck e outros) e aparecem temas novos, como Tirfor e Máquina de Solda. As outras obras continuam com os modelos atuais."),
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Editar e aprovar o checklist dentro do tema",
                    "Para mudar um checklist era preciso ir ao catálogo, e os itens só entravam no fim da lista.",
                    "Em Inspeções, abra o tema e clique em Editar checklist para mudar, incluir, tirar ou reordenar itens. Temas da InterCement sem formulário recebido ficam como Aguardando aprovação e só podem ser inspecionados depois de aprovados."),
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Itens de inspeção por setor e sala, com QR Code",
                    "O setor e a sala do item iam escritos à mão no nome, sem filtro, e a validade do extintor não tinha onde ser registrada.",
                    "Cada item tem setor e sala e a lista fica separada por setor. O extintor tem cilindro, tipo, capacidade, validade da carga e do teste hidrostático, com aviso antes de vencer. Dá para imprimir etiquetas: ao ler o QR Code com o celular, abre aquele item para inspecionar."),
            }),
        new(
            Versao: "5.241.0",
            Titulo: "Selo de inspeção com QR Code público",
            DataPublicacao: new DateTime(2026, 12, 23, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Selo Liberado, Inspecionado ou Não liberado",
                    "A inspeção concluída não gerava nada para colar no item.",
                    "Depois de assinada, toda inspeção gera o selo para imprimir, em folha A4 adesiva ou etiqueta avulsa, com a logo da obra, o inspetor, o protocolo e a próxima inspeção. Qualquer item não conforme gera Não liberado."),
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "QR Code abre sem login",
                    "O QR Code da etiqueta pedia login e só servia para quem usa o sistema.",
                    "Etiqueta e selo usam o mesmo QR Code. Qualquer pessoa vê a situação atual, as datas e o documento da inspeção, com as fotos e sem a assinatura. O botão Realizar inspeção aparece só para o Técnico de Segurança da obra."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Cadastro de itens só na tela",
                    "O tema de inspeção tinha um botão para cadastrar itens por planilha.",
                    "O item é cadastrado direto na tela e a inspeção segue no checklist digital, com foto."),
            }),
        new(
            Versao: "5.242.0",
            Titulo: "Checklist de inspeção mais fácil no tablet",
            DataPublicacao: new DateTime(2026, 12, 23, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Botões coloridos no lugar das bolinhas",
                    "As respostas eram bolinhas pequenas, difíceis de acertar com o dedo no tablet.",
                    "Conforme, Não conforme e Não aplicável são botões com cor própria. Ao tocar, o escolhido acende e os outros se apagam. Vale para temas, veículos e alojamentos."),
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Andamento e próximo item",
                    "Era preciso rolar a lista inteira para achar o que faltava.",
                    "A barra no topo mostra quantos itens estão prontos e o botão no rodapé leva ao próximo que falta. No fim, ele abre a finalização."),
            }),
        new(
            Versao: "5.243.0",
            Titulo: "PGR compara planilhas grandes com a EAP",
            DataPublicacao: new DateTime(2026, 12, 26, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Melhoria,
                    "Comparação em partes",
                    "Uma planilha de cotação grande dava erro e pedia para dividir o arquivo.",
                    "O sistema divide a comparação sozinho e junta as perguntas repetidas. O arquivo vai inteiro, de uma vez."),
            }),
        new(
            Versao: "5.244.0",
            Titulo: "PFACS da InterCement no sistema",
            DataPublicacao: new DateTime(2026, 12, 30, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "PFACS com os 14 itens do formulário",
                    "O PFACS era preenchido no Word, fora do sistema, sem aviso do que faltava.",
                    "Em Gestão de SST › Exigências InterCement há a aba PFACS. O preenchimento é por passos, com a lista do que falta, os anexos obrigatórios de cada atividade crítica e o PDF na ordem do formulário para assinar. Completar campos traz os dados do PGR, da APR aprovada, da equipe e da matriz de EPI. Só na obra com a opção InterCement ligada."),
            }),
        new(
            Versao: "5.245.0",
            Titulo: "Direito de Recusa da InterCement no sistema",
            DataPublicacao: new DateTime(2026, 12, 31, 0, 0, 0, DateTimeKind.Utc),
            Itens: new[]
            {
                new NovidadeSeedItem(CategoriaNovidade.Novidade,
                    "Direito de Recusa com registro, avaliações e encerramento",
                    "A recusa era registrada em papel, sem controle do que estava parado nem de quem precisava avaliar.",
                    "Em Gestão de SST › Exigências InterCement há a aba Direito de Recusa. O registro passa pela gestão e pela Segurança do Trabalho, e só encerra com o risco controlado. O sistema emite o formulário para assinar, a placa de bloqueio e uma versão sem nomes para o DDS. Só na obra com a opção InterCement ligada."),
            }),
    };

    public static async Task ExecutarAsync(IServiceProvider services, CancellationToken ct = default)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SstDbContext>();

        var versoesExistentes = await db.NovidadesVersao
            .IgnoreQueryFilters()
            .Select(n => n.Versao)
            .ToListAsync(ct);

        foreach (var novidade in Novidades)
        {
            if (versoesExistentes.Contains(novidade.Versao)) continue;

            var entidade = new NovidadeVersao
            {
                Titulo = novidade.Titulo,
                Versao = novidade.Versao,
                DataPublicacao = novidade.DataPublicacao,
            };

            var ordem = 0;
            foreach (var item in novidade.Itens)
            {
                entidade.Itens.Add(new NovidadeVersaoItem
                {
                    Categoria = item.Categoria,
                    Descricao = item.Descricao,
                    Antes = item.Antes,
                    Agora = item.Agora,
                    Ordem = ordem++,
                });
            }

            db.NovidadesVersao.Add(entidade);
        }

        await db.SaveChangesAsync(ct);
    }
}
