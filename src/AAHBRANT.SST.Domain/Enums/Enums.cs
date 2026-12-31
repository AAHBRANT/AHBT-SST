namespace AAHBRANT.SST.Domain.Enums;

// Seção 44 da Base de Conhecimento — 12 perfis de acesso
public enum TipoPerfilAcesso
{
    Administrador = 1,
    Diretor = 2,
    GestorQsms = 3,
    EngenheiroSeguranca = 4,
    TecnicoSeguranca = 5,
    MedicoDoTrabalho = 6,
    Rh = 7,
    GestorDeObra = 8,
    Encarregado = 9,
    Trabalhador = 10,
    Auditor = 11,
    Terceiro = 12
}

// Modelo de escopo G/U/O/P definido na matriz RBAC (docs/RBAC-Matrix.md)
public enum EscopoAcesso
{
    Global = 1,
    Unidade = 2,
    Obra = 3,
    Proprio = 4
}

// Usuario não tem senha local — autenticação é 100% delegada ao Entra ID SSO (PROJECT RULES.md,
// já habilitada condicionalmente em Api/Program.cs). Este status é controle administrativo de
// acesso (bloquear/desativar um usuário), não estado de um fluxo de login local.
public enum StatusUsuario
{
    Ativo = 1,
    Inativo = 2,
    Bloqueado = 3
}

public enum StatusObra
{
    Planejada = 1,
    EmAndamento = 2,
    Paralisada = 3,
    Concluida = 4,
    Encerrada = 5
}

// Motivo de um período de obra paralisada (20/12/2026): enquanto parada, a obra sai das médias e indicadores.
public enum MotivoParalisacaoObra
{
    RecessoFeriasColetivas = 1,
    ChuvaClima = 2,
    EmbargoInterdicao = 3,
    FaltaMaterial = 4,
    DecisaoCliente = 5,
    Outro = 6
}

public enum TipoVinculo
{
    Clt = 1,
    Terceirizado = 2,
    Autonomo = 3,
    Estagiario = 4,
    // Profissional PJ que usa o sistema e assina documentos (engenheiro, instrutor), mas não é efetivo de obra
    // (04/11/2026): fica fora de efetivo, indicadores, pendências de ASO/treinamento/EPI/biometria e alertas.
    PrestadorServico = 5
}

// Situação do vínculo, sincronizada do G-RH (fonte única de cadastro) — DataDemissao já cobre
// "desligado" para fins de data, mas não distingue "afastado temporariamente" (INSS, licença),
// que o G-RH controla via módulo de Férias & Afastamentos e o SST só precisa refletir.
public enum SituacaoTrabalhador
{
    Ativo = 1,
    Afastado = 2,
    Desligado = 3
}

// Seção 9 da Base de Conhecimento — status de aptidão
public enum ResultadoAso
{
    Apto = 1,
    AptoComRestricao = 2,
    Inapto = 3,
    Pendente = 4
}

public enum TipoExameAso
{
    Admissional = 1,
    Periodico = 2,
    RetornoAoTrabalho = 3,
    MudancaDeFuncao = 4,
    Demissional = 5
}

// PR-SST-003 — exames complementares do PCMSO (audiometria, acuidade visual etc.), vinculados
// opcionalmente a um ASO.
public enum TipoExameComplementar
{
    Audiometria = 1,
    AcuidadeVisual = 2,
    Espirometria = 3,
    Laboratoriais = 4,
    AvaliacaoClinica = 5,
    ExameEspecifico = 6
}

// Seção 34 da Base de Conhecimento — tipos de alerta. "PT vencida" é item literal próprio
// (linha 869), distinto de "autorização vencida" (linha 871) — adicionado agora que o módulo
// PT existe; os demais 13 itens já estavam mapeados desde o módulo de Riscos/Alertas.
public enum TipoAlerta
{
    AsoVencendo = 1,
    AsoVencido = 2,
    TreinamentoVencendo = 3,
    TreinamentoVencido = 4,
    AutorizacaoVencendo = 5,
    AutorizacaoVencida = 6,
    EpiValidadeProxima = 7,
    EpiVencido = 8,
    InspecaoPendente = 9,
    NaoConformidadeAberta = 10,
    AcaoAtrasada = 11,
    DocumentoVencendo = 12,
    DocumentoVencido = 13,
    AtividadeBloqueada = 14,
    PtVencida = 15,
    // 16 reservado (módulo Higienização removido) — não reaproveitar, alertas antigos podem ter esse tipo gravado.
    ExtintorVencendo = 17,
    ExtintorVencido = 18,
    EquipamentoVencendo = 19,
    EquipamentoVencido = 20,
    // Pedido do usuário, 02/09: "Vigência do Programa" (Início/Revisão Sugerida/Término) do PGR
    // ganha alerta próprio — Término vira PgrVencendo/Vencido, Revisão Sugerida vira os dois abaixo.
    PgrVencendo = 21,
    PgrVencido = 22,
    PgrRevisaoVencendo = 23,
    PgrRevisaoVencida = 24,
    SuporteIaDemandaTecnica = 25
    ,
    // Módulo Terceirizado (docs/superpowers/specs/2026-09-18-modulo-terceirizado-design.md §6) —
    // disparado no ato (não pelo Motor Central de Alertas periódico) quando não há saldo de
    // EstoqueEpi suficiente para reservar um EPI obrigatório no cadastro de uma pessoa terceirizada.
    EpiEstoqueInsuficiente = 26
    ,
    // Módulo Terceirizado (docs/superpowers/specs/2026-09-18-modulo-terceirizado-design.md §8) —
    // contrato encerrado no G-Juri com pessoas ainda ativas no SST. Spec: "só alerta, não desliga
    // ninguém automaticamente" — o desligamento continua manual.
    ContratoTerceirizadoEncerrado = 27,
    // Exames periódicos do PCMSO pela função do trabalhador (ExameFuncaoObra), 10/10/2026.
    ExameFuncaoVencendo = 28,
    ExameFuncaoVencido = 29,
    // Cadastro facial com falhas repetidas de reconhecimento (CadastroFacialAlertaProvider), 12/10/2026.
    CadastroFacialFraco = 30,
    // Validade do PCMSO (PcmsoAlertaProvider) — aviso diário de documento vencido, 16/10/2026.
    PcmsoVencendo = 31,
    PcmsoVencido = 32,
    // Plano de integração do funcionário (admissão, troca de função, transferência), 21/10/2026.
    IntegracaoFuncionarioNovo = 33,
    // Disponível do EPI na obra abaixo do estoque mínimo definido (especificação 21/10/2026, Módulo 2).
    EstoqueEpiAbaixoMinimo = 34,
    // Documento exigido da empresa terceirizada (PGR, PCMSO...) perto de vencer ou vencido (21/10/2026).
    DocumentoTerceirizadoVencendo = 35,
    DocumentoTerceirizadoVencido = 36,
    // ASO desativado porque sumiu do G-RH (aviso ao Técnico de Segurança da obra, 26/10/2026). Criado no ato pela
    // sincronização, não pelo Motor Central de Alertas periódico.
    AsoDesativadoGrh = 37,
    // Ocorrência com óbito e providências em aberto / ocorrência aguardando laudo (AcidenteAlertaProvider).
    ObitoProvidenciasPendentes = 38,
    OcorrenciaAguardandoLaudo = 39,
    // Troca de função sem ASO de mudança de risco (TrocaFuncaoSemAsoAlertaProvider), 12/11/2026. Só avisa
    // o SESMT; não bloqueia.
    TrocaFuncaoSemAsoMudancaRisco = 40,
    // PGR revisado com mudança que entra no PCMSO (funções, riscos, atividades críticas) e PCMSO ainda não revisado
    // nem confirmado "sem impacto" pelo engenheiro (PcmsoAlertaProvider, 30/11/2026).
    PcmsoRevisaoPendente = 41,
    // CAT de acidente com funcionário ainda sem número registrado (AcidenteAlertaProvider, 09/12/2026).
    CatPendente = 42,
    // Exigências da InterCement (documentos, envio mensal ao BancoDoc e defesa de desvio), 22/12/2026.
    ExigenciaClienteVencendo = 43,
    ExigenciaClienteVencida = 44
}

public enum SeveridadeAlerta
{
    Info = 1,
    Atencao = 2,
    Critico = 3
}

// Motor Central de Alertas (requisito adicionado pelo usuário em 2026-08-24): generaliza o padrão
// de vencimento/alerta para qualquer módulo, em vez de cada um reimplementar sua própria checagem
// de dias/severidade. Formaliza o que hoje é o campo livre Alerta.EntidadeOrigemTipo. Só Aso e
// Treinamento têm IAlertaOrigemProvider registrado nesta fase — os demais valores existem para os
// módulos de ativos (Extintor/Equipamento) e os já existentes (Epi/Documento/Inspecao/Dds/
// AcaoPlano) previstos no requisito do usuário, plugados em fases seguintes.
public enum TipoModuloAlerta
{
    Aso = 1,
    Treinamento = 2,
    // 3 reservado (módulo Higienização removido) — não reaproveitar, regras/alertas antigos podem ter esse módulo gravado.
    Epi = 4,
    Documento = 5,
    Inspecao = 6,
    Extintor = 7,
    Equipamento = 8,
    Dds = 9,
    PlanoAcao = 10,
    Outro = 11,
    Pgr = 12,
    // Exames do PCMSO pela função do trabalhador (ExameFuncaoObra), 10/10/2026.
    ExamesFuncao = 13,
    // Cadastros faciais com falhas repetidas: o técnico refaz a foto (CadastroFacialAlertaProvider), 12/10/2026.
    CadastroFacial = 14,
    // Validade do PCMSO (PcmsoAlertaProvider), 16/10/2026.
    Pcmso = 15,
    // Documentos da empresa terceirizada (DocumentoEmpresaTerceirizadaAlertaProvider), 21/10/2026.
    DocumentoTerceirizado = 16,
    // Ocorrências (acidentes): providências de óbito e laudo em espera (AcidenteAlertaProvider).
    Acidente = 17,
    // Troca de função sem ASO de mudança de risco (TrocaFuncaoSemAsoAlertaProvider), 12/11/2026.
    TrocaFuncao = 18,
    // Exigências de SSMA do cliente InterCement (ExigenciaClienteAlertaProvider), 22/12/2026.
    ExigenciaCliente = 19
}

// Documentos que a InterCement exige e que não tinham controle próprio no G-SST (Manual de SSMA V.6).
public enum TipoDocumentoExigencia
{
    Art = 1,
    Ltcat = 2,
    Ppr = 3,
    Pca = 4,
    LaudoInsalubridadePericulosidade = 5,
    AnaliseErgonomica = 6,
    // PGR e PCMSO não entram aqui: já têm módulo e validade próprios no G-SST.
    PlanoDemolicao = 9,
    TermoCompromisso = 10,
    Outro = 99
}

public enum SituacaoBancoDoc
{
    NaoEnviado = 1,
    Enviado = 2,
    Aprovado = 3,
    Reprovado = 4
}

public enum OrigemDesvioCliente
{
    Notificacao = 1,
    Autodeclaracao = 2
}

// Tabela 1 do anexo de penalidades da InterCement (12/2026).
public enum NivelDesvioCliente
{
    Leve = 1,
    Media = 2,
    Grave = 3,
    Gravissima = 4
}

public enum ResultadoDesvioCliente
{
    EmAnalise = 1,
    PenalidadeMantida = 2,
    PenalidadeCancelada = 3
}

public enum StatusAlerta
{
    Aberto = 1,
    EmTratamento = 2,
    Escalonado = 3,
    Resolvido = 4,
    Ignorado = 5
}

public enum TipoSolicitacaoSuporteIa
{
    Erro = 1,
    Duvida = 2,
    Melhoria = 3
}

public enum SeveridadeSolicitacaoSuporteIa
{
    Baixa = 1,
    Media = 2,
    Alta = 3,
    Critica = 4
}

public enum ResultadoTriagemSuporteIa
{
    RespostaAoUsuario = 1,
    DemandaTecnica = 2
}

public enum StatusSolicitacaoSuporteIa
{
    Recebida = 1,
    Respondida = 2,
    Encaminhada = 3,
    EmAnaliseTecnica = 4,
    Resolvida = 5,
    Cancelada = 6,
    // Adicionados em 20/09 para fechar as etapas 3 e 4 da esteira (aprovação/execução e validação
    // do solicitante), que só existiam como desenho visual sem transição de status real. Valores
    // novos no final para não renumerar os já persistidos.
    AguardandoValidacao = 7,
    Reaberta = 8
}

// Integração do Motor de Alertas com o Calendário do Teams (docs/superpowers/specs/
// 2026-08-28-calendario-teams-design.md) — canal plugado no AlertaEngineService e nos Commands
// manuais de Alerta, espelhando o padrão de fila já usado pelo Activity Feed.
public enum OperacaoCalendarioTeams
{
    Criar = 1,
    Atualizar = 2,
    Cancelar = 3
}

public enum StatusCalendarioEvento
{
    Pendente = 1,
    Criado = 2,
    Cancelado = 3,
    Falhou = 4
}

// Seção 36 da Base de Conhecimento — 5 categorias literais da matriz de classificação de risco.
public enum NivelRisco
{
    Trivial = 1,
    Baixo = 2,
    Moderado = 3,
    Alto = 4,
    Critico = 5
}

// Não há fluxo literal no documento para o "status" do controle de risco (§14) — proposta
// própria (a diferir do fluxo literal de Não Conformidade, que será citado quando implementado).
public enum StatusGeracaoPgrEap
{
    Rascunho = 1,
    AguardandoAprovacao = 2,
    Aprovado = 3,
    Devolvido = 4
}

public enum StatusControleRisco
{
    Pendente = 1,
    EmAndamento = 2,
    Concluido = 3
}

// Fase do trabalho em que a medida de prevenção é aplicada (Ordem de Serviço).
public enum FaseMedidaPrevencao
{
    Antes = 1,
    Durante = 2,
    Apos = 3
}

public enum OrigemMedidaPrevencao
{
    Pgr = 1,
    SugestaoIa = 2,
    Manual = 3
}

public enum StatusMedidaPrevencao
{
    Validada = 1,
    Pendente = 2,
    Descartada = 3
}

public enum TipoDocumentoSst
{
    MaterialApoio = 1,
    Procedimento = 2,
    InstrucaoTrabalho = 3,
    Politica = 4
}

public enum SituacaoDocumentoSst
{
    Vigente = 1,
    EmRevisao = 2,
    Obsoleto = 3
}

// Item da atividade para a Ordem de Serviço que não é medida de risco.
public enum TipoItemAtividadeOs
{
    InterromperQuando = 1,
    Restricao = 2,
    Autorizacao = 3
}

// Não há fluxo literal no documento para o "status" do PGR (§16) — proposta própria (avisar o
// usuário se ele quiser outro fluxo, ex. um vocabulário alinhado à NR-01).
public enum StatusPgr
{
    EmElaboracao = 1,
    Vigente = 2,
    EmRevisao = 3,
    Encerrado = 4
}

// Não há vocabulário literal para o "status" do PCMSO — mesmo desenho de StatusPgr (proposta
// própria; avisar o usuário se ele quiser outro fluxo).
// PENDENTE: StatusPcmso era do PCMSO v1, descontinuado (ver commit "integra Saúde Ocupacional de
// produção, descontinua PCMSO v1") — não é usado por PcmsoDetalhe. Mantido para não quebrar
// referências antigas; usar StatusPcmsoDocumento abaixo para o PCMSO atual.
public enum StatusPcmso
{
    EmElaboracao = 1,
    Vigente = 2,
    EmRevisao = 3,
    Encerrado = 4
}

// Reintroduzido escopado ao PCMSO em 2026-09-03 (ver nota em PcmsoDetalhe) — era StatusDocumentoGestao,
// compartilhado por todo o módulo de Gestão Documental removido em 2026-08-28; mesmos valores/rótulos,
// porque o frontend (TeamsApp/src/lib/api.ts, StatusPcmsoDocumento) já foi escrito esperando este
// vocabulário e não pode ser adivinhado de outra forma sem quebrar as telas de PCMSO existentes.
// Impacto de uma revisão do PGR no PCMSO (ImpactoPcmsoRevisaoPgr, 30/11/2026).
public enum SituacaoImpactoPcmso
{
    // A revisão não mudou nada que entra no PCMSO.
    SemMudanca = 1,
    Pendente = 2,
    // O Engenheiro de Segurança confirmou que as mudanças não pedem revisão do PCMSO.
    SemImpactoConfirmado = 3,
    // Uma nova revisão do PCMSO foi anexada depois da revisão do PGR.
    PcmsoRevisado = 4,
    // Outra revisão do PGR chegou antes do PCMSO ser revisado: as mudanças desta entram na seguinte.
    Substituida = 5
}

public enum ParecerIaImpactoPcmso
{
    PrecisaRevisar = 1,
    SemImpactoProvavel = 2
}

public enum StatusPcmsoDocumento
{
    Rascunho = 1,
    EmAprovacao = 2,
    Vigente = 3,
    Obsoleto = 4,
    Cancelado = 5
}

// NTAG.md §2 — identification_tags.type: CHECK (type IN ('NTAG215', 'NTAG213', 'QR_CODE', 'RFID')).
// Valores literais do documento; a numeração 1-4 é atribuição própria (o documento usa VARCHAR/CHECK,
// não enum numérico), mesmo padrão já aplicado a NivelRisco/StatusObra.
public enum TipoTag
{
    Ntag215 = 1,
    Ntag213 = 2,
    QrCode = 3,
    Rfid = 4
}

// NTAG.md §2 — identification_tags.status: CHECK (status IN ('AVAILABLE', 'BOUND', 'DISABLED', 'LOST')).
public enum StatusTag
{
    Disponivel = 1,
    Vinculada = 2,
    Desativada = 3,
    Perdida = 4
}

// NTAG.md §2 — identification_tags.bound_entity_type: comentário do documento lista 'AREA', 'ASSET', 'WORKER'.
public enum TipoEntidadeVinculada
{
    Area = 1,
    Ativo = 2,
    Trabalhador = 3,
    // Adesivo de inspeção (17/11/2026): QR colado no objeto físico inspecionado. Gravados como inteiro,
    // então os valores dos existentes não mudam. Veículo/ItemInspecionavel/Alojamento só entram aqui para
    // a rota pública de situação do equipamento (ResolverEquipamentoPublicoQuery).
    Veiculo = 4,
    ItemInspecionavel = 5,
    Alojamento = 6,
    // Adesivo de inspeção sem objeto físico (18/11/2026): o QR aponta para a própria inspeção.
    Inspecao = 7
}

// Qual selo o adesivo recebe quando a inspeção Concluída não tem item Não Conforme. Com item Não Conforme
// o adesivo é sempre NÃO LIBERADO, independente do modelo. Gravado como inteiro (default Liberado = 1).
public enum ModeloAdesivoInspecao
{
    // Objeto de uso/operação (andaime, escada, máquina, içamento): "Liberado para uso".
    Liberado = 1,
    // Local ou dispositivo (extintor, proteção coletiva, instalação elétrica): "Inspeção realizada".
    Inspecionado = 2
}

// NTAG.md §2 — sst_areas.type: comentário do documento lista 'WORK_AREA', 'RISK_ZONE', 'STORAGE'.
// Alojamento (4) não está nessa lista literal — adicionado para cadastrar formalmente cada
// alojamento de obra como uma área (endereço em DetalhesLocalizacao), pedido do usuário em
// 2026-09-09.
public enum TipoArea
{
    AreaDeTrabalho = 1,
    ZonaDeRisco = 2,
    Armazenamento = 3,
    Alojamento = 4
}

// NTAG.md §2 — sst_areas.status: CHECK (status IN ('ACTIVE', 'INACTIVE', 'BLOCKED')).
public enum StatusArea
{
    Ativa = 1,
    Inativa = 2,
    Bloqueada = 3
}

// Não há fluxo literal no documento para o "status"/"aprovação" da APR (§17) — proposta própria
// (mesmo padrão de disclosure já usado em StatusPgr/StatusControleRisco).
public enum StatusApr
{
    EmElaboracao = 1,
    AguardandoAprovacao = 2,
    Aprovada = 3,
    Reprovada = 4,
    Encerrada = 5
}

// "Assinatura" (§17) não especifica papéis — proposta própria para diferenciar quem assina a APR.
// Renomeado para bater com os 3 papéis literais do formulário APR REV.02 (planilha do usuário,
// 2026-08-29): "envolvido" é qualquer trabalhador da equipe exposta (Ass./Visto), e os dois blocos
// formais do rodapé do documento são "Elaboração / SST / Responsável Técnico" e "Supervisão /
// Encarregado / Engenharia". Substitui os valores antigos (Elaborador/Executante/Aprovador), que
// não correspondiam a nenhum desses três papéis do documento — sem dados existentes a migrar.
public enum PapelAssinaturaApr
{
    Envolvido = 1,
    Elaboracao = 2,
    Supervisao = 3
}

// Matriz de critérios própria da APR (planilha "APR REV.02", aba "Matriz de Risco", 2026-08-29) —
// fórmula fixa e literal do documento (P × S: 1-4 Baixo, 5-9 Moderado, 10-15 Alto, 16-25 Crítico),
// distinta da matriz configurável genérica do módulo Riscos (MatrizRiscoConfig/NivelRisco, que tem
// 5 níveis e é parametrizável por célula). Usar o NivelRisco genérico aqui misturaria duas matrizes
// com propósitos diferentes — a da APR é a fórmula literal do formulário, não configurável.
public enum NivelRiscoApr
{
    Baixo = 1,
    Moderado = 2,
    Alto = 3,
    Critico = 4
}

// Formulário "PT – PERMISSÃO DE TRABALHO REV.01" (planilha do usuário, 2026-08-29), §8: a PT tem
// um estado "Suspensa" próprio (mudança de condição/escopo/emergência etc.), distinto de Encerrada
// — adicionado ao vocabulário que antes só tinha EmElaboracao/Autorizada/Encerrada.
public enum StatusPt
{
    EmElaboracao = 1,
    Autorizada = 2,
    Suspensa = 3,
    Encerrada = 4
}

// §2 do formulário — 6 itens fixos de "Documentos e pré-requisitos", cada PT nasce com os 6 (ver
// CriarPermissaoTrabalhoCommand), cada um marcado Atendido/pendente. Substitui o antigo
// PermissaoTrabalhoRequisito (checklist de texto livre criado pelo usuário) — o documento define uma
// lista fixa e literal, não um catálogo configurável.
public enum ItemPreRequisitoPt
{
    AprEspecificaRevisadaDisponivel = 1,
    PgrInventarioRiscosCompativel = 2,
    InspecoesChecklistsEquipamentosValidos = 3,
    ProcedimentoInstrucaoTrabalhoAplicavelDisponivel = 4,
    TrabalhadoresCapacitadosAutorizadosAptos = 5,
    PlanoEmergenciaMeiosComunicacaoConhecidos = 6
}

// §3 do formulário — 12 opções fixas de "Tipo de trabalho / permissões específicas" (multi-select:
// só os tipos marcados viram linha em PermissaoTrabalhoTipoTrabalho). "Outro" carrega texto livre
// complementar (PermissaoTrabalhoTipoTrabalho.DescricaoOutro).
public enum TipoTrabalhoEspecialPt
{
    TrabalhoEmAltura = 1, // NR-35
    TrabalhoAQuenteFonteIgnicao = 2,
    BloqueioEnergiasPerigosas = 3, // LOTO
    DemolicaoCortePerfuracao = 4,
    EspacoConfinado = 5, // NR-33
    EscavacaoValaFundacao = 6,
    TrabalhoProximoTrafegoVias = 7,
    MaquinasEquipamentos = 8,
    EletricidadeIntervencaoEletrica = 9, // NR-10
    MovimentacaoIcamentoCargas = 10,
    ProdutosQuimicosInflamaveis = 11,
    Outro = 12
}

// §4 do formulário — 15 itens fixos de "Verificações obrigatórias antes da liberação", cada PT
// nasce com os 15 (ver CriarPermissaoTrabalhoCommand), cada um respondido C/NC/NA (ver
// RespostaVerificacaoPt) ou ainda não respondido (null). Um 16º item da planilha ("Rota de fuga,
// resgate, primeiros socorros...", linha 34) é só texto informativo, sem caixa C/NC/NA — não vira
// item aqui, fica só como texto fixo na tela/PDF (mesmo tratamento das RECOMENDAÇÕES da APR).
public enum ItemVerificacaoPt
{
    AreaIsoladaSinalizadaAcessoControlado = 1,
    AprDiscutidaComEquipeAntesDoInicio = 2,
    InterferenciasExistentesIdentificadas = 3,
    FontesEnergiaIdentificadasBloqueadasTestadas = 4,
    MaquinasFerramentasAcessoriosInspecionados = 5,
    EpcsInstaladosCondicoesUso = 6,
    EpisDisponiveisAdequadosCaValido = 7,
    CondicoesAcessoCirculacaoIluminacaoOrganizacao = 8,
    CondicoesMeteorologicasPermitemExecucaoSegura = 9,
    RiscoQuedaPessoasObjetosControlado = 10,
    RiscoIncendioExplosaoControladoExtintorDisponivel = 11,
    AtmosferaAvaliadaMonitorada = 12,
    EscavacoesTaludesEscoramentosAcessosInspecionados = 13,
    PlanoIcamentoAcessoriosMovimentacaoVerificados = 14,
    VigiaObservadorSinaleiroApoioDefinido = 15
}

public enum RespostaVerificacaoPt
{
    Conforme = 1,
    NaoConforme = 2,
    NaoAplicavel = 3
}

// §5 do formulário, coluna "EPIs aplicáveis" — algumas opções têm complemento de texto livre
// embutido no próprio formulário (Luvas/Respirador/Cinturão-talabarte: "____"), guardado em
// PermissaoTrabalhoEpi.Complemento quando aplicável.
public enum ItemEpiPt
{
    Capacete = 1,
    Oculos = 2,
    ProtetorFacial = 3,
    ProtetorAuditivo = 4,
    Luvas = 5,
    Calcado = 6,
    Respirador = 7,
    CinturaoTalabarte = 8,
    VestimentaEspecifica = 9
}

// §5 do formulário, coluna "EPCs / recursos aplicáveis".
public enum ItemEpcPt
{
    IsolamentoBarreira = 1,
    GuardaCorpo = 2,
    LinhaDeVida = 3,
    Extintor = 4,
    ExaustaoVentilacao = 5,
    DetectorGases = 6,
    KitResgate = 7,
    Iluminacao = 8,
    Sinalizacao = 9
}

// Seção 23 da Base de Conhecimento (linhas 581-595) — 13 tipos literais de inspeção.
// Alojamento (14) não está nessa lista literal, mas é citado explicitamente como "Inspeção
// Específica" em REFORMULAÇÃO.md §PR-SST-005 — adicionado para o checklist de estrutura de
// alojamento (NR-18 18.5 / NR-24), pedido do usuário em 2026-09-09.
// Como uma ação do plano se conclui sozinha (23/10/2026, etapa 2): só o fato real a conclui —
// turma do curso escolhido concluída com os envolvidos, inspeção do tipo escolhido finalizada na
// obra, entrega do EPI escolhido assinada pelos envolvidos. Nulo = ação manual.
public enum TipoResolucaoAcaoPlano
{
    Treinamento = 1,
    Inspecao = 2,
    EntregaEpi = 3,
    // Só conclui quando um DDS encerrado (assinado) da obra é vinculado à ação (08/12/2026).
    Dds = 4
}

public enum TipoInspecao
{
    Obra = 1,
    Canteiro = 2,
    Epi = 3,
    Epc = 4,
    Maquinas = 5,
    Ferramentas = 6,
    Andaimes = 7,
    Escadas = 8,
    Eletrica = 9,
    Altura = 10,
    EspacoConfinado = 11,
    Comportamental = 12,
    Terceiros = 13,
    Alojamento = 14,
    Veiculo = 15,
    // Tema criado pelo usuário (ex.: Andaime): ItemInspecionavel + checklist próprio do tema.
    Tema = 16
}

// Tipos de veículo/equipamento pesado com checklist próprio (planilha "CHECK LIST - AT CUIA", 02/10/2026).
// Cada tipo tem um ChecklistModelo (TipoInspecao.Veiculo + TipoVeiculo) e seus veículos cadastrados por obra.
public enum TipoVeiculo
{
    CaminhaoBasculante = 1,
    Retroescavadeira = 2,
    EscavadeiraHidraulica = 3,
    CaminhaoCarroceria = 4,
    CaminhaoMunck = 5
}

// Seção 24 da Base de Conhecimento (linhas 605-614) — status literal de item de checklist.
public enum StatusItemChecklist
{
    Conforme = 1,
    NaoConforme = 2,
    NaoAplicavel = 3
}

// Documento não lista vocabulário literal para o "status" da execução da inspeção (mesma lacuna
// já registrada em StatusApr/StatusPgr/StatusPt/StatusControleRisco) — proposta própria.
public enum StatusInspecao
{
    EmAndamento = 1,
    // Concluída só existe depois de assinada (FinalizarDocumentoCommand). Valor 2 preservado por causa
    // dos dados já gravados; o status intermediário entra como 3.
    Concluida = 2,
    // "Finalizar" valida o checklist e trava a edição, mas a inspeção só vira Concluída com a assinatura.
    AguardandoAssinatura = 3
}

// Seção 25 da Base de Conhecimento (linhas 620-643) não lista vocabulário fechado para a "origem"
// da não conformidade — proposta própria (avisar o usuário se quiser outro vocabulário), inspirada
// nas próprias fontes já citadas no documento: inspeção formal (§23/§24), auditoria, denúncia/
// reclamação e observação direta em campo.
public enum OrigemNaoConformidade
{
    Inspecao = 1,
    Auditoria = 2,
    Denuncia = 3,
    ObservacaoDireta = 4,
    Outro = 5
}

// Seção 25 da Base de Conhecimento (linha 641) — vocabulário literal do fluxo de status da NC:
// "Aberta → Em tratamento → Aguardando validação → Encerrada". Ampliado em 2026-08-29 conforme o
// Procedimento de Inspeção Técnica de Campo (§9): Enviada/EmAnalise/Devolvida entram como valores
// NOVOS (5/6/7, não reaproveitam números existentes); EmTratamento foi apenas RENOMEADO para
// EmAndamento (mesmo valor 2, vocabulário do documento) — renomear um nome de enum não afeta dados
// já gravados, só reatribuir o número afetaria. "Atrasada" (§9) não vira valor de status: é
// calculada pelo motor de alertas (ver NaoConformidadeAlertaProvider), mesmo padrão já usado por
// Aso/Treinamento/etc., em vez de duplicar o conceito de vencimento como estado gravado.
public enum StatusNaoConformidade
{
    Aberta = 1,
    EmAndamento = 2,
    AguardandoValidacao = 3,
    Encerrada = 4,
    Enviada = 5,
    EmAnalise = 6,
    Devolvida = 7,
}

// Seção 26 da Base de Conhecimento (linha 660) — vocabulário literal de prioridade do plano de ação:
// "Crítica / Alta / Média / Baixa".
public enum PrioridadeAcao
{
    Critica = 1,
    Alta = 2,
    Media = 3,
    Baixa = 4
}

// §25 lista "ação corretiva" e "ação preventiva" como dois campos da não conformidade (linhas
// 633-634). Decisão de modelagem: em vez de dois campos de texto livre na NC, cada ação vira uma
// linha na entidade genérica AcaoPlano (ver Domain/Entidades/AcaoPlano.cs), marcada com este tipo —
// proposta própria, não literal do documento. "Melhoria" cobre o uso do mesmo AcaoPlano por outros
// módulos futuros (Acidentes, Auditorias) que não se limitam a corretiva/preventiva.
public enum TipoAcaoPlano
{
    Corretiva = 1,
    Preventiva = 2,
    Melhoria = 3,
    // Restabelecimento das condições (08/12/2026): recompor o que um terceiro danificou (ex.: barreira
    // derrubada). Não é corretiva, porque não houve falha da obra a corrigir.
    Restabelecimento = 4
}

// Seção 27 da Base de Conhecimento (linhas 666-670) — vocabulário literal de tipo de ocorrência:
// acidente; incidente; quase acidente; condição insegura; ato inseguro; doença ocupacional.
public enum TipoOcorrencia
{
    Acidente = 1,
    Incidente = 2,
    QuaseAcidente = 3,
    CondicaoInsegura = 4,
    AtoInseguro = 5,
    DoencaOcupacional = 6,
    // Ocorrência cuja(s) vítima(s) não são funcionários (terceiro, visitante, transeunte...). Exige
    // pelo menos uma pessoa externa (AcidentePessoaExterna) e nenhum funcionário com papel Envolvido.
    OcorrenciaComPessoaExterna = 7,
    // Relatório de Registro de Ocorrência (08/12/2026): fato ocorrido FORA da obra, nas proximidades,
    // com pessoa sem vínculo e sem responsabilidade da obra (ex.: queda de ciclista na vala sinalizada
    // do Cuiá). Aba própria em Ocorrências; não entra em dias sem acidente nem em nenhum indicador.
    RegistroOcorrencia = 8
}

// Vínculo da pessoa externa com a obra/empresa.
public enum VinculoPessoaExterna
{
    Terceiro = 1,
    Visitante = 2,
    Transeunte = 3,
    Outro = 4
}

// Desfecho da ocorrência para a pessoa externa.
public enum ResultadoPessoaExterna
{
    SemLesao = 1,
    Lesao = 2,
    Obito = 3
}

// Papel do funcionário na ocorrência. Testemunha não entra no G-RH nem na taxa de gravidade.
public enum PapelEnvolvido
{
    Envolvido = 1,
    Testemunha = 2
}

// Seção 28 da Base de Conhecimento (linhas 702-708) — vocabulário literal de metodologias de
// investigação: análise de causa raiz; 5 Porquês; árvore de causas; fatores contribuintes;
// falhas de barreira.
public enum MetodologiaInvestigacao
{
    AnaliseCausaRaiz = 1,
    CincoPorques = 2,
    ArvoreDeCausas = 3,
    FatoresContribuintes = 4,
    FalhasDeBarreira = 5
}

// Documento não lista vocabulário literal para o "status" da investigação do acidente (mesma
// lacuna já registrada em StatusApr/StatusPgr/StatusPt/StatusInspecao/StatusControleRisco) —
// proposta própria (avisar o usuário se quiser outro fluxo).
public enum StatusAcidente
{
    Registrado = 1,
    EmInvestigacao = 2,
    Concluido = 3,
    // Investigação pausada à espera de laudo (ex.: óbito). Anexado ao fim: não renumerar.
    AguardandoLaudo = 4
}

// Classificação de gravidade do acidente, usada para calcular Dias Debitados na Taxa de
// Gravidade (NBR 14280, ver TabelaDiasDebitados). Vocabulário não citado literalmente na Base
// de Conhecimento — proposta própria, mesma natureza de StatusAcidente acima.
// Reunião de análise de acidente no Teams (ReuniaoAnaliseOcorrencia).
public enum SituacaoReuniaoTeams
{
    Pendente = 1,
    Criada = 2,
    NaoCriada = 3
}

public enum GravidadeAcidente
{
    SemAfastamento = 1,
    ComAfastamento = 2,
    IncapacidadePermanenteParcial = 3,
    IncapacidadePermanenteTotal = 4,
    Obito = 5
}

// DDS não tem seção própria na Base de Conhecimento (módulo pedido pelo usuário em 2026-08-20,
// fora do MVP da §47) — mesma lacuna já registrada em StatusApr/StatusPgr/StatusPt/
// StatusInspecao. Proposta própria.
public enum StatusDds
{
    EmAndamento = 1,
    Concluido = 2
}

// Sessão/Turma de Treinamento (04/09) — mesmo vocabulário de StatusDds.
public enum StatusSessaoTreinamento
{
    EmAndamento = 1,
    Concluida = 2
}

// Evidência de presença no DDS — a Fase 1 (2026-08-24) previa "assinatura/foto fora do escopo"
// (ver comentário original em DdsParticipante); trazido para o escopo a pedido do usuário no mesmo
// dia. Pessoa/DocumentoAssinado preservados só para exibir o histórico de registros anteriores a
// 2026-08-31 — a partir dessa data a evidência de presença passou a ser exclusivamente Biometria
// (pedido do usuário), reaproveitando o leitor Futronic FS80H já usado no Motor de Assinatura
// Eletrônica (ver IAutenticacaoBiometriaLocalService).
public enum TipoFotoParticipante
{
    Pessoa = 1,
    DocumentoAssinado = 2,
    Biometria = 3,
    Facial = 4
}

// DDS Semanal (31/08) — reformulação para seguir o modelo "Registro Semanal de DDS" do usuário
// (documento em papel, 2 layouts): cada semana de uma obra tem um registro para empregados próprios
// e, quando aplicável, outro para terceirizados — nunca misturados no mesmo documento (o papel já
// separa por página/formulário inteiro, com bloco de assinatura da empresa terceirizada só na
// segunda versão).
// Pedido do usuário (20/10): opção "Próprios e Terceirizados" para registrar as duas equipes na mesma
// semana — segue as regras de terceirizado (empresa na abertura, responsável da empresa no encerramento).
public enum TipoDdsSemanal
{
    Proprios = 1,
    Terceirizados = 2,
    ProprioseTerceirizados = 3
}

public static class TipoDdsSemanalExtensions
{
    public static bool IncluiTerceirizados(this TipoDdsSemanal tipo) =>
        tipo is TipoDdsSemanal.Terceirizados or TipoDdsSemanal.ProprioseTerceirizados;
}

public enum StatusDdsSemanal
{
    EmAndamento = 1,
    Concluida = 2
}

// Motor Central de Alertas + Cadastro de Ativos (requisito do usuário, 2026-08-25): entidade única
// AtivoSst (ver Domain/Entidades/AtivoSst.cs) com este campo discriminador — em vez de duas tabelas
// separadas (Extintor/Equipamento) — para permitir adicionar novos tipos de ativo no futuro sem
// migration de schema. Distinto de TipoModuloAlerta.Extintor/Equipamento (que classifica o módulo
// dentro do motor de alertas): este enum classifica o registro dentro da tabela AtivoSst.
public enum TipoAtivo
{
    Extintor = 1,
    Equipamento = 2
}

// Motor Central de Assinatura Eletrônica (docs/Motor-Assinatura-Eletronica.md, requisito do usuário
// em 2026-08-25): arquitetura final após 2 revisões — biometria digital (leitor FIDO2 por obra) é o
// método principal, crachá/QR+PIN é a reserva automática, WebAuthn por celular próprio é opcional.
// Vocabulário próprio, sem seção literal da Base de Conhecimento.
public enum StatusDocumentoAssinatura
{
    EmAndamento = 1,
    Finalizado = 2,
    Cancelado = 3
}

// Método efetivamente usado por UM signatário em UMA assinatura — distinto de
// MetodoAutenticacaoObra (que é o cardápio de métodos habilitados na obra como um todo).
// CrachaPin/QrCodePin/WebAuthnCelular removidos do sistema em 31/08 (decisão do usuário: único
// método de assinatura é a digital via leitor Futronic FS80H). Ainda em fase de testes, sem nenhuma
// assinatura real registrada por esses métodos — removidos por completo (não reservados), ao
// contrário do que se faria se já houvesse dado histórico a preservar.
public enum MetodoAutenticacaoAssinatura
{
    Biometria = 1,
    // Assinatura em um clique do usuário logado (ex.: entregador de EPI assinando com a própria
    // sessão) — não é um método do "cardápio" por obra (MetodoAutenticacaoObra), pois não depende
    // de hardware/kiosque: está sempre disponível para quem já está autenticado no app.
    SessaoLogada = 5,
    // Reconhecimento facial via Azure Face API (docs/superpowers/specs/2026-09-04-assinatura-facial-
    // azure-design.md) — método adicional ao Futronic, não o substitui. Diferente da Biometria (match
    // local no dispositivo), o match aqui acontece na nuvem (Face - Identify).
    ReconhecimentoFacial = 6
}

// Função em que a pessoa assina um documento que tem mais de um campo de assinatura (02/10, pedido
// do usuário): no Registro Semanal de DDS o técnico de segurança assina separadamente como
// "Responsável/Treinador pelo DDS" e como "Responsável da Obra/SST". Nulo = assinatura comum
// (participante, recebedor etc.), que é o caso de todos os documentos anteriores.
public enum PapelAssinatura
{
    ResponsavelDds = 1,
    ResponsavelObraSst = 2,
    // PGR gerado pela EAP: quem prepara escolhe o técnico de segurança da obra e o engenheiro; cada um assina com a
    // própria sessão e o papel distingue as duas assinaturas do mesmo documento.
    TecnicoSegurancaPgr = 3,
    EngenheiroSegurancaPgr = 4,
    // Instrutor da turma de treinamento: assina o certificado com o perfil de instrutor (pode ser de outra obra).
    Instrutor = 5,
    // APR por biometria (05/11): elaboração e supervisão; envolvido assina sem papel.
    AprElaboracao = 6,
    AprSupervisao = 7,
    // Ordem de Serviço (16/11): o técnico (ou, na integração, o instrutor) assina só por biometria (digital ou
    // facial). Não é o dono do documento; a identidade é conferida contra a obra da OS ou o instrutor da integração.
    TecnicoSegurancaOs = 8,
    // Fim da assinatura por login (10/12/2026): o técnico ou engenheiro de segurança assina a entrega/devolução de EPI
    // e a entrega de uniforme por facial ou digital. Não é o dono do documento; a função dele é conferida no servidor.
    // Assinaturas antigas por sessão logada continuam valendo como "do responsável".
    ResponsavelSst = 9,
}

// Formação do instrutor de treinamento; sai impressa no certificado.
public enum FormacaoInstrutor
{
    TecnicoSegurancaTrabalho = 1,
    EngenheiroSegurancaTrabalho = 2,
}

// Conselho do registro profissional do instrutor (MTE para técnico, CREA para engenheiro).
public enum ConselhoInstrutor
{
    Mte = 1,
    Crea = 2,
}

// [Flags] em Obra.MetodosAutenticacaoHabilitados: cada obra decide se aceita assinatura (Biometria,
// via Futronic; ReconhecimentoFacial, via Azure Face API) ou não (Nenhum). CrachaPin/QrCodePin/
// WebAuthnCelular removidos em 31/08 junto com os métodos correspondentes (ver
// MetodoAutenticacaoAssinatura acima).
[Flags]
public enum MetodoAutenticacaoObra
{
    Nenhum = 0,
    Biometria = 1,
    ReconhecimentoFacial = 2
}

// Ficha de EPI reformulada (docs/superpowers/specs/2026-08-27-ficha-epi-reformulada-design.md) —
// espelha exatamente as opções da coluna "Motivo" do modelo oficial AHBT-FIC-SSO-XXX-00.
public enum MotivoEntregaEpi
{
    Inicial,
    Dano,
    Extravio,
    Vencimento,
    TrocaDeFuncao,
}

// Fase 3 da reformulação do módulo EPI (estoque segmentado por Obra) — classifica cada linha do
// ledger MovimentacaoEstoqueEpi. SaidaEntrega/DevolucaoEntrada são geradas automaticamente pelos
// commands de EntregaEpi; EntradaManual e AjusteManual vêm da tela de estoque.
public enum TipoMovimentacaoEstoqueEpi
{
    EntradaManual = 0,
    SaidaEntrega = 1,
    DevolucaoEntrada = 2,
    AjusteManual = 3,
    IntegracaoGsupri = 4,
    // Transferência entre obras (especificação 21/10/2026): sai de uma obra e entra na outra.
    TransferenciaSaida = 5,
    TransferenciaEntrada = 6,
    // Transferência feita para corrigir lançamento na obra errada (motivo obrigatório); mesmo efeito
    // no saldo, mas destacada no histórico e na auditoria.
    CorrecaoLancamentoSaida = 7,
    CorrecaoLancamentoEntrada = 8,
}

// EPC (pedido do usuário, 04/09) — mesmo vocabulário de TipoMovimentacaoEstoqueEpi, só que
// "SaidaInstalacao"/"RetornoRemocao" em vez de "SaidaEntrega"/"DevolucaoEntrada", já que o EPC não é
// entregue a um funcionário — é instalado/removido de uma Obra.
public enum TipoMovimentacaoEstoqueEpc
{
    EntradaManual = 0,
    SaidaInstalacao = 1,
    RetornoRemocao = 2,
    AjusteManual = 3,
    IntegracaoGsupri = 4,
}

public enum StatusInspecaoEpc
{
    Conforme = 1,
    NaoConforme = 2,
}

// Motor de Aplicabilidade Legal (requisito do usuário, 2026-08-29) — classifica o requisito legal
// cadastrado por qual tipo de obrigação ele gera quando aplicável. Vocabulário próprio: a Base de
// Conhecimento não define essa taxonomia, e o conteúdo jurídico real (quais normas, quais critérios)
// não é gerado por este sistema — só o cadastro estruturado que QSMS/jurídico preenche e valida.
public enum CategoriaRequisitoLegal
{
    Treinamento = 1,
    Epi = 2,
    Exame = 3,
    Documento = 4,
    Inspecao = 5
}

public enum StatusRequisitoLegal
{
    Ativo = 1,
    Revogado = 2,
    // Carregado do texto oficial da NR (RequisitosLegaisNrSeeder) e ainda não validado por QSMS:
    // não entra no plano de ação da IA nem no motor de aplicabilidade até virar Ativo.
    EmRevisao = 3
}

// Um requisito legal pode ter vários critérios (qualquer um satisfeito já torna aplicável — lógica
// OU, decisão própria de escopo): cada critério aponta para UM fator (Perigo do PGR, Função,
// Equipamento por TipoAtivo, ou resposta de um item do questionário por obra).
public enum TipoCriterioAplicabilidade
{
    Perigo = 1,
    Funcao = 2,
    Equipamento = 3,
    ItemQuestionario = 4
}

// Módulo CIPA (NR-5, requisito do usuário, 2026-08-31) — ver disclosure em Domain/Entidades/Cipa/Cipa.cs.
public enum StatusProcessoEleitoralCipa
{
    Convocado = 1,
    InscricoesAbertas = 2,
    InscricoesEncerradas = 3,
    VotacaoRealizada = 4,
    Apurado = 5,
    Encerrado = 6,
    // Urna biométrica (16/11/2026): votação aberta no tablet do canteiro.
    VotacaoAberta = 7
}

public enum MetodoIdentificacaoEleitorCipa
{
    Digital = 1,
    Facial = 2,
    Mesario = 3
}

public enum StatusCandidatoCipa
{
    Inscrito = 1,
    Deferido = 2,
    Indeferido = 3,
    Eleito = 4,
    Suplente = 5,
    NaoEleito = 6
}

public enum OrigemMembroCipa
{
    Empregador = 1,
    Empregado = 2
}

public enum CargoMembroCipa
{
    Titular = 1,
    Suplente = 2,
    Presidente = 3,
    VicePresidente = 4,
    Secretario = 5
}

public enum TipoReuniaoCipa
{
    Ordinaria = 1,
    Extraordinaria = 2
}

public enum StatusReuniaoCipa
{
    Agendada = 1,
    Realizada = 2,
    AtaRegistrada = 3
}

// Módulo Uniforme (docs/superpowers/specs/2026-09-07-modulo-uniforme-design.md) — motivos da
// entrega, equivalente a MotivoEntregaEpi mas sem "Vencimento" (uniforme não tem CA/validade
// certificada) e com "Desgaste" no lugar de "Dano" (linguagem mais natural para uniforme).
public enum MotivoEntregaUniforme
{
    Inicial = 0,
    Desgaste = 1,
    Extravio = 2,
    TrocaDeFuncao = 3,
}

// Classifica cada linha do ledger MovimentacaoEstoqueUniforme. Sem DevolucaoEntrada (sem fluxo de
// devolução neste módulo) — equivalente reduzido de TipoMovimentacaoEstoqueEpi.
public enum TipoMovimentacaoEstoqueUniforme
{
    EntradaManual = 0,
    SaidaEntrega = 1,
    AjusteManual = 2,
    IntegracaoGsupri = 4,
}

// Pop-up de novidades da versão (requisito do usuário, 18/09) — classifica cada item para escolher
// o ícone/cor exibido no mock aprovado (correção = verde/bug, melhoria e novidade = azul/destaque).
public enum CategoriaNovidade
{
    Correcao = 1,
    Melhoria = 2,
    Novidade = 3
}

// Módulo Terceirizado (docs/superpowers/specs/2026-09-18-modulo-terceirizado-design.md).
public enum StatusEmpresa
{
    Ativa = 1,
    Inativa = 2
}

// Analista de Documentação (17/12/2026): empreiteira tem PGR/PCMSO próprios e funcionários; prestador PJ
// (MEI/empresa de uma pessoa) é o próprio trabalhador — dispensa PGR próprio (NR-1 1.8), mas exige ASO.
public enum TipoEmpresaTerceirizada
{
    Empreiteira = 1,
    PrestadorPj = 2
}

// Parecer da empresa inteira dado pelo Analista de Documentação. NaoApta = empresa bloqueada (decisão do
// usuário em 17/12/2026), salvo liberação por exceção registrada.
public enum ParecerEmpresa
{
    NaoAnalisada = 0,
    Apta = 1,
    NaoApta = 2
}

public enum StatusContrato
{
    Validado = 1,
    Encerrado = 2,
    Cancelado = 3
}

// Lançamento retroativo de certificados (pedido do usuário, 22/09): a obra já está em andamento e
// os trabalhadores chegaram com treinamentos feitos antes, muitas vezes por terceiros. Distinguir a
// origem importa juridicamente — emitir o certificado no modelo AAHBRANT para um curso que a
// AAHBRANT não ministrou seria atestar treinamento alheio. Por isso Externo bloqueia a emissão do
// modelo próprio (ver ExportarCertificadoTreinamentoQuery) e exige o arquivo original anexado.
public enum OrigemCertificadoTreinamento
{
    Aahbrant = 1,
    Externo = 2
}

public enum MotivoPlanoIntegracao
{
    Admissao = 1,
    TrocaFuncao = 2,
    TransferenciaObra = 3
}

public enum StatusPlanoIntegracao
{
    Aberto = 1,
    Concluido = 2,
    Cancelado = 3,
    // Troca de função/transferência de quem já tinha o pacote em dia: sem ficha, mas fica o registro (gravado como inteiro).
    Dispensado = 4
}

public enum StatusReservaEpi
{
    Ativa = 1,
    Entregue = 2,
    Cancelada = 3
}

// Dedo de cada digital cadastrada no leitor Futronic (pedido do usuário, 21/10): a ficha do
// trabalhador cadastra o polegar direito e o polegar esquerdo em botões separados, e cada um só pode
// ser cadastrado uma vez. 29/10: na tela passou a ser o indicador esquerdo/direito; os nomes do enum
// ficaram como estão porque o banco grava o número. NaoInformado cobre os cadastros feitos antes desta separação (um só
// template por trabalhador, sem registro do dedo) e o fluxo antigo pós-criação do funcionário.
public enum DedoBiometria
{
    NaoInformado = 0,
    PolegarDireito = 1,
    PolegarEsquerdo = 2,
}

// Cursos obrigatórios por função a partir do PGR (21/10): só Aprovado conta para a aptidão.
public enum StatusCursoObrigatorio
{
    Sugerido = 1,
    Aprovado = 2,
    Recusado = 3,
}

public enum OrigemCursoObrigatorio
{
    Pgr = 1,
    Manual = 2,
}

// Pop-up de pendências automáticas por obra (03/11).
public enum TipoPendenciaAutomatica
{
    RecadastroFacial = 1,
    DigitaisIncompletas = 2,
}

public enum FrequenciaPendenciaAutomatica
{
    TodaEntrada = 1,
    UmaVezPorDia = 2,
}

public enum TipoCamera
{
    Canteiro = 1,
    Portaria = 2,
}

// De onde vem a imagem da câmera: do navegador do tablet (tela Monitorar) ou lida direto da câmera IP pelo
// agente instalado na obra (RTSP). As câmeras já cadastradas são Navegador.
public enum FonteCamera
{
    Navegador = 0,
    Rtsp = 1,
}

// Parte da imagem da câmera IP que a análise usa. Câmera de duas lentes (ex.: A31) entrega as lentes empilhadas numa imagem só;
// cadastrar uma câmera por metade evita contar a mesma pessoa duas vezes. O recorte é feito pelo agente (ffmpeg).
public enum ParteImagemCamera
{
    Inteira = 0,
    MetadeSuperior = 1,
    MetadeInferior = 2,
}

// Último estado gravado para a câmera. A situação mostrada na tela é calculada na consulta (ver ListarCamerasQuery),
// porque depende também do último contato do agente.
public enum SituacaoConexaoCamera
{
    Desconhecida = 0,
    RecebendoImagem = 1,
}

public enum SituacaoOcorrenciaEpi
{
    Nova = 1,
    Conferida = 2,
    FalsoAlerta = 3,
}

public enum ConfiancaAnaliseEpi
{
    Baixa = 1,
    Media = 2,
    Alta = 3,
}

// Decisão do técnico/engenheiro de segurança sobre o capacete sugerido para uma função (por obra).
public enum DecisaoVinculoCapacete
{
    Aprovado = 1,
    Recusado = 2,
}

// Cor do capacete esperada para uma função (padrão AAHBRANT) e cor vista pela câmera.
// SemPadrao (0): a função não tem cor definida; na ocorrência a cor vista "outra/indefinida" não se grava (fica nulo).
public enum CorCapacete
{
    SemPadrao = 0,
    Branco = 1,
    Amarelo = 2,
    Azul = 3,
    Verde = 4,
    Vermelho = 5,
    Laranja = 6,
    Marrom = 7,
    Cinza = 8,
}

// Tipo da CAT (Comunicação de Acidente de Trabalho), como no formulário do INSS. 09/12/2026.
public enum TipoCat
{
    Inicial = 1,
    Reabertura = 2,
    ComunicacaoObito = 3
}

// Situação do prazo da CAT de uma ocorrência (calculada, não gravada — ver PrazoCatAcidente).
public enum SituacaoCat
{
    NaoSeAplica = 0,
    AguardandoEmissao = 1,
    PrazoEncerrado = 2,
    EmitidaNoPrazo = 3,
    EmitidaForaDoPrazo = 4,
    // CAT registrada só com o número (cadastro anterior a 09/12/2026, sem data de emissão).
    Emitida = 5
}

// Anexos que o formulário do PFACS (BR-ST-RE-058 V.8, p. 2) torna obrigatórios conforme a atividade crítica.
public enum TipoAnexoPfacs
{
    AncoragemArt = 1,
    ControleCordas = 2,
    PlanoRigging = 3,
    ProjetoAndaimeArt = 4,
    PlanoDemolicaoArt = 5,
    Outro = 99
}

// Campos de marcar do formulário de Direito de Recusa (BR-ST-RE-028 v.06).
public enum OrigemDireitoRecusa
{
    Gp = 1,
    Rotina = 2,
    Engenharia = 3
}

[Flags]
public enum RiscoDireitoRecusa
{
    Nenhum = 0,
    OrganizacaoLimpeza = 1,
    BloqueioEnergiaZero = 2,
    QuedaAltura = 4,
    PartesMoveis = 8,
    Outro = 16
}

// Calculada a partir das avaliações (RegrasDireitoRecusa.Situacao), não é gravada.
public enum SituacaoDireitoRecusa
{
    AguardandoGestao = 1,
    AguardandoSst = 2,
    GestaoRever = 3,
    AguardandoEncerramento = 4,
    Encerrado = 5
}
