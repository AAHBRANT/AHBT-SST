using AAHBRANT.SST.Domain.Entidades;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.Common.Interfaces;

// Abstração que a Application depende (não referencia Infrastructure/EF Core diretamente,
// preservando a regra de dependência do Clean Architecture). Implementada por SstDbContext.
public interface IAppDbContext
{
    DbSet<IntegracaoAtendimento> IntegracoesAtendimento { get; }
    DbSet<ParticipanteIntegracao> ParticipantesIntegracao { get; }
    DbSet<IntegracaoEtapa> IntegracaoEtapas { get; }
    DbSet<PeriodoEtapaIntegracao> PeriodosEtapaIntegracao { get; }
    DbSet<RegistroIntegracao> RegistrosIntegracao { get; }
    DbSet<NaoAssinouEtapaIntegracao> NaoAssinouEtapasIntegracao { get; }
    DbSet<TokenCapturaFoto> TokensCapturaFoto { get; }
    DbSet<AssinaturaInstrutorSessaoTreinamento> AssinaturasInstrutorSessaoTreinamento { get; }
    DbSet<Obra> Obras { get; }
    DbSet<Setor> Setores { get; }
    DbSet<Equipe> Equipes { get; }
    DbSet<Funcao> Funcoes { get; }
    DbSet<Trabalhador> Trabalhadores { get; }

    DbSet<PerfilAcesso> PerfisAcesso { get; }
    DbSet<Permissao> Permissoes { get; }
    DbSet<PerfilAcessoPermissao> PerfisAcessoPermissoes { get; }
    DbSet<Usuario> Usuarios { get; }
    DbSet<UsuarioPerfilObra> UsuariosPerfilObra { get; }
    DbSet<TrilhaAuditoria> TrilhaAuditoria { get; }

    DbSet<Aso> Asos { get; }
    DbSet<ExameComplementar> ExamesComplementares { get; }
    DbSet<AptidaoAtividadeEspecifica> AptidoesAtividadeEspecifica { get; }
    DbSet<PcmsoDetalhe> PcmsoDetalhes { get; }
    DbSet<ExameFuncaoObra> ExamesFuncaoObra { get; }
    DbSet<PcmsoRevisao> PcmsoRevisoes { get; }
    DbSet<ImpactoPcmsoRevisaoPgr> ImpactosPcmsoRevisaoPgr { get; }
    DbSet<LeituraDocumentoIa> LeiturasDocumentoIa { get; }
    DbSet<CursoTreinamento> CursosTreinamento { get; }
    DbSet<Treinamento> Treinamentos { get; }
    DbSet<ArquivoCertificadoTreinamento> ArquivosCertificadoTreinamento { get; }
    DbSet<LeituraNumeroCertificado> LeiturasNumeroCertificado { get; }
    DbSet<ConfiguracaoReleituraCertificado> ConfiguracoesReleituraCertificado { get; }
    DbSet<ArquivoAso> ArquivosAso { get; }
    DbSet<TermoCompromissoEpiManual> TermosCompromissoEpiManual { get; }
    DbSet<MatrizTreinamentoFuncao> MatrizTreinamentoFuncoes { get; }
    DbSet<RegraCursoObrigatorio> RegrasCursoObrigatorio { get; }
    DbSet<CursoObrigatorioFuncaoObra> CursosObrigatoriosFuncaoObra { get; }
    DbSet<SessaoTreinamento> SessoesTreinamento { get; }
    DbSet<ParticipanteSessaoTreinamento> ParticipantesSessaoTreinamento { get; }
    DbSet<FotoEvidenciaSessaoTreinamento> FotosEvidenciaSessaoTreinamento { get; }
    DbSet<CatalogoEpi> CatalogoEpis { get; }
    DbSet<EntregaEpi> EntregasEpi { get; }
    DbSet<MatrizEpiFuncao> MatrizEpiFuncoes { get; }
    DbSet<VinculoCapaceteFuncao> VinculosCapaceteFuncao { get; }
    DbSet<EstoqueEpi> EstoquesEpi { get; }
    DbSet<MovimentacaoEstoqueEpi> MovimentacoesEstoqueEpi { get; }
    DbSet<ReservaEpi> ReservasEpi { get; }
    DbSet<PlanoIntegracao> PlanosIntegracao { get; }
    DbSet<SolicitacaoReposicaoEpi> SolicitacoesReposicaoEpi { get; }
    DbSet<ArquivoContrato> ArquivosContrato { get; }
    DbSet<DocumentoExigidoEmpresa> DocumentosExigidosEmpresa { get; }
    DbSet<DocumentoEmpresaTerceirizada> DocumentosEmpresaTerceirizada { get; }
    DbSet<ArquivoDocumentoEmpresaTerceirizada> ArquivosDocumentoEmpresaTerceirizada { get; }
    DbSet<CatalogoEpc> CatalogoEpcs { get; }
    DbSet<InstalacaoEpc> InstalacoesEpc { get; }
    DbSet<EstoqueEpc> EstoquesEpc { get; }
    DbSet<MovimentacaoEstoqueEpc> MovimentacoesEstoqueEpc { get; }
    DbSet<CatalogoUniforme> CatalogoUniformes { get; }
    DbSet<EstoqueUniforme> EstoquesUniforme { get; }
    DbSet<MovimentacaoEstoqueUniforme> MovimentacoesEstoqueUniforme { get; }
    DbSet<MatrizUniformeFuncao> MatrizUniformeFuncoes { get; }
    DbSet<TrabalhadorTamanhoUniforme> TrabalhadorTamanhosUniforme { get; }
    DbSet<EntregaUniforme> EntregasUniforme { get; }
    DbSet<Alerta> Alertas { get; }
    DbSet<AlertaHistoricoEnvio> AlertaHistoricoEnvios { get; }
    DbSet<RegraAlerta> RegrasAlerta { get; }
    DbSet<CalendarioEventoTeams> CalendariosEventosTeams { get; }
    DbSet<Evidencia> Evidencias { get; }

    DbSet<Atividade> Atividades { get; }
    DbSet<AtividadeEpc> AtividadeEpcs { get; }
    DbSet<AtividadeDocumento> AtividadeDocumentos { get; }
    DbSet<AtividadeItemOs> AtividadeItensOs { get; }
    DbSet<AtividadeFuncao> AtividadesFuncoes { get; }
    DbSet<Ghe> Ghes { get; }
    DbSet<GheFuncao> GheFuncoes { get; }
    DbSet<Perigo> Perigos { get; }
    DbSet<Risco> Riscos { get; }
    DbSet<MedidaPrevencao> MedidasPrevencao { get; }
    DbSet<RiscoTrabalhadorExposto> RiscoTrabalhadorExpostos { get; }
    DbSet<MatrizRiscoConfig> MatrizRiscoConfigs { get; }
    DbSet<MatrizRiscoCelula> MatrizRiscoCelulas { get; }

    DbSet<Pgr> Pgrs { get; }
    DbSet<GeracaoPgrEap> GeracoesPgrEap { get; }
    DbSet<PlanoAcaoItem> PlanoAcaoItens { get; }
    DbSet<PgrRevisao> PgrRevisoes { get; }

    DbSet<TagIdentificacao> TagsIdentificacao { get; }
    DbSet<AreaSst> AreasSst { get; }

    DbSet<Apr> Aprs { get; }
    DbSet<AprEtapa> AprEtapas { get; }
    DbSet<AprEtapaRisco> AprEtapaRiscos { get; }
    DbSet<AprResponsavel> AprResponsaveis { get; }
    DbSet<AprAssinatura> AprAssinaturas { get; }

    DbSet<PermissaoTrabalho> PermissoesTrabalho { get; }
    DbSet<PermissaoTrabalhoPreRequisito> PermissaoTrabalhoPreRequisitos { get; }
    DbSet<PermissaoTrabalhoTipoTrabalho> PermissaoTrabalhoTiposTrabalho { get; }
    DbSet<PermissaoTrabalhoVerificacao> PermissaoTrabalhoVerificacoes { get; }
    DbSet<PermissaoTrabalhoEpi> PermissaoTrabalhoEpis { get; }
    DbSet<PermissaoTrabalhoEpc> PermissaoTrabalhoEpcs { get; }
    DbSet<PermissaoTrabalhoRiscoCritico> PermissaoTrabalhoRiscosCriticos { get; }
    DbSet<PermissaoTrabalhoResponsavel> PermissaoTrabalhoResponsaveis { get; }

    DbSet<ChecklistModelo> ChecklistModelos { get; }
    DbSet<ChecklistModeloItem> ChecklistModeloItens { get; }
    DbSet<Inspecao> Inspecoes { get; }
    DbSet<InspecaoItemResposta> InspecaoItemRespostas { get; }
    DbSet<InspecaoItemFotoAdicional> InspecaoItemFotosAdicionais { get; }
    DbSet<ContatoEmailRelatorio> ContatosEmailRelatorio { get; }
    DbSet<EnvioEmailInspecao> EnviosEmailInspecao { get; }
    DbSet<ContatoObra> ContatosObra { get; }
    DbSet<EnvioDocumento> EnviosDocumento { get; }
    DbSet<RastreioEnvioWhatsApp> RastreiosEnvioWhatsApp { get; }

    DbSet<Alojamento> Alojamentos { get; }
    DbSet<AlojamentoMorador> AlojamentoMoradores { get; }
    DbSet<ConfiguracaoAlojamento> ConfiguracoesAlojamento { get; }
    DbSet<Veiculo> Veiculos { get; }
    DbSet<Camera> Cameras { get; }
    DbSet<OcorrenciaEpiCamera> OcorrenciasEpiCamera { get; }
    DbSet<AgenteCamera> AgentesCamera { get; }
    DbSet<EquipamentoCamera> EquipamentosCamera { get; }
    DbSet<TesteConexaoCamera> TestesConexaoCamera { get; }
    DbSet<SessaoAoVivoCamera> SessoesAoVivoCamera { get; }
    DbSet<OrdemServico> OrdensServico { get; }
    DbSet<TemaInspecao> TemasInspecao { get; }
    DbSet<ItemInspecionavel> ItensInspecionaveis { get; }

    // Qualificação explícita necessária: "Dds" sem prefixo é ambíguo aqui — a namespace
    // AAHBRANT.SST.Application.Dds (Commands/Queries deste módulo) sombreia o tipo importado por
    // using, já que ela é encontrada em um nível de namespace mais interno.
    DbSet<Domain.Entidades.Dds> Dds { get; }
    DbSet<DdsAtividade> DdsAtividades { get; }
    DbSet<DdsItemChecklist> DdsItensChecklist { get; }
    DbSet<DdsParticipante> DdsParticipantes { get; }
    DbSet<DdsFuncionarioSelecionado> DdsFuncionariosSelecionados { get; }
    DbSet<DdsSemanal> DdsSemanais { get; }
    DbSet<CronogramaMensalDds> CronogramasMensaisDds { get; }
    DbSet<CronogramaMensalDdsRevisao> CronogramasMensaisDdsRevisoes { get; }
    DbSet<CatalogoTemaDds> CatalogosTemaDds { get; }
    DbSet<TemaDdsAgendado> TemasDdsAgendados { get; }
    DbSet<ReuniaoAnaliseOcorrencia> ReunioesAnaliseOcorrencia { get; }
    DbSet<DdsFotoEvidencia> DdsFotosEvidencia { get; }

    DbSet<NaoConformidade> NaoConformidades { get; }
    DbSet<EventoNcGQuali> EventosNcGQuali { get; }
    DbSet<AcaoPlano> AcoesPlano { get; }

    DbSet<Acidente> Acidentes { get; }
    DbSet<AcidenteFoto> AcidentesFotos { get; }
    DbSet<AcidenteEnvolvido> AcidentesEnvolvidos { get; }
    DbSet<AcidentePessoaExterna> AcidentesPessoasExternas { get; }
    DbSet<AcidenteCatComprovante> AcidentesCatComprovantes { get; }
    DbSet<AcidenteDocumento> AcidentesDocumentos { get; }
    DbSet<RegistroHhtMensal> RegistrosHhtMensais { get; }

    DbSet<AtivoSst> AtivosSst { get; }

    DbSet<DocumentoAssinatura> DocumentosAssinatura { get; }
    DbSet<DocumentoSignatario> DocumentoSignatarios { get; }
    DbSet<DispositivoAgenteBiometrico> DispositivosAgenteBiometrico { get; }
    DbSet<DesafioBiometria> DesafiosBiometria { get; }
    DbSet<TemplateBiometricoFutronic> TemplatesBiometricoFutronic { get; }
    DbSet<PerfilInstrutor> PerfisInstrutor { get; }
    DbSet<FotoCadastroFacial> FotosCadastroFacial { get; }
    DbSet<HistoricoFuncaoTrabalhador> HistoricosFuncaoTrabalhador { get; }
    DbSet<FalhaReconhecimentoFacial> FalhasReconhecimentoFacial { get; }
    DbSet<PropostaAcaoAssinatura> PropostasAcaoAssinatura { get; }
    DbSet<RelatorioGerado> RelatoriosGerados { get; }
    DbSet<RelatorioEnvio> RelatorioEnvios { get; }
    DbSet<DestinatarioRelatorio> DestinatariosRelatorio { get; }
    DbSet<ExecucaoRelatorioAgendado> ExecucoesRelatorioAgendado { get; }

    DbSet<IdempotenciaRegistro> IdempotenciaRegistros { get; }

    DbSet<RequisitoLegal> RequisitosLegais { get; }
    DbSet<RequisitoLegalCriterio> RequisitoLegalCriterios { get; }
    DbSet<ItemQuestionarioAplicabilidade> ItensQuestionarioAplicabilidade { get; }
    DbSet<RespostaQuestionarioAplicabilidade> RespostasQuestionarioAplicabilidade { get; }

    DbSet<DimensionamentoCipa> DimensionamentosCipa { get; }
    DbSet<ProcessoEleitoralCipa> ProcessosEleitoraisCipa { get; }
    DbSet<EleitorCipa> EleitoresCipa { get; }
    DbSet<VotoCipa> VotosCipa { get; }
    DbSet<CandidatoCipa> CandidatosCipa { get; }
    DbSet<MembroCipa> MembrosCipa { get; }
    DbSet<TreinamentoCipa> TreinamentosCipa { get; }
    DbSet<ReuniaoCipa> ReunioesCipa { get; }
    DbSet<ParticipanteReuniaoCipa> ParticipantesReuniaoCipa { get; }
    DbSet<InspecaoCipa> InspecoesCipa { get; }
    DbSet<EventoSipat> EventosSipat { get; }
    DbSet<AtividadeSipat> AtividadesSipat { get; }

    DbSet<MaterialApoio> MateriaisApoio { get; }

    DbSet<ContadorDocumento> ContadoresDocumento { get; }
    DbSet<SuporteIaSolicitacao> SuporteIaSolicitacoes { get; }
    DbSet<Empresa> Empresas { get; }
    DbSet<Contrato> Contratos { get; }
    DbSet<ContratoVagaFuncao> ContratoVagasFuncao { get; }

    DbSet<NovidadeVersao> NovidadesVersao { get; }
    DbSet<ConfiguracaoPendenciaAutomatica> ConfiguracoesPendenciaAutomatica { get; }
    DbSet<ConfiguracaoEnvioAgendado> ConfiguracoesEnvioAgendado { get; }
    DbSet<PausaEnvioObra> PausasEnvioObra { get; }
    DbSet<ParalisacaoObra> ParalisacoesObra { get; }
    DbSet<DocumentoExigenciaCliente> DocumentosExigenciaCliente { get; }
    DbSet<Pfacs> Pfacs { get; }
    DbSet<PfacsAnexo> PfacsAnexos { get; }
    DbSet<DireitoRecusa> DireitosRecusa { get; }
    DbSet<CompetenciaExigenciaCliente> CompetenciasExigenciaCliente { get; }
    DbSet<DesvioExigenciaCliente> DesviosExigenciaCliente { get; }
    DbSet<ConfiguracaoEstoqueEpi> ConfiguracoesEstoqueEpi { get; }
    DbSet<NovidadeVersaoItem> NovidadesVersaoItens { get; }
    DbSet<NovidadeVisualizacao> NovidadesVisualizacao { get; }

    DbSet<TituloCbo> TitulosCbo { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

    // Descarta entidades rastreadas que não foram salvas (ex.: após uma falha de SaveChangesAsync) —
    // usado por lotes que reusam o mesmo contexto entre itens independentes (ImportarColaboradoresGrhCommand),
    // onde uma entidade que falhou ao salvar ficaria presa no rastreamento e derrubaria toda tentativa
    // seguinte no mesmo lote.
    void DescartarAlteracoesPendentes();

    // Exclusão FÍSICA da entidade (e só dela, por referência) no próximo SaveChanges. O padrão do sistema é
    // exclusão lógica (SstDbContext.AplicarAuditoria converte todo Remove em Ativo=false); este é o caminho
    // explícito e restrito para quando o usuário pediu apagar de verdade. Marque também cada dependente carregado.
    void MarcarExclusaoFisica<T>(T entidade) where T : class;

    // Escopo por obra do usuário atual (o mesmo que o filtro global aplica), exposto para as
    // entidades que NÃO têm filtro global por ObraId e chegam à obra só pelo Trabalhador (Aso,
    // ExameComplementar, Aptidão, Treinamento, EntregaEpi...). Ficaram fora do filtro global de
    // propósito — filtrar pela navegação até Trabalhador esconde o histórico de desligados — e por
    // isso cada handler precisa aplicar o escopo explicitamente (auditoria de 09/10/2026: nenhum
    // aplicava). Use as extensões de Common/Seguranca/EscopoObra.cs em vez destes membros direto.
    bool EscopoObraGlobal { get; }
    IReadOnlyList<Guid> ObrasNoEscopo { get; }
}
