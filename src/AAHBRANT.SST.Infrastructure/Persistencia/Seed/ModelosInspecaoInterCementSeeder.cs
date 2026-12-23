using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AAHBRANT.SST.Infrastructure.Persistencia.Seed;

// Checklists adaptados dos formulários da InterCement (contrato 0030846, Anexo I), 23/12/2026. Substituem o modelo geral
// só na obra que segue as exigências da InterCement; nas demais nada muda.
// Um item nosso para cada item do formulário, na mesma ordem. O que falta no formulário e já era cobrado no
// modelo geral vai na seção "Complemento AAHBRANT", separado dos itens da InterCement (decisão do usuário). Os formulários misturam perguntas em que "SIM" é bom e em
// que "SIM" é ruim; aqui todo item é uma afirmação, porque a resposta no G-SST é Conforme / Não conforme.
// Idempotente: checklist InterCement já criado (mesmo com versão nova ou excluído pela tela) não é inserido de novo.
public static class ModelosInspecaoInterCementSeeder
{
    // Dias só vale para tema novo; tema que já existe mantém a periodicidade dele.
    public sealed record Modelo(string Tema, string Codigo, int? Dias, TipoVeiculo? Veiculo, List<(string? Secao, string Descricao)> Itens);

    public const string SecaoComplemento = "Complemento AAHBRANT";

    // Modelo sem itens = formulário citado pela InterCement e não enviado: nasce aguardando aprovação.
    // "@Tema|código|dias|tipo de veículo", "# seção" e "- item".
    private const string Texto = """
        @Extintores|BR-ST-RE-011 v.04||
        # Identificação
        - Extintor mapeado, com TAG, setor e local de instalação corretos
        - Número do cilindro legível e igual ao do controle
        - Tipo e peso ou volume iguais aos do controle
        # Validade
        - Recarga dentro da validade
        - Teste hidrostático dentro da validade
        - Etiqueta de inspeção presente e atualizada
        # Condição
        - Cilindro em bom estado físico
        - Pino (trava) instalado no local correto
        - Lacre na posição correta e sem rompimento
        - Quadro de instruções de operação legível
        - Mangueira e difusor sem entupimento
        - Extintor de CO₂ com perda de peso de no máximo 10%
        # Local
        - Sinalização de piso e de parede presente
        - Acesso livre, sem obstrução
        # Complemento AAHBRANT
        - Manômetro com ponteiro na faixa verde (extintores pressurizados)
        - Agente extintor compatível com a classe de fogo da área (A, B, C)
        - Quantidade e distância conforme a Instrução Técnica do Corpo de Bombeiros
        - Trabalhadores da frente treinados no uso de extintores

        @Andaimes|BR-ST-RE-024 v.05||
        # Montagem
        - Altura de no máximo 4 vezes a menor dimensão da base de apoio
        - Área isolada com cerquite, com distância mínima conforme a altura do trabalho (1 x 1/2)
        - Base de concreto ou apoio rígido (pranchões ou chapa de aço)
        - Piso desnivelado ou irregular compensado com bases ajustáveis ou estrutura auxiliar
        - Andaime ancorado na estrutura ou estaiado com cabos de aço
        - Extremidades dos tubos com 5 a 10 cm para o lado externo
        - Diagonais e contraventamentos em toda a extensão
        - Escada de acesso às plataformas, com proteção contra queda acima de 2 m
        - Sem improvisos (arame, corda ou peças que não são do andaime)
        # Plataforma de trabalho
        - Guarda-corpo a 1,20 m, travessa intermediária a 70 cm e rodapé de 20 cm
        - Plataforma compatível com a atividade
        - Pranchões com no mínimo 3 cm, sem trincas nem pintura, fixados com travessas a cada 1 m
        - Andaime nivelado e no prumo
        # Liberação
        - Placa verde de liberação instalada
        - Escada marinheiro com guarda-corpo a partir de 2 m e 1 m acima do último degrau
        - Peças sem solda, furos, cortes, oxidação, amassados ou empenos
        - Projeto aprovado por profissional habilitado (fachadeiro, suspenso, multidirecional e em balanço)
        - Dimensionamento, sustentação e fixação feitos por profissional habilitado
        - Estrutura ligada à malha de aterramento, quando aplicável
        # Complemento AAHBRANT
        - Montadores capacitados e com treinamento NR-35 válido
        - Distância segura de redes elétricas energizadas

        @Trabalho em Altura|DMS-RE-026 (altura)||
        # Pessoas e planejamento
        - Executante com formação para trabalho acima de 2 m, ciente dos riscos e das medidas de controle
        - Executante apto física e psicologicamente (conferir a aptidão)
        - Pressão arterial aferida e registrada para trabalho acima de 6 m
        - ART ou APT da tarefa elaborada
        - PTE emitida para atividade não rotineira
        - Procedimento de emergência com resgate e primeiros socorros definido
        # Local
        - Local isolado a distância segura e protegido contra queda de materiais
        - Riscos de outras atividades no mesmo local identificados e avaliados
        # Proteção contra quedas
        - Cinto com duplo talabarte e trava-quedas, ajustado e conectado à linha de vida ou à ancoragem fixa
        - Linha de vida ou ancoragem fixa, firme e acima do plano de trabalho
        - Cinto, talabarte e trava-quedas inspecionados, sem cortes, costuras soltas, ferrugem ou deformação
        - Escadas, andaimes, plataformas e demais acessos adequados e verificados
        # Complemento AAHBRANT
        - Condições climáticas adequadas (sem chuva forte ou ventos)
        - Capacete com jugular em uso
        - Ferramentas presas para evitar queda de objetos

        @Espaço Confinado|DMS-RE-026 (espaço confinado)||
        # Gestão e pessoas
        - Espaço identificado, cadastrado, sinalizado e com acesso interditado a quem não está apto
        - PET emitida antes do trabalho
        - ART ou APT da tarefa elaborada
        - Trabalhadores aptos física e psicologicamente e cientes dos riscos
        - Trabalhadores, vigia e supervisor de entrada com treinamento válido
        - Vigia controla entrada e saída, mantém contato permanente e conhece emergência e resgate
        # Equipamentos e atmosfera
        - Comunicação eficiente entre o vigia e quem está dentro (ex.: rádio)
        - Atmosfera avaliada e monitorada
        - Linha de ar respirável ou cilindro autônomo disponível no local
        - Espaço ventilado, sem uso de oxigênio para ventilar
        - Iluminação de emergência disponível
        - Equipamentos de emergência disponíveis (tripé, maca, lanterna, máscara de fuga, sinal sonoro)
        - Plano de resgate do espaço definido e com simulados realizados
        # Complemento AAHBRANT
        - Detector multigás calibrado
        - Bloqueio e etiquetagem de energias e tubulações

        @Instalações Elétricas|DMS-RE-026 (instalações elétricas)||
        # Pessoas e documentos
        - Profissionais qualificados, capacitados e autorizados para serviço elétrico
        - Diagrama unifilar atualizado, com aterramento e dispositivos de proteção
        - Instalações aterradas e inspecionadas regularmente, com registro
        - Procedimento específico para trabalho em instalações elétricas
        # Intervenção
        - Equipamento desenergizado antes da intervenção ou alimentado em tensão de segurança
        - Sem desenergização possível: partes vivas isoladas, barreiras, sinalização, seccionamento e religamento bloqueado
        - Local de trabalho iluminado e sinalizado
        - Vestimenta, EPC, EPI e ferramentas especificados para serviço elétrico
        - Trabalhadores sem adornos pessoais
        # Instalação
        - Quadros, salas elétricas e subestações fechados, com acesso só de autorizados
        - Cabos e extensões seguros, sem emendas e com fios e conexões protegidos
        - Áreas com risco de incêndio ou explosão com alarme, seccionamento automático e instalação adequada
        - Equipamentos em atmosfera explosiva testados e certificados
        - Processos que geram eletricidade estática com proteção e descarga
        - Procedimento de emergência definido e combate a incêndio disponível
        - Proteção contra descargas atmosféricas (SPDA) inspecionada regularmente

        @Máquinas e Equipamentos|DMS-RE-026 (proteção de máquinas)||
        # Proteções
        - Partes móveis e perigosas protegidas (correias, engrenagens, lâminas, superfícies quentes)
        - Proteções no lugar com o equipamento em funcionamento
        - Proteções robustas
        - Proteções impedem o acesso por cima, por baixo, pelos lados e pelos fundos
        - Tamanho, distância e abertura da malha impedem o contato de qualquer parte do corpo
        # Operação
        - Parada de emergência visível e acessível
        - Equipamento parado e bloqueado antes de retirar proteções; proteções recolocadas antes de religar
        - Equipamento para sozinho quando a proteção é retirada
        - Proteções e dispositivos difíceis de burlar
        - Nenhum trabalhador na zona perigosa

        @Trabalho a Quente|DMS-RE-026 (trabalho a quente)||
        # Pessoas e planejamento
        - Executantes com formação específica e cientes dos riscos
        - Procedimento específico para condições especiais (risco de explosão, espaço confinado, área molhada)
        - Em local fechado: biombos, cortinas antichama e exaustão de fumos em uso
        - EPIs de solda e corte adequados à tarefa e ao local
        # Área
        - Local isolado e sinalizado
        - Atividades simultâneas que possam interferir foram evitadas
        - Peças, equipamentos e área sem tinta, óleo, graxa, solvente ou combustível
        # Equipamentos
        - Equipamento elétrico em perfeitas condições e cabos isolados
        - Mangueiras de oxigênio e acetileno limpas, sem desgaste nem emendas
        - Cilindros com válvula contra retorno de chama e em carro apropriado
        - Fagulhas contidas com manta antichama ou neblina de água
        - Extintor no local, carregado e na validade
        # Complemento AAHBRANT
        - Permissão de Trabalho a Quente emitida
        - Observador de incêndio durante e após o trabalho, quando exigido
        - Área verificada após o término quanto a focos de incêndio

        @Içamento de Cargas|DMS-RE-026 (elevação de cargas)||
        # Documentos e pessoas
        - Manual de instruções do equipamento disponível
        - Manutenção preventiva realizada e registrada
        - Operador com crachá de autorização, treinado e habilitado
        - Inspeção pré-uso ou periódica realizada e registrada
        - Ensaios estáticos e dinâmicos periódicos por entidade competente, com registro
        # Equipamento
        - Carga máxima visível no equipamento e nos acessórios
        - Terreno ou estrutura de apoio firme, estável e nivelado
        - Equipamento elétrico aterrado e com cabos sem emendas nem fios expostos
        - Área isolada e sinalizada, sem circulação nem estacionamento
        - Gancho com trava de segurança
        - Engrenagens, transmissões e motores protegidos
        - Estrado para material solto com fechamento lateral
        - Correntes, cabos, lingas e estropos em boas condições e inspecionados periodicamente
        - Equipamento deixado em segurança após o uso (sem carga suspensa e desligado)

        @Escavações|BR-ST-RE-043 v.02||
        # Todas as escavações
        - Responsável experiente presente durante toda a escavação
        - Envolvidos informados sobre riscos, rotas de fuga e emergência
        - Executantes com os EPIs necessários
        - Plantas de redes subterrâneas consultadas, com sondagem e sinalização das interferências
        - Área limpa; árvores, rochas, equipamentos e materiais instáveis retirados ou escorados
        - Licenças necessárias obtidas
        - Materiais de isolamento e sinalização disponíveis na obra
        - Em área urbana: barreiras, passarelas, tapumes e sinalização viária de dia e de noite
        - Área de segurança delimitada, sem veículos, máquinas ou depósito; material escavado a no mínimo metade da profundidade da borda
        - Energia elétrica desligada, bloqueada, etiquetada e com teste de religamento
        - Área sem vegetação que esconda rupturas; rupturas tratadas, trabalhadores retirados e solo solto removido com segurança
        - Trabalhadores orientados a sair quando houver máquina trabalhando próxima
        - Água da chuva desviada da escavação
        - Equipamento para retirar água da escavação disponível
        - Recursos de resgate disponíveis (pessoal treinado, maca, cordas, cinto e veículo)
        - Passarelas resistentes, com guarda-corpo e rodapé dos dois lados
        - Presença de gases ou vapores avaliada; se houver, trabalho parado e tratado como espaço confinado
        - Trabalhadores protegidos contra queda de material das paredes e da borda
        - Profundidade conferida; acima de 1,20 m, os itens das próximas seções também foram verificados
        # Mais de 1,20 m de profundidade
        - Estabilidade certificada por profissional habilitado (sem isso o trabalho não começa)
        - Interferências aéreas e enterradas identificadas e protegidas numa faixa de 4 vezes a profundidade
        - Isolamento e sinalização a no mínimo 1,5 m da borda
        - Estabilidade garantida por talude ou estrutura dimensionada
        - Inspeção periódica prevista; contenções sem alteração e escada ou rampa de fuga disponível
        - Enquadramento como espaço confinado avaliado; se for, norma e checklist próprios aplicados
        # Mais de 3,50 m de profundidade
        - Estudo de geotecnia realizado
        # Complemento AAHBRANT
        - Nova inspeção feita após chuva ou vibração

        @Ferramentas Manuais e Elétricas|BR-ST-RE-066 v.04||
        # Ferramentas
        - Ferramenta apropriada ao trabalho, sem uso para outro fim
        - Cabos firmes e em boas condições (martelos, marretas, chaves)
        - Inspeção visual feita antes do uso
        - Ferramentas cortantes com protetor quando fora de uso
        - Chaves de fenda, boca, grifo e allen sem trincas, corrosão, rebarbas ou folga
        - Alicate amperímetro, multímetro e megômetro com visor, cabos, pontas e garra em boas condições
        # Transporte e identificação
        - Transporte em caixa ou bolsa adequada; ferramentas amarradas no trabalho em altura
        - Caixa de ferramentas com selo de inspeção e cor do mês
        - Caixa adequada para guarda e transporte, com alças
        - Ferramentas manuais com lacre ou adesivo da cor do mês
        # Itens específicos
        - Carriola com pneu calibrado, firme, sem arestas, deformação ou corrosão
        - Enxada, pá, picareta, cavadeira e vassoura com cabo firme, sem rachaduras ou lascas
        - Martelo com cabo de fibra de vidro, não de madeira
        - Parafusadeira a bateria inspecionada pela manutenção da InterCement
        - Estilete com lâmina retrátil

        @Produtos Químicos e Inflamáveis|DMS-RE-026 (produtos químicos)||
        # Controle e identificação
        - Inventário anual de produtos químicos realizado
        - Produtos existentes levantados, inclusive de limpeza, subprodutos e resíduos
        - Produtos presentes no local identificados, de uso normal ou ocasional
        - Embalagens com rótulo original do fabricante, riscos, EPIs e emergência
        - Embalagens resistentes, sem golpes, cortes ou deformações
        - Ficha de segurança (FDS) disponível para todos os produtos
        # Armazenamento
        - Local ventilado, com temperatura controlada, combate a incêndio e sinalização
        - Quantidade máxima definida e incompatibilidades respeitadas (líquidos embaixo, sólidos em cima)
        - Prateleiras estáveis, resistentes e limpas
        # Manuseio
        - Operadores com óculos, luvas e máscara adequados
        - Operações com gases, vapores ou pós em processo fechado, área ventilada ou com aspiração
        - Contenção para líquidos em caso de fuga ou derrame
        - Fontes de ignição controladas nas áreas de inflamáveis
        - Acesso controlado às áreas de armazenamento e descarga
        - Programa de gestão de resíduos perigosos em prática
        - Trabalhadores informados e treinados sobre riscos e proteção

        @Kit de Emergência Ambiental|BR-ST-RE-009 v.4||
        - Kit identificado com TAG ou lacre
        - Kit em bom estado de conservação
        - Kit fechado ou lacrado
        - Kit sinalizado
        - Local desobstruído
        - Vassoura, pá e enxada antichamas disponíveis
        - Sacos plásticos, mantas e absorventes disponíveis
        - Luvas, óculos e máscaras disponíveis
        - Serragem seca ou turfa disponível

        @Acessórios de Içamento|BR-ST-RE-033 v.04||
        # Correntes e cabos de aço
        - Corrente sem desgaste excessivo
        - Cabo de aço sem emendas
        - Cabo de aço ou fibra sintética dimensionado para a carga
        - Cabo de aço sem corrosão
        - Cabo de aço sem pernas quebradas
        - Cabo de aço sem amassamento ou torção
        - Prensa-cabos sem deformação ou trinca
        - Laçada com três clipes em cada extremidade e parafusos do lado oposto à ponta
        # Cintas e manilhas
        - Cintas em bom estado, sem cortes ou ruptura
        - Manilhas com carga máxima identificada e compatível com a cinta ou o cabo
        - Manilhas sem trincas
        - Parafuso da manilha rosqueado até o fim
        # Geral
        - Dispositivos de segurança verificados e funcionando
        - Capacidade de carga legível em todos os acessórios

        @Talha Elétrica|BR-ST-RE-034 v.05||
        # Operação
        - Operador com autorização no crachá
        - Equipamento com TAG e capacidade de carga identificadas
        - Capacidade da talha compatível com o peso da carga
        - Gancho com trava
        - Fim de curso instalado e funcionando
        - Botoeira ou controle sem danos e funcionando
        - Botão de parada de emergência presente
        - Botão de emergência testado e funcionando
        - Alarme de movimentação funcionando
        - Conexões elétricas e de comando sem rupturas nem fios expostos
        # Inspeção visual
        - Moitão íntegro, sem amassado ou falta de partes
        - Elos das correntes em boas condições, sem deformação
        - Correntes e cabos de aço sem desgaste excessivo
        - Cabos de aço sem fios rompidos e lubrificados
        - Porcas e contrapinos firmes
        - Equipamento sem acúmulo de material

        @Talha Manual|BR-ST-RE-104 v.01||
        - Correntes sem solda nas emendas e sem elos danificados
        - Gancho de elevação adequado e bem fixado
        - Gancho de elevação fixado na extremidade inferior da corrente
        - Gancho de elevação com trava de segurança
        - Trava do gancho de elevação funcionando
        - Gancho superior sem deformação, corrosão ou ferrugem
        - Trava do gancho superior funcionando
        - Gancho superior bem fixado na estrutura da talha
        - Roldanas internas permitem o movimento livre da corrente
        - Capacidade de carga identificada
        - Nome e TAG do fabricante identificados
        - Trava no último elo da corrente
        - Sistema de trava funcionando
        - Correntes sem óleo, graxa ou lubrificante acumulado
        - Alavanca, corrente e carcaça sem avarias nem parafusos soltos
        - Alavanca de movimentação bem fixada, sem folga
        - Talha inspecionada pela manutenção da InterCement e com fita de liberação

        @Tirfor|BR-ST-RE-102 v.02||
        # Equipamento
        - Capacidade de carga visível
        - Alavancas de tração e retrocesso em boas condições
        - Pino da alavanca em boas condições
        - Carcaça e alça de transporte em perfeito estado
        - Alavanca telescópica em perfeito estado
        - Gancho com trava de segurança
        - Gancho completo em perfeito estado
        # Cabo de aço e fixação
        - Cabo de aço em condições de uso, sem fios partidos
        - Ponto de fixação adequado
        - Gancho do cabo com trava de segurança
        - Arames rompidos dentro do limite estabelecido
        - Diâmetro do cabo conforme o fabricante
        - Cabo sem pernas quebradas
        - Cabo sem alma saltada
        - Cabo sem dobras
        - Alavanca de abertura em boas condições
        - Parafuso da trava do pino de fixação em boas condições

        @Guindaste|BR-ST-RE-035 v.3||
        # Máquina
        - Corrente sem desgaste excessivo
        - Alavancas de comando e sistema operacional funcionando
        - Assentos fixos com cinto de três pontos
        - Bandeirola, limpador, esguicho, horímetro, giroflex, buzina e chave geral funcionando
        - Pneus em boas condições (TWI)
        - Correia da hélice e do alternador sem avarias
        - Dispositivo para escoar descarga atmosférica ao solo
        - Faróis acendem com a ignição
        - Estudo geológico do terreno disponível
        - Acesso protegido aos pontos de operação e manutenção
        - Extintor adequado, carregado e inspecionado; kit de emergência completo e com lista
        - Parada de emergência acessível e comandos tipo homem morto
        - Gancho do moitão ou da bola com trava de segurança
        - Freio estacionário e de giro funcionando
        - Sistema hidráulico sem vazamentos e com conexões próprias
        - Cabos de aço dimensionados conforme especificação (5 vezes a carga máxima e resistência mínima de 160 kgf/mm²)
        - Para-choques em bom estado (traseiro a 55 cm do solo)
        - Partes rotativas protegidas
        - Patolas funcionando, com placas ou dormentes de apoio
        - Pendentes e conexões de ponte, lança e telescópio sem avarias
        # Sinalização e controle
        - Calços, cones, fita zebrada, triângulo, estepe, macaco, chave de roda, faixas refletivas e identificação
        - Placas de capacidade e tabela de carga por alcance da lança visíveis
        - Tacógrafo, nível de bolha, ângulo da lança, para-brisa e retrovisores em boas condições
        - Trava da mesa de giro, antiduplo bloqueio, balança ou medidor de carga e fim de curso funcionando
        - Setas, luz de freio, alarme e luz de ré, pisca-alerta e faróis funcionando
        - Treliças, extensões de lança e cabos sem avarias
        # Dispositivos de segurança
        - Dispositivos de segurança verificados
        - Dispositivos de segurança funcionando
        - Dispositivos de segurança sinalizados

        @Caminhão Munck|BR-ST-RE-036 v.3||5
        # Veículo
        - Corrente sem desgaste excessivo
        - Alavancas de comando e sistema operacional funcionando
        - Assentos fixos com cinto de três pontos e encosto de cabeça
        - Bandeirola, giroflex, buzina, volante, pedais, freios, comandos e chave geral funcionando
        - Carroceria conservada, com escada de acesso e pórtico para trabalho em altura testado
        - Pneus em boas condições (TWI)
        - Correia da hélice e do alternador sem avarias
        - Faróis acendem com a ignição
        - Extintor adequado ao veículo, inspecionado e carregado
        - Kit de emergência completo e com lista dos itens
        - Limpador e esguicho do para-brisa funcionando
        - Sistema hidráulico sem vazamentos e com conexões próprias
        - Para-brisa e retrovisores com boa visibilidade e sem danos
        - Partes rotativas protegidas
        - Patolas funcionando, com placas ou dormentes de apoio
        - Lança e telescópio funcionando
        - Calços, cones e fita zebrada disponíveis
        - Portas com maçaneta e tranca; para-choques em bom estado (traseiro a 55 cm do solo)
        - Placas de capacidade e tabela de carga por alcance da lança visíveis
        - Faixas refletivas, triângulo, chave de roda, estepe e macaco presentes
        - Setas, luz de freio, alarme e luz de ré, pisca-alerta e faróis funcionando
        - Tacógrafo e controle de velocidade funcionando
        - Comando do guincho dos dois lados
        - Acessórios de içamento inspecionados e em condição de uso
        - Rodoar e freio retardo presentes
        # Dispositivos de segurança
        - Dispositivos de segurança verificados
        - Dispositivos de segurança funcionando
        - Dispositivos de segurança sinalizados

        @Grua|BR-ST-RE-037 v.3||
        # Operação
        - Corrente sem desgaste excessivo
        - Plano de rigging elaborado
        - Alarme sonoro de deslocamento da carga funcionando
        - Alarme sonoro e visual do moitão funcionando
        - Alarme sonoro de deslocamento da grua móvel funcionando
        - Carga com amarração adequada e segura
        - Luzes piloto, de iluminação e de sinalização funcionando
        - Jornada do operador compatível
        - Contrapesos da base e da lança em condições de uso
        - Parada de emergência sem avarias
        - Enrolamento do cabo no tambor funcionando
        - Distância segura da rede elétrica e de obstáculos
        - Sinaleiro presente quando necessário
        - Extintor adequado, inspecionado e carregado
        - Base da torre fixada e nivelada
        - Horímetro funcionando
        # Limitadores
        - Limitador de carga ou balança funcionando
        - Fim de curso do movimento da lança funcionando
        - Fim de curso do moitão em condições de uso
        - Fim de curso do carro da lança em condições de uso
        - Limitador de giro funcionando
        - Limitador de momento máximo em condições de uso
        # Estrutura e segurança
        - Acesso à cabine conforme a NR-18
        - Moitão com trava de segurança
        - Acessórios e cabos de aço inspecionados e conforme as normas NBR aplicáveis
        - Partes rotativas protegidas
        - Tabela de carga na cabine, em português e em unidades do SI
        - Anemômetro, biruta e aterramento ou SPDA presentes
        - Comunicação funcionando; cones e fita zebrada disponíveis
        - Freio funcionando na descida da carga
        - Dispositivos de segurança verificados
        - Dispositivos de segurança funcionando
        - Dispositivos de segurança sinalizados
        - Equipamento com TAG e capacidade de carga identificadas

        @Ponte Rolante|BR-ST-RE-038 v.4||
        - Corrente sem desgaste excessivo
        - Freios da ponte, do trole e do gancho funcionando
        - Cabo de alimentação elétrica sem desgaste (ponte sem barramento)
        - Percurso do cabo de alimentação sem objetos que possam ser agarrados
        - Escada e plataforma de acesso sem irregularidades
        - Botoeira funcionando normalmente
        - Bloqueio e etiquetagem usados na manutenção
        - Ponte sem sinal de defeito durante a operação
        - Mecanismos testados antes de içar
        - Área de operação desobstruída
        - Comandos e botoeiras sem sujeira, óleo ou graxa
        - Operador faz a pré-inspeção dos acessórios de içamento
        - Sirene audiovisual indica a ponte em operação
        - Gancho sem trinca, abertura excessiva ou torção
        - Dispositivos de segurança verificados
        - Dispositivos de segurança funcionando
        - Dispositivos de segurança sinalizados
        - Equipamento com TAG e capacidade de carga identificadas

        @Monovia|BR-ST-RE-039 v.3||
        - Corrente sem desgaste excessivo
        - Equipamento com TAG e capacidade de carga identificadas
        - Guarda-corpo ou linha de vida para circulação
        - Freio de movimentação do gancho funcionando
        - Botoeiras de desligamento geral de emergência inspecionadas
        - Chave limite de cabo frouxo verificada
        - Chaves de fim de curso verificadas
        - Sensor de sobrecarga presente
        - Sensor de sobrevelocidade presente
        - Partes rotativas e móveis protegidas
        - Estruturas aterradas
        - Frenagem de segurança em caso de falta de energia
        - Moitões com trava de segurança
        - Chave de bloqueio removível nos controles por rádio ou fio
        - Controle por rádio com suporte que evita queda e acionamento indevido
        - Sinalização dos comandos padronizada
        - Movimento de translação sinalizado nos controles e na monovia
        - Dispositivos de segurança verificados
        - Dispositivos de segurança funcionando
        - Dispositivos de segurança sinalizados

        @Pórtico|BR-ST-RE-040 v.3||
        - Corrente sem desgaste excessivo
        - Equipamento com TAG e capacidade de carga identificadas
        - Freios de movimentação do gancho verificados
        - Botoeiras de desligamento geral de emergência presentes
        - Chave limite de cabo frouxo presente
        - Fim de curso em todos os movimentos
        - Sensor de sobrecarga presente
        - Sensor de sobrevelocidade presente
        - Partes rotativas e móveis protegidas
        - Estrutura aterrada
        - Frenagem de segurança em caso de falta de energia verificada

        @Plataforma Elevatória (PEMT)|BR-ST-RE-088 v.02||
        # Teste funcional
        - Chave liga/desliga funcionando
        - Pedal interruptor funcionando
        - Buzina funcionando
        - Sinais luminosos e sonoros funcionando
        - Controle do solo funcionando
        - Controle da cesta funcionando
        - Nível de combustível suficiente
        - Trava da porta de acesso funcionando
        - Chaves de alimentação e habilitação de movimento funcionando
        - Botão de emergência funcionando
        # Inspeção visual
        - Manual do operador disponível
        - Pneus e rodas em bom estado
        - Sem avarias, danos ou trincas em solda
        - Limpeza interna e externa adequada
        - Sem vazamento de óleo visível
        # Operação
        - Operador com carteira de capacitação vigente
        - Local em condições de operação (piso, interferências e rede elétrica)
        - Segundo operador presente na unidade durante o trabalho

        @Máquina de Solda|BR-ST-RE-091 v.02||
        - Cabo de alimentação conservado, sem emendas nem cortes
        - Cabos de soldagem e terra conectados e isolados
        - Botão liga/desliga em boas condições
        - Ajustes de tensão, amperagem, corrente e indutância funcionando
        - Carcaça em boas condições
        - Alicate de aterramento conservado
        - Alicate do eletrodo conservado
        - Conectores do eletrodo e do terra conservados
        - Indicadores de corrente e tensão funcionando
        - Etiqueta de liberação da manutenção elétrica da InterCement válida
        - Plugue adequado e seguro
        - Aterramento adequado e seguro
        - Ventilação ou refrigeração funcionando
        - Eletrodos compatíveis com o serviço
        - Sinalização de segurança do fabricante presente
        - Extintor adequado próximo ao local

        @Conjunto Oxicorte|BR-ST-RE-092 v.02||
        # Conjunto
        - Carro estável e sem deformação
        - Correntes de fixação instaladas, ajustadas e em bom estado
        - Mangueiras de oxigênio, acetileno ou GLP sem rasgos
        - Mangueiras sem emendas improvisadas e com conexões conforme a NBR 15959
        - Cilindros com capacete de proteção
        - Acendedor correto (tipo fricção)
        - Ponta da caneta limpa, sem graxa ou óleo
        - Fixação e conexões das mangueiras em boas condições
        # Válvulas e reguladores
        - Válvulas corta-chama na caneta e na saída dos cilindros
        - Válvulas corta-chama no sentido do fluxo e compatíveis com o gás
        - Manômetros funcionando e legíveis
        - Manômetros com acrílico de proteção
        - Reguladores de pressão funcionando
        - Maçarico, bicos e acionamentos funcionando
        # Segurança
        - Extintor adequado e carregado perto dos cilindros e do trabalho
        - Proteção das válvulas de abertura em boas condições
        - Pneus calibrados e em boas condições
        - Cilindros sem oxidação ou deformação e com teste hidrostático
        - Teste de vazamento com água e sabão aprovado
        - Mangueira com capa de raspa nos primeiros 5 metros
        - Cilindros e mangueiras protegidos de fagulhas, centelhas e chamas

        @Furadeira e Parafusadeira|BR-ST-RE-093 v.01||
        - Cabos elétricos em boas condições
        - Chave liga/desliga funcionando
        - Voltagem identificada no equipamento
        - Carcaça sem rachaduras ou queimaduras
        - Chave de mandril em boas condições
        - Estado geral de conservação bom
        - Etiqueta de liberação da manutenção elétrica válida

        @Parafusadeira a Bateria|BR-ST-RE-105 v.01||
        - Equipamento limpo e seguro para uso
        - Bateria reserva disponível
        - Bateria sem rachaduras, vazamentos, danos ou oxidação
        - Carregador seguro e com fiação sem danos
        - Encaixe da bateria firme
        - Carcaça adequada e segura
        - Botão de acionamento funcionando
        - Trava de segurança funcionando
        - Chave inversora funcionando
        - Saídas de ar do motor desimpedidas
        - Sem aquecimento excessivo
        - Sem ruído excessivo ou vibração anormal
        - Etiqueta de identificação legível
        - Operador com todos os EPIs necessários
        - Equipamento liberado para uso

        @Morsa de Bancada|BR-ST-RE-094 v.01||
        - Sem oxidação que reduza a resistência ou o funcionamento
        - Engrenagens lubrificadas e sem travamento
        - Mandíbulas sem desgaste, arestas cortantes ou deformação
        - Alavanca sem deformação ou aresta cortante
        - Sistema de alavanca sem enrosco ou travamento
        - Fixada em base rígida e em boas condições

        @Retífica|BR-ST-RE-095 v.01||
        - Cabos elétricos sem cortes ou emendas
        - Plugue em boas condições
        - Botão liga/desliga funcionando
        - Mandril conservado e bem fixado
        - Motor sem ruído ou vibração
        - Estado geral de conservação bom
        - Brocas, pedras e discos em boas condições
        - Chave de mandril em boas condições
        - Etiqueta de liberação da manutenção elétrica válida

        @Roçadeira Manual|BR-ST-RE-096 v.01||
        - Proteções da ferramenta de corte, anteparo e porca de fixação em bom estado
        - Interruptor liga/desliga funcionando
        - Trava e alavanca do acelerador funcionando
        - Cabo do punho adequado
        - Regulagens do cinto e olhal de transporte em boas condições
        - Afogador e cordão de arranque funcionando
        - Bloqueio mecânico original do cabeçote giratório presente
        - Tanque sem vazamento e com tampa bem fechada
        - Lâminas afiadas, sem trincas, amassados ou deformação
        - Gabarito de afiação em boas condições
        - Engrenagens lubrificadas
        - Cabeçote próprio para fio de nylon e em boas condições
        - Kit de ferramentas de manutenção em boas condições

        @Rompedor Elétrico|BR-ST-RE-097 v.01||
        - Cabo de alimentação conservado, sem emendas nem cortes
        - Plugue em bom estado
        - Carcaça sem trincas, rachaduras ou danos
        - Gatilho funcionando corretamente
        - Empunhaduras traseira e lateral em boas condições
        - Ponteira afiada, sem oxidação, trinca, deformação ou quebra
        - Travas contra chicoteamento instaladas e prontas para uso
        - Etiqueta de liberação da manutenção elétrica válida

        @Serra Circular de Bancada|BR-ST-RE-100 v.01||
        - Cabo de alimentação conservado, sem emendas nem cortes
        - Plugue em bom estado e funcionando
        - Coifa de proteção conservada, regulada e fixada
        - Botão liga/desliga funcionando
        - Disco em boas condições e bem fixado
        - Motor sem ruído ou vibração
        - Carcaça sem danos
        - Botoeira de emergência funcionando
        - Equipamento aterrado
        - Equipamento fixado e estável
        - Cutelo divisor funcionando
        - Guia de alinhamento funcionando
        - Empurrador adequado
        - Etiqueta de liberação da manutenção elétrica válida

        @Serra Circular Portátil|BR-ST-RE-101 v.01||
        - Cabo de alimentação conservado, sem emendas nem cortes
        - Plugue em boas condições
        - Botão liga/desliga funcionando
        - Motor sem ruído ou vibração
        - Carcaça sem trincas ou danos
        - Parafuso de fixação do disco em condição de uso
        - Coifa de proteção do disco adequada
        - Disco em boas condições e bem fixado
        - Mesa de corte em condições de uso e fixada
        - Ajustes e ângulo de corte adequados
        - Etiqueta de liberação da manutenção elétrica válida

        @Ambulância|BR-ST-RE-103 v.02|15|
        # Veículo
        - Limpeza externa realizada
        - Sem vazamento de óleo ou água
        - Capa de proteção contra intempéries presente
        - Capa removida de forma rápida e segura
        - Chave de ignição no interior do veículo
        - Chave reserva na portaria ou na área da saúde
        - CRLV do ano vigente no veículo
        - Combustível acima de meio tanque
        - Painel sem luzes de alerta
        - Nível de óleo do motor adequado
        - Nível de água do radiador adequado
        - Água do limpador de para-brisa adequada
        - Óleo de direção adequado
        - Lanternas, setas, freio, ré, giroflex, sirene e buzina funcionando
        - Alarme sonoro de ré funcionando
        - Retrovisores adequados e limpos
        - Pneus calibrados, sem furo e sem desgaste
        - Estepe cheio e apto para uso
        - Janelas e para-brisa sem trinca
        - Limpador de para-brisa funcionando com segurança
        - Palhetas sem ressecamento ou irregularidade
        - Freio de pé e de mão funcionando
        - Portas e capô abrem e fecham sem problema
        - Lataria e assoalho sem danos ou corrosão
        - Motor dá partida de forma rápida e correta
        - Interior limpo e higienizado
        - Direção sem folga ou barulho
        - Bancos adequados
        - Cinto de segurança para todos os ocupantes
        - Travas dos cintos inspecionadas e adequadas
        - Extintor presente, carregado e pressurizado
        - Ar-condicionado e ventilação funcionando
        # Atendimento à vítima
        - Compartimento da vítima limpo e seguro
        - Triângulo, chave de roda, macaco e cones presentes
        - Maca limpa, firme e segura
        - Fitas de imobilização presentes
        - Quantidade e tamanho das fitas adequados
        - Kit de primeiros socorros completo
        - Cilindro de oxigênio abastecido e seguro
        - Cilindro e manômetro sem dano ou ferrugem
        - Cilindro fixado, sem risco de queda
        - Máscara e tubulação de oxigênio em bom estado e com todos os componentes
        - Janela entre a cabine e a parte traseira abre normalmente
        - Iluminação e ventilação adequadas na parte traseira
        - Banco do acompanhante adequado e seguro
        - Banco traseiro com cinto de segurança
        - Porta traseira trava com segurança e abre rápido

        @Estruturas Metálicas|DMS-RE-026 (estruturas metálicas)||
        # Documentos
        - Plano de manutenção das estruturas documentado
        - Inspeções e manutenções periódicas documentadas
        - Projeto estrutural disponível
        - ART ou termo de responsabilidade do projeto disponível
        # Condição
        - Cobertura sem falhas, fraturas, deformação ou corrosão
        - Fechamentos laterais sem falhas, fraturas, deformação ou corrosão
        - Fechamentos frontais e de fundo sem falhas, fraturas, deformação ou corrosão
        - Pilares e colunas sem falhas, fraturas, deformação ou corrosão
        - Bases, placas e chumbadores sem falhas, fraturas, deformação ou corrosão
        - Chaminés e suportes sem falhas, fraturas, deformação ou corrosão
        - Sem acúmulo de pó, água ou detritos
        - Sem marcas de batida, impacto ou sobrecarga

        @Correias Transportadoras|DMS-RE-026 (correias transportadoras)||
        - Partes móveis e pontos perigosos protegidos (tambores, roletes, engrenagens, correntes, eixos)
        - Tamanho, distância e malha das proteções impedem o contato com partes perigosas
        - Proteções resistem a impacto forte, inclusive ruptura da correia
        - Proteções sem arestas, rebarbas ou pontos de aprisionamento
        - Fio de parada de emergência em toda a extensão e nos dois lados com acesso
        - Proteções pintadas em cor diferente da correia
        - Programa de inspeção e manutenção das proteções em prática
        - Equipamento parado e bloqueado antes de retirar as proteções
        - Proteções recolocadas antes do desbloqueio e da partida
        - Trabalhadores sem cabelo solto, roupa larga ou adornos

        @Veículos de Carga|DMS-RE-026 (veículos de carga)||
        # Motorista e documentos
        - Motorista habilitado e autorizado para o veículo
        - Motorista apto física e psicologicamente
        - Documentação obrigatória presente e válida
        - Carga máxima e número de passageiros sinalizados
        # Veículo
        - Inspeção visual feita todo dia ou turno (luzes, pneus, freios, retrovisores, cinto, buzina, vazamentos)
        - Kit de segurança presente (primeiros socorros, extintor, triângulo, colete e calços)
        - Plano de manutenção em prática
        - Registro de manutenção do veículo atualizado
        # Operação
        - Carga e descarga seguras (disposição da carga, solo, visibilidade e fixação)
        - Local isolado e protegido contra queda de materiais
        - Riscos de outras atividades no local identificados e avaliados
        - Escadas, plataformas, guarda-corpos e corrimãos do veículo verificados
        - Requisitos de segurança conferidos na aquisição do veículo, quando aplicável

        @Estrutura Civil|DMS-RE-026 (estrutura civil)||
        - Programa de manutenção das edificações em prática
        - Inspeções periódicas da estrutura realizadas
        - Fundações inspecionadas periodicamente e sempre que houver fissura ou trinca
        - Manutenção preventiva realizada
        - Lajes, vigas, pilares e fundações sem fissuras nem deformação
        - Concreto armado com cobrimento íntegro, sem armadura exposta
        - Sem infiltração visível
        - Sem umidade subindo pelas paredes
        - Paredes sem fissuras nem revestimento solto
        - Telhados e calhas sem elementos soltos
        - Portas e batentes sem deformação

        @Inspeção Geral de SSMA|Registro de Inspeção de SSMA|30|
        # Circulação interna
        - Plano de circulação disponível
        - Vias de pedestres separadas das vias de veículos
        - Sinalização vertical e horizontal onde necessária
        - Vias conservadas, limpas e sem obstáculos
        - Áreas de circulação limpas, sem resíduos espalhados
        # Veículos
        - Veículos com checklist de verificação em dia
        - Itens básicos de segurança dos veículos em boas condições
        - Sem vazamento de óleo, ou vazamento controlado
        - Veículos limpos e lavagem com controle ambiental
        - Condutores com cinto, luzes ligadas e velocidade compatível
        - Só pessoas autorizadas ocupam os veículos
        - Peso e dimensão das cargas dentro do limite
        # Elevação de cargas
        - Manutenção preventiva e inspeção pré-uso realizadas, com inspeção periódica por habilitado
        - Equipamentos de elevação sem vazamentos
        - Equipamentos com limite de carga, trava no gancho, cabos íntegros e elétrica adequada
        - Acessórios com limite de carga e em bom estado
        # Equipamentos fixos
        - Partes móveis protegidas
        - Sem vazamento de líquidos
        - Bacias de retenção colocadas quando há derrame
        - Sem vazamento de sólidos
        - Equipamentos aterrados
        - Parada de emergência acessível e identificada
        - Bloqueio local evita partida indevida
        - TAGs dos equipamentos legíveis
        - Quadros elétricos protegidos e fiação em bom estado
        - Filtros e proteções ambientais presentes e eficientes
        # Incêndio, primeiros socorros e emergência
        - Inspeções dos extintores identificadas e atualizadas
        - Extintores desobstruídos
        - Sinalização de piso e parede dos extintores adequada
        - Manômetros dos extintores indicam carga
        - Hidrantes testados com água
        - Hidrantes sem vazamento
        - Mangueiras organizadas nas caixas e com acessórios completos
        - Caixas de mangueira limpas e sem materiais estranhos
        - Macas no local, sinalizadas e limpas
        - Luminárias de emergência funcionando
        - Alarmes de emergência com monitoramento funcionando
        - Rotas de evacuação definidas e sinalizadas
        - Rotas de evacuação desobstruídas
        - Ponto de encontro definido na área
        - Ponto de encontro sinalizado e desobstruído
        # Proteção ambiental
        - Sistemas de proteção ambiental presentes na área
        - Sistemas de proteção ambiental organizados, limpos e eficientes
        - Coleta seletiva realizada corretamente
        - Recipientes de coleta seletiva disponíveis
        - Recipientes de coleta em bom estado e sem vazamentos
        # Estrutura predial
        - Edifícios sem danos estruturais visíveis
        - Pisos, escadas e passagens em boas condições
        - Portas externas em pisos superiores sinalizadas e protegidas
        - Salas de compressores fechadas
        - Salas elétricas fechadas e sinalizadas
        - Refrigeração funcionando
        - Filtros de refrigeração limpos e com manutenção
        - Iluminação adequada às tarefas
        - Coleta seletiva nas instalações prediais
        # Ergonomia
        - Mobiliário em bom estado
        - Monitores na posição correta
        # Produtos químicos
        - Só a quantidade necessária de produtos químicos
        - Embalagens identificadas e rotuladas
        - Produtos nas embalagens originais
        - Fichas de segurança disponíveis
        - Kits de emergência para os cenários da área
        - Kits prontos para uso (pá, absorvente e EPIs)
        - Armazenamento ventilado, com retenção e resistente ao fogo
        - Produtos incompatíveis separados
        # Combustíveis
        - Reservatórios com resistência ao fogo adequada
        - Reservatórios aterrados
        - Local com retenção de fugas, drenagem e combate a incêndio
        - Local dos reservatórios sinalizado
        - Bacia de contenção sem fissuras
        # Proteção coletiva
        - Guarda-corpos e corrimãos conforme a norma
        - Escadas marinheiro com guarda-corpo
        - Despoeiramento funcionando

        @Moinhos de Bolas|DMS-RE-029||
        - Passagem sob o moinho controlada por barreira física e sinalização
        - Sinalização de uso obrigatório de protetor auditivo na área de moagem
        - Portões do prédio fechados para conter o ruído, quando houver
        - Partes móveis e pontos perigosos protegidos (motores, redutores, acoplamentos, engrenagens, freios)
        - Entrada do moinho sinalizada como espaço confinado
        - Quem entra no moinho tem formação em altura, espaço confinado e outras da tarefa
        - Quem trabalha no interior foi avaliado clinicamente e está apto
        - ART analisada ou APT elaborada antes da intervenção
        - Equipamento bloqueado conforme o processo Energia Zero antes da intervenção
        - EPIs definidos na ART e em uso
        - Piso limpo, sem derrame de óleo ou graxa

        @Ferramentas Manuais — Inspeção de Área|DMS-RE-026 (ferramentas manuais)||
        # Ferramentas
        - Ferramentas apropriadas ao trabalho, sem uso para outro fim
        - Ferramentas limpas e conservadas
        - Inspeção visual feita antes de cada uso
        - Ferramenta com defeito é rejeitada e retirada de uso
        - Ferramentas guardadas em local próprio, nunca soltas em piso, passagem, escada ou lugar elevado
        - Controle de entrega e recebimento em prática
        - Ferramentas cortantes com protetor quando fora de uso
        - Ferramentas portáteis a motor inspecionadas periodicamente por pessoa qualificada
        - Ferramentas portáteis a motor com partes móveis protegidas e isoladas
        - Acessórios compatíveis com o equipamento (ex.: rotação do disco e da máquina)
        # Pessoas e uso
        - Profissionais treinados no uso e manuseio
        - EPIs em uso quando há projeção, poeira, ruído ou corte
        - Trabalho feito sem esforço excessivo nem movimento brusco
        - Transporte em caixa ou bolsa adequada; ferramentas amarradas no trabalho em altura
        - Ferramentas passadas de mão em mão, nunca jogadas
        - Corte e perfuração feitos em bancada, sem apoiar a peça no corpo
        - Ferramentas trazidas por contratadas inspecionadas, autorizadas e etiquetadas

        @Botoeiras de Emergência|BR-ST-RE-008 v.02||
        - Botoeira com TAG identificada
        - Tipo da botoeira igual ao do controle
        - Localização igual à do controle
        - Último teste registrado e dentro do prazo
        - Botoeira testada e funcionando

        @Hidrantes|BR-ST-RE-010||
        @Escada Móvel|BR-ST-RE-090||
        @Lixadeira e Esmerilhadeira|BR-ST-RE-099||
        @Rompedor Pneumático|BR-ST-RE-098||
        @Martelete Elétrico|BR-ST-RE-073||
        @Martelete Pneumático|BR-ST-RE-074||
        @Empilhadeira|BR-ST-RE-077||
        @Equipamentos para Trabalho em Altura|BR-ST-RE-071||
        @Veículo Fretado|BR-ST-RE-003||
        """;

    public static List<Modelo> Modelos()
    {
        var lista = new List<Modelo>();
        string? secao = null;
        foreach (var linha in Texto.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0))
        {
            if (linha[0] == '@')
            {
                var p = linha[1..].Split('|');
                lista.Add(new Modelo(p[0], p[1], p[2].Length > 0 ? int.Parse(p[2]) : null,
                    p[3].Length > 0 ? (TipoVeiculo)int.Parse(p[3]) : null, new()));
                secao = null;
            }
            else if (linha[0] == '#') secao = linha[1..].Trim();
            else lista[^1].Itens.Add((secao, linha[1..].Trim()));
        }
        return lista;
    }

    public static async Task ExecutarAsync(IServiceProvider services, CancellationToken ct = default)
    {
        using var scope = services.CreateScope();
        await ExecutarAsync(scope.ServiceProvider.GetRequiredService<SstDbContext>(), ct);
    }

    public static async Task ExecutarAsync(SstDbContext db, CancellationToken ct = default)
    {
        var temas = await db.TemasInspecao.IgnoreQueryFilters().ToListAsync(ct);
        var jaCriados = await db.ChecklistModelos.IgnoreQueryFilters().Where(c => c.InterCement)
            .Select(c => new { c.TemaInspecaoId, c.TipoVeiculo }).ToListAsync(ct);

        foreach (var m in Modelos())
        {
            TemaInspecao? tema = null;
            if (m.Veiculo is { } veiculo)
            {
                if (jaCriados.Any(c => c.TipoVeiculo == veiculo)) continue;
            }
            else
            {
                var doNome = temas.Where(t => string.Equals(t.Nome.Trim(), m.Tema, StringComparison.OrdinalIgnoreCase)).ToList();
                tema = doNome.FirstOrDefault(t => t.Ativo);
                // Tema excluído pela equipe não volta.
                if (tema is null && doNome.Count > 0) continue;
                if (tema is null)
                {
                    tema = new TemaInspecao { Nome = m.Tema, PeriodicidadeDiasPadrao = m.Dias, SomenteInterCement = true };
                    db.TemasInspecao.Add(tema);
                }
                else if (jaCriados.Any(c => c.TemaInspecaoId == tema.Id)) continue;
            }

            var ordem = 1;
            db.ChecklistModelos.Add(new ChecklistModelo
            {
                Nome = $"{m.Tema} — InterCement ({m.Codigo})",
                TipoInspecao = m.Veiculo is null ? TipoInspecao.Tema : TipoInspecao.Veiculo,
                TipoVeiculo = m.Veiculo,
                TemaInspecaoId = tema?.Id,
                InterCement = true,
                AguardandoAprovacao = m.Itens.Count == 0,
                Itens = m.Itens.Select(i => new ChecklistModeloItem { Ordem = ordem++, Secao = i.Secao, Descricao = i.Descricao }).ToList(),
            });
        }

        await db.SaveChangesAsync(ct);
    }
}
