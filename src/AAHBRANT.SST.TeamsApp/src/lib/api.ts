import { anexarDadosFoto, dadosEvidencia, type DadosFoto } from './dadosFoto';
import type { CredencialLeitura } from './agenteBiometricoLocal';
import { localizacaoParaCorpo, obterLocalizacaoAssinatura } from './localizacaoAssinatura';
import { API_BASE_URL } from './apiBase';
import { montarHeadersAuth } from './authHeaders';
import { headersAuthSemLogin } from './browserAuth';
import { marcarSilenciosa } from './interceptadorErroServidor';
import { syncFetchBlob, syncFetchJson, syncMutateJson, syncMutateMultipart } from './offline/syncEngine';

export const StatusObra = {
  Planejada: 1,
  EmAndamento: 2,
  Paralisada: 3,
  Concluida: 4,
  Encerrada: 5,
} as const;

export const statusObraLabel: Record<number, string> = {
  1: 'Planejada',
  2: 'Em andamento',
  3: 'Paralisada',
  4: 'Concluída',
  5: 'Encerrada',
};

export interface Obra {
  id: string;
  codigo: string;
  nome: string;
  cliente?: string | null;
  status: number;
  dataInicio?: string | null;
  dataPrevisaoTermino?: string | null;
  dataTerminoReal?: string | null;
  endereco?: string | null;
  cidade?: string | null;
  uf?: string | null;
  cep?: string | null;
  cnpj?: string | null;
  cnae?: string | null;
  grauRisco?: number | null;
  // CNO (Cadastro Nacional de Obras, Receita Federal).
  cno?: string | null;
  temLogo: boolean;
  // Flags de MetodoAutenticacaoObra (ver MetodoAssinaturaObra abaixo).
  metodosAssinatura: number;
  // Paralisação (20/12) — opcionais por causa do cache offline: sempre ler com `?? null` / `?? []`.
  paralisacaoAtual?: ParalisacaoObra | null;
  periodosParalisacao?: PeriodoParalisacao[];
  // Exigências de SSMA da InterCement (22/12): nulo = a obra não segue.
  exigenciasInterCementDesde?: string | null;
}

// Paralisação de obra (20/12): obra parada sai dos indicadores (DDS, ranking, tendência).
export const MotivoParalisacaoObra = {
  RecessoFeriasColetivas: 1,
  ChuvaClima: 2,
  EmbargoInterdicao: 3,
  FaltaMaterial: 4,
  DecisaoCliente: 5,
  Outro: 6,
} as const;

export const motivoParalisacaoObraLabel: Record<number, string> = {
  1: 'Recesso/férias coletivas',
  2: 'Chuva/clima',
  3: 'Embargo/interdição',
  4: 'Falta de material',
  5: 'Decisão do cliente',
  6: 'Outro',
};

export type SituacaoParalisacaoObra = 'Agendada' | 'EmCurso' | 'Encerrada';

export interface ParalisacaoObra {
  id: string;
  obraId: string;
  dataInicio: string;
  dataRetornoPrevista: string | null;
  retomarAutomaticamente: boolean;
  dataRetorno: string | null;
  motivo: number;
  motivoDescricao: string;
  observacao: string | null;
  statusAnterior: number;
  situacao: SituacaoParalisacaoObra;
  diasParalisados: number;
  registradaPorNome: string | null;
  registradaEmUtc: string;
  retomadaPorNome: string | null;
  retomadaEmUtc: string | null;
  retomadaAutomaticamente: boolean;
}

export interface PeriodoParalisacao {
  inicio: string;
  retorno: string | null;
}

export interface NovaParalisacaoObra {
  motivo: number;
  dataInicio: string;
  dataRetornoPrevista?: string | null;
  retomarAutomaticamente: boolean;
  observacao?: string | null;
}

export interface RetomadaObra {
  dataRetorno?: string | null;
  observacao?: string | null;
}

export interface AtualizacaoParalisacaoObra {
  motivo: number;
  dataInicio: string;
  dataRetornoPrevista: string | null;
  retomarAutomaticamente: boolean;
  dataRetorno: string | null;
  observacao: string | null;
}

export interface FotoCadastroFacial {
  id: string;
  capturadaEm: string;
  hashSha256: string;
}

export interface ResultadoPresencaFacialFila {
  trabalhadorId: string;
  trabalhadorNome: string;
  jaConfirmado: boolean;
  confianca: number | null;
}

export interface FalhaReconhecimentoFacial {
  id: string;
  ocorridaEm: string;
  obraId: string;
  obraNome: string;
  trabalhadorId: string | null;
  trabalhadorNome: string | null;
  motivo: string;
  confiancaPercentual: number | null;
}

export interface CadastroFacialFraco {
  trabalhadorId: string;
  nome: string;
  matricula: string | null;
  obraId: string;
  obraNome: string;
  falhas: number;
  ultimoMotivo: string;
  ultimaFalhaEm: string;
  cadastroEm: string;
}

// Dedo de cada digital cadastrada — espelha DedoBiometria (backend). NaoInformado = cadastros
// anteriores à separação por polegar (21/10) e o cadastro pós-criação do funcionário.
export const DedoBiometria = { NaoInformado: 0, PolegarDireito: 1, PolegarEsquerdo: 2 } as const;
export type DedoBiometria = (typeof DedoBiometria)[keyof typeof DedoBiometria];

export interface DigitalCadastrada {
  dedo: DedoBiometria;
  cadastradaEm: string;
}

export interface StatusCadastroBiometrico {
  temDigital: boolean;
  temFacial: boolean;
  digitalCadastradaEm: string | null;
  facialCadastradoEm: string | null;
  consentimentoBiometriaEm?: string | null;
  consentimentoBiometriaVersao?: string | null;
  consentimentoBiometriaRevogadoEm?: string | null;
  // Opcional: a API antiga (antes de 21/10) não devolve a lista por dedo.
  digitais?: DigitalCadastrada[];
}

export interface DispositivoAgente {
  id: string;
  obraId: string;
  obraNome: string;
  nome: string;
  ultimaSincronizacaoEm?: string | null;
  registradoEm: string;
}

// O segredo só vem nesta resposta (no banco fica o hash): a tela o mostra uma única vez.
export interface RegistroDispositivoAgente {
  dispositivoId: string;
  segredo: string;
}

export const MetodoAssinaturaObra = { Biometria: 1, ReconhecimentoFacial: 2 } as const;

export type NovaObra = Omit<Obra, 'id' | 'dataTerminoReal' | 'temLogo' | 'metodosAssinatura'>;

export const TipoVinculo = {
  Clt: 1,
  Terceirizado: 2,
  Autonomo: 3,
  Estagiario: 4,
  // Profissional PJ que assina e dá curso, mas não é efetivo de obra (04/11/2026).
  PrestadorServico: 5,
} as const;

export const tipoVinculoLabel: Record<number, string> = {
  1: 'CLT',
  2: 'Terceirizado',
  3: 'Autônomo',
  4: 'Estagiário',
  5: 'Prestador de serviço (PJ)',
};

// Quantos trabalhadores ativos podem trabalhar hoje (ASO e treinamentos da função em dia) e por que os demais não.
// Uma pessoa pode ter mais de um motivo, então os motivos não somam o total de bloqueados.
export interface LiberacaoTrabalho {
  ativos: number;
  liberados: number;
  bloqueados: number;
  semAsoValido: number;
  asoSemResultado: number;
  asoInapto: number;
  asoVencido: number;
  semAso: number;
  treinamentoPendente: number;
  pessoasBloqueadas: PessoaBloqueada[];
}

export interface MotivoBloqueio {
  tipo: 'Aso' | 'Treinamento';
  texto: string;
}

export interface PessoaBloqueada {
  trabalhadorId: string;
  nome: string;
  funcao?: string | null;
  obra?: string | null;
  motivos: MotivoBloqueio[];
}

export interface Trabalhador {
  id: string;
  obraId: string;
  setorId?: string | null;
  equipeId?: string | null;
  funcaoId: string;
  /** CBO do cargo no G-RH (08/12/2026). */
  cboCodigo?: string | null;
  nome: string;
  matricula: string | null;
  cpf: string;
  vinculo: number;
  dataAdmissao: string;
  dataDemissao?: string | null;
  turno?: string | null;
  temFoto: boolean;
  temBiometria: boolean;
}

export type NovoTrabalhador = Omit<
  Trabalhador,
  'id' | 'dataDemissao' | 'temFoto' | 'temBiometria'
>;

export interface ImportarColaboradoresGrhResultado {
  totalRecebidos: number;
  totalSincronizados: number;
  erros: string[];
}

export interface ImportarAlojamentosGrhResultado {
  totalRecebidos: number;
  totalSincronizados: number;
  erros: string[];
}

export interface ImportarAsoGrhResultado {
  totalRecebidos: number;
  totalSincronizados: number;
  erros: string[];
}

export const TipoExameAso = {
  Admissional: 1,
  Periodico: 2,
  RetornoAoTrabalho: 3,
  MudancaDeFuncao: 4,
  Demissional: 5,
} as const;

export const tipoExameAsoLabel: Record<number, string> = {
  1: 'Admissional',
  2: 'Periódico',
  3: 'Retorno ao trabalho',
  4: 'Mudança de função',
  5: 'Demissional',
};

export const ResultadoAso = {
  Apto: 1,
  AptoComRestricao: 2,
  Inapto: 3,
  Pendente: 4,
} as const;

export const resultadoAsoLabel: Record<number, string> = {
  1: 'Apto',
  2: 'Apto com restrição',
  3: 'Inapto',
  4: 'Pendente',
};

export interface Aso {
  id: string;
  trabalhadorId: string;
  tipo: number;
  dataExame: string;
  dataValidade: string;
  resultadoStatus: number;
  observacoesClinicas?: string | null;
  medicoNome?: string | null;
  medicoCrm?: string | null;
  // Regra única do ASO vigente (o do exame mais recente da pessoa), marcada pela API. Os demais são superados.
  vigente?: boolean;
  substituidoPorDataExame?: string | null;
}

export type NovoAso = Omit<Aso, 'id' | 'vigente' | 'substituidoPorDataExame'>;

// PR-SST-003 — exames complementares do PCMSO (audiometria, acuidade visual etc.), vinculados
// opcionalmente a um ASO.
export const TipoExameComplementar = {
  Audiometria: 1,
  AcuidadeVisual: 2,
  Espirometria: 3,
  Laboratoriais: 4,
  AvaliacaoClinica: 5,
  ExameEspecifico: 6,
} as const;

export const tipoExameComplementarLabel: Record<number, string> = {
  1: 'Audiometria',
  2: 'Acuidade visual',
  3: 'Espirometria',
  4: 'Laboratoriais',
  5: 'Avaliação clínica',
  6: 'Exame específico',
};

export interface ExameComplementar {
  id: string;
  trabalhadorId: string;
  asoId?: string | null;
  tipo: number;
  // Exame exato do PCMSO da função (ExameFuncaoObra); nulo nos registros antigos ou fora do PCMSO.
  codigoExame?: string | null;
  nomeExame?: string | null;
  dataRealizacao: string;
  dataValidade: string;
  resultado: string;
  observacoes?: string | null;
  responsavelTecnico?: string | null;
}

export type NovoExameComplementar = Omit<ExameComplementar, 'id'>;
export type AtualizarExameComplementarPayload = ExameComplementar;

// PR-SST-003 — aptidão para atividade crítica (ex.: trabalho em altura, espaço confinado),
// distinta do ASO geral: reaproveita ResultadoAso (Apto/Apto com restrição/Inapto/Pendente).
export interface Aptidao {
  id: string;
  trabalhadorId: string;
  atividadeCritica: string;
  aptidao: number;
  dataAvaliacao: string;
  dataValidade?: string | null;
  medicoResponsavel?: string | null;
  observacoes?: string | null;
}

export type NovaAptidao = Omit<Aptidao, 'id'>;
export type AtualizarAptidaoPayload = Aptidao;

export interface Funcao {
  id: string;
  nome: string;
  cboCodigo?: string | null;
  descricao?: string | null;
  // Cor do capacete esperada para a função (0 = sem padrão ... 8 = cinza; ver lib/corCapacete).
  // Ausente em respostas antigas = 0.
  corCapacete?: number;
}

export interface CapaceteSugerido {
  funcaoId: string;
  funcaoNome: string;
  cor: number;
  catalogoEpiId: string;
  epiNome: string;
  temFoto: boolean;
  status: 'pendente' | 'recusado';
}

export type NovaFuncao = Omit<Funcao, 'id'>;

// Sugestão do padrão AAHBRANT por função (corSugerida 0 = o padrão não cobre a função).
export interface SugestaoCorCapaceteApi {
  funcaoId: string;
  nome: string;
  corAtual?: number;
  corSugerida?: number;
  grupo?: string | null;
}

export interface FuncaoDuplicada {
  id: string;
  nome: string;
  cboCodigo?: string | null;
  quantidadeTrabalhadores: number;
}

export interface GrupoFuncaoDuplicada {
  nome: string;
  manter: FuncaoDuplicada;
  remover: FuncaoDuplicada[];
}

export interface FuncaoOrfa {
  id: string;
  nome: string;
}

export interface FuncaoInativaComTrabalhador {
  id: string;
  nome: string;
  quantidadeTrabalhadores: number;
}

export interface FuncaoSemTrabalhador {
  id: string;
  nome: string;
  cboCodigo?: string | null;
  temEpiNaMatriz: boolean;
  temTreinamentoNaMatriz: boolean;
  temUniformeNaMatriz: boolean;
}

export interface Empresa {
  id: string;
  razaoSocial: string;
  nomeFantasia?: string | null;
  cnpj: string;
  tipoServicoPrestado?: string | null;
  contatoNome?: string | null;
  contatoTelefone?: string | null;
  contatoEmail?: string | null;
  status: 'Ativa' | 'Inativa';
  // Analista de Documentação (17/12/2026): tipo da empresa e parecer da empresa inteira.
  tipo: TipoEmpresaTerceirizada;
  parecer: ParecerEmpresaSituacao;
  parecerResumo: string | null;
  parecerEm: string | null;
  liberadaPorExcecao: boolean;
  liberacaoExcecaoAte: string | null;
  bloqueada: boolean;
}
export type TipoEmpresaTerceirizada = 'Empreiteira' | 'PrestadorPj';
export type ParecerEmpresaSituacao = 'NaoAnalisada' | 'Apta' | 'NaoApta';
// Enum numérico no backend (sem JsonStringEnumConverter): Empreiteira=1, PrestadorPj=2.
export const TIPO_EMPRESA_NUMERO: Record<TipoEmpresaTerceirizada, 1 | 2> = { Empreiteira: 1, PrestadorPj: 2 };
export type NovaEmpresa = Pick<Empresa, 'razaoSocial' | 'nomeFantasia' | 'cnpj' | 'tipoServicoPrestado' | 'contatoNome' | 'contatoTelefone' | 'contatoEmail'> & {
  tipo?: 1 | 2;
};

export interface PendenciaAnalise {
  nivel: 'BLOQUEIA' | 'AVISO';
  alvo: 'empresa' | 'pessoa';
  pessoa: string | null;
  cpf: string | null;
  documento: string;
  problema: string;
  referencia: string | null;
  origem: string;
  conferenciaHumana: boolean;
}

export interface ParecerEmpresa {
  empresaId: string;
  parecer: ParecerEmpresaSituacao;
  resumo: string | null;
  parecerEm: string | null;
  bloqueada: boolean;
  liberadaPorExcecao: boolean;
  liberacaoExcecaoMotivo: string | null;
  liberacaoExcecaoPor: string | null;
  liberacaoExcecaoAte: string | null;
  pendencias: PendenciaAnalise[];
}

// Checklist e percentual de adequação da empresa terceirizada (21/10/2026). Situação do item: ok,
// vence (atende, mas vence em até 30 dias), vencido ou pendente. Faixa: apta (100%), quase (80–99%),
// parcial (< 80%) ou sem-itens.
export type NivelConformidade = 'empresa' | 'funcoes' | 'pessoas';
export type SituacaoItemConformidade = 'ok' | 'vence' | 'vencido' | 'pendente';
export type FaixaConformidade = 'apta' | 'quase' | 'parcial' | 'sem-itens';

export interface ItemConformidade {
  nivel: NivelConformidade;
  titulo: string;
  atendido: boolean;
  situacao: SituacaoItemConformidade;
  detalhe: string | null;
  documentoExigidoId: string | null;
  documentoId: string | null;
  dataValidade: string | null;
  arquivoNome: string | null;
  funcaoId: string | null;
  trabalhadorId: string | null;
  exigeValidade: boolean;
}

export interface NivelConformidadeResumo {
  chave: NivelConformidade;
  titulo: string;
  atendidos: number;
  exigidos: number;
  percentual: number | null;
}

export interface ResumoConformidadeEmpresa {
  empresaId: string;
  razaoSocial: string;
  cnpj: string;
  empresaAtiva: boolean;
  atendidos: number;
  exigidos: number;
  percentual: number | null;
  faixa: FaixaConformidade;
  niveis: NivelConformidadeResumo[];
}

export interface ConformidadeEmpresa extends ResumoConformidadeEmpresa {
  itens: ItemConformidade[];
}

export interface DocumentoExigidoEmpresa {
  id: string;
  nome: string;
  descricao: string | null;
  exigeValidade: boolean;
  ativo: boolean;
  ordem: number;
}

export type DadosDocumentoExigidoEmpresa = Pick<DocumentoExigidoEmpresa, 'nome' | 'descricao' | 'exigeValidade' | 'ativo'>;
export type AtualizarEmpresa = Pick<Empresa, 'id' | 'razaoSocial' | 'nomeFantasia' | 'cnpj' | 'tipoServicoPrestado' | 'contatoNome' | 'contatoTelefone' | 'contatoEmail'> & {
  status: 1 | 2; // StatusEmpresa: Ativa=1, Inativa=2 (backend não tem JsonStringEnumConverter)
  tipo?: 1 | 2;
};

export interface Contrato {
  id: string;
  empresaId: string;
  obraId: string;
  obraNome: string;
  numeroContrato: string;
  dataInicioVigencia: string;
  dataFimVigencia: string;
  status: 'Validado' | 'Encerrado' | 'Cancelado';
  // true = veio do G-Juri (só leitura no SST); false = cadastrado à mão pelo técnico.
  origemGJuri: boolean;
  // PDF do contrato guardado no SST (subido pelo técnico); baixado sob demanda via baixarArquivo.
  temArquivo: boolean;
}

export interface DadosContrato {
  numeroContrato: string;
  dataInicioVigencia: string;
  dataFimVigencia: string;
  vagas: { funcaoId: string; quantidade: number }[];
}

// Leitura do PDF do contrato pela IA (18/10/2026): nada é gravado, só preenche o cadastro.
export interface ContratoTerceirizadoLidoIa {
  empresa: {
    razaoSocial: string | null;
    nomeFantasia: string | null;
    cnpj: string | null;
    tipoServicoPrestado: string | null;
    contatoNome: string | null;
    contatoTelefone: string | null;
    contatoEmail: string | null;
  };
  numeroContrato: string | null;
  obra: string | null;
  dataInicioVigencia: string | null;
  dataFimVigencia: string | null;
  vagas: { funcao: string; quantidade: number | null }[];
  pessoas: { nome: string; cpf: string | null; funcao: string | null; matricula: string | null }[];
  empresaExistenteId: string | null;
  empresaExistenteRazaoSocial: string | null;
}

// Importação da pasta da terceirizada (23/10/2026): o que a IA disse de UM arquivo. Nada é gravado.
export type TipoArquivoTerceirizado = 'contrato' | 'documento_empresa' | 'aso' | 'certificado' | 'ficha_epi' | 'outro';

export interface ArquivoTerceirizadoClassificado {
  nomeArquivo: string;
  tipo: TipoArquivoTerceirizado;
  documentoExigidoId: string | null;
  documentoExigidoNome: string | null;
  cursoTreinamentoId: string | null;
  cursoNome: string | null;
  pessoaNome: string | null;
  pessoaCpf: string | null;
  pessoaFuncao: string | null;
  empresaRazaoSocial: string | null;
  empresaCnpj: string | null;
  dataDocumento: string | null;
  dataValidade: string | null;
  asoTipo: number | null;
  asoResultado: number | null;
  medicoNome: string | null;
  medicoCrm: string | null;
  cargaHoraria: number | null;
  instituicao: string | null;
  resumo: string | null;
}

export interface VagaFuncao {
  id: string;
  funcaoId: string;
  funcaoNome: string;
  quantidadeVagas: number;
  quantidadePreenchidas: number;
}

export interface ContratoDetalhe extends Contrato {
  empresaRazaoSocial: string;
  vagas: VagaFuncao[];
  arquivoNome: string | null;
}

export interface PessoaTerceirizada {
  trabalhadorId: string;
  nome: string;
  matricula?: string | null;
  empresaId: string;
  empresaRazaoSocial: string;
  contratoId: string;
  numeroContrato: string;
  funcaoId: string;
  funcaoNome: string;
  status: 'Pendente' | 'Liberada';
  pendencias: string[];
}

export interface StatusLiberacaoTrabalhador {
  trabalhadorId: string;
  status: 'Pendente' | 'Liberada';
  pendencias: string[];
}

export interface PendenciaPessoa {
  trabalhadorId: string;
  nome: string;
  empresaId: string;
  empresaRazaoSocial: string;
  pendencias: string[];
}

export interface ContratoEncerradoComPessoasAtivas {
  contratoId: string;
  numeroContrato: string;
  empresaRazaoSocial: string;
  quantidadePessoasAtivas: number;
}

export interface AlertaEstoqueInsuficiente {
  alertaId: string;
  titulo: string;
  descricao?: string | null;
  criadoEmUtc: string;
}

export interface PainelPendenciasTerceirizado {
  pessoasBloqueadas: PendenciaPessoa[];
  contratosEncerradosComPessoasAtivas: ContratoEncerradoComPessoasAtivas[];
  alertasEstoqueInsuficiente: AlertaEstoqueInsuficiente[];
}

export interface Setor {
  id: string;
  obraId: string;
  obraNome: string;
  nome: string;
}

export type NovoSetor = Omit<Setor, 'id' | 'obraNome'>;

export interface Equipe {
  id: string;
  setorId: string;
  setorNome: string;
  obraId: string;
  obraNome: string;
  nome: string;
  encarregadoId?: string | null;
  encarregadoNome?: string | null;
  quantidadeTrabalhadores: number;
  trabalhadorIds: string[];
}

export type NovaEquipe = Omit<
  Equipe,
  'id' | 'setorNome' | 'obraId' | 'obraNome' | 'encarregadoNome' | 'quantidadeTrabalhadores' | 'trabalhadorIds'
>;

// Equipe montada dentro da APR (24/09/2026): vai para o setor "Geral" da obra.
export interface NovaEquipeComMembros {
  obraId: string;
  nome: string;
  encarregadoId: string | null;
  trabalhadorIds: string[];
}

// "Quem sou eu" (23/09): o app passou a saber quem está logado e o que essa pessoa pode fazer, para
// não oferecer ação que o servidor vai recusar. Ver UsuarioLogadoContext.
export interface UsuarioLogado {
  nome: string;
  email?: string | null;
  // Administrador é o único que pode excluir registro operacional (regra fixa no servidor, não
  // configurável pela matriz de permissões — ver PoliticasAutorizacao no backend).
  ehAdministrador: boolean;
  // Perfil de Engenheiro de Segurança (aprovar/devolver o PGR continua só dele): global ou nas obras da lista.
  ehEngenheiroSeguranca?: boolean;
  engenheiroSegurancaGlobal?: boolean;
  obrasEngenheiroSeguranca?: string[];
  // Técnico, Engenheiro de Segurança OU Administrador aprovam cursos obrigatórios e atividades por função (17/11/2026):
  // global ou nas obras da lista. Ausente = servidor antigo (a tela cai na regra do engenheiro).
  podeDecidirSugestoes?: boolean;
  podeDecidirSugestoesGlobal?: boolean;
  obrasPodeDecidirSugestoes?: string[];
  trabalhadorId?: string | null;
  ehInstrutor?: boolean;
  registroInstrutor?: string | null;
  formacaoInstrutor?: string | null;
  permissoes: string[];
  // Onde cada permissão vale (Responsável x Supervisão, 06/11/2026). global = todas as obras;
  // obras = obras atribuídas. Ausente = servidor antigo ou acesso total.
  alcance?: Record<string, { global: boolean; obras: string[] }> | null;
}

export interface CursoTreinamento {
  id: string;
  nome: string;
  normaReferencia?: string | null;
  cargaHorariaMinima: number;
  validadeEmMeses: number;
  conteudoProgramatico?: string | null;
  ehIntegracaoSeguranca: boolean;
  // Marcador explícito "este curso atende à NR-06 (uso de EPI)" (22/09). Substitui a adivinhação
  // pelo texto de normaReferencia, que era campo livre: bastava digitar a norma de um jeito
  // diferente para a entrega de EPI deixar de reconhecer o curso e travar a obra inteira.
  atendeNr6?: boolean;
}

export type NovoCursoTreinamento = Omit<CursoTreinamento, 'id'>;

// Curso cuja norma cita a NR-06 mas que o servidor não reconhece como habilitador de EPI.
export interface CursoNr6SemMarcador {
  id: string;
  nome: string;
  normaReferencia?: string | null;
  trabalhadoresComCertificadoValido: number;
}

// Padrão de cada NR (catálogo do backend, 19/10) — preenche o cadastro de curso.
export interface PadraoNr {
  numero: string;
  titulo: string;
  cargaHorariaMinima: number | null;
  validadeEmMeses: number | null;
  conteudoProgramatico: string;
}

// Trabalhadores ativos que precisam do curso (pela matriz de função) e a situação de cada um.
// "Apto" = treinamento válido hoje = emDia + vencemEm30Dias.
// Cursos obrigatórios por função a partir do PGR (21/10): por obra, sugeridos pelas regras e
// aprovados/recusados pelo técnico, engenheiro de segurança ou administrador da obra. Só Aprovado conta para a aptidão.
export const StatusCursoObrigatorio = { Sugerido: 1, Aprovado: 2, Recusado: 3 } as const;
export const OrigemCursoObrigatorio = { Pgr: 1, Manual: 2 } as const;

export interface CursoObrigatorio {
  id: string;
  funcaoId: string;
  funcaoNome: string;
  gheNumero?: number | null;
  gheSetor?: string | null;
  trabalhadores: number;
  cursoTreinamentoId: string;
  cursoNome: string;
  normaReferencia?: string | null;
  status: number;
  origem: number;
  motivo?: string | null;
  justificativaRecusa?: string | null;
  decididoPorNome?: string | null;
  decididoEmUtc?: string | null;
}

export interface CursosObrigatoriosObra {
  pgrNome?: string | null;
  pgrDataElaboracao?: string | null;
  funcoesNoPgr: number;
  itens: CursoObrigatorio[];
}

export interface ResultadoGeracaoCursosObrigatorios { sugeridos: number; normasSemCurso: string[] }

export interface RegraCursoObrigatorio {
  id: string;
  norma: string;
  cursoTreinamentoId?: string | null;
  cursoNome?: string | null;
  descricao: string;
  aplicaTodasFuncoes: boolean;
  palavrasChave?: string | null;
  ativo: boolean;
  // Perigos padronizados do PGR, separados por vírgula (07/11/2026).
  perigos?: string | null;
}

// "Simular" da regra (07/11/2026): quais funções de quais obras receberiam o curso. Nada é gravado.
export interface SimulacaoRegraCursoObrigatorio {
  cursoNome?: string | null;
  obrasAnalisadas: number;
  funcoesAnalisadas: number;
  itens: { obraNome: string; funcaoNome: string; motivo: string }[];
}

export type SalvarRegraCursoObrigatorio = Omit<RegraCursoObrigatorio, 'id' | 'cursoNome'> & { id?: string | null };

// Aba "PGR × PCMSO" do PCMSO (30/11/2026): mudanças da última revisão do PGR que entram no PCMSO, parecer da IA e
// divergências de hoje. Substituiu a sub-aba "PGR × PCMSO" de Saúde Ocupacional.
// SituacaoImpactoPcmso: 1 sem mudança, 2 pendente, 3 sem impacto confirmado, 4 PCMSO revisado, 5 substituída.
// ParecerIaImpactoPcmso: 1 precisa revisar, 2 sem impacto provável. Nível do risco: 1 trivial … 5 crítico.
export interface MudancaFuncaoPcmso { tipo: 1 | 2; funcao: string; ghes: number[]; riscos: string[]; criticas: string[] }
export interface MudancaRiscoPcmso {
  tipo: 1 | 2 | 3; perigo: string; tipoAgente?: string | null; nivelAntes?: number | null; nivelDepois?: number | null; funcoes: string[]; ghes: number[];
}
export interface MudancaCriticaPcmso { tipo: 1 | 2; atividade: string; funcoes: string[] }
export interface MudancasPcmso { funcoes: MudancaFuncaoPcmso[]; riscos: MudancaRiscoPcmso[]; criticas: MudancaCriticaPcmso[] }
export interface ImpactoPcmso {
  id: string;
  numeroRevisaoPgr?: number | null;
  dataRevisaoPgrUtc: string;
  revisadoPorNome?: string | null;
  situacao: 1 | 2 | 3 | 4 | 5;
  quantidadeMudancas: number;
  mudancas: MudancasPcmso;
  parecerIa?: 1 | 2 | null;
  parecerIaTexto?: string | null;
  parecerIaJustificativa?: string | null;
  parecerIaGeradoEmUtc?: string | null;
  parecerIaFalhou: boolean;
  confirmadoPorNome?: string | null;
  confirmadoEmUtc?: string | null;
  justificativa?: string | null;
  resolvidoEmUtc?: string | null;
}
// Situação: 2 falta no PCMSO (função do PGR sem exame), 3 falta no PGR (exames para função fora do PGR), 4 falta nos dois.
export interface DivergenciaPcmso { situacao: 2 | 3 | 4; funcao: string; ghesPgr: number[]; examesPcmso: number; trabalhadores: number }
export interface ImpactoPcmsoObra {
  obraId: string;
  obraNome: string;
  temPgrVigente: boolean;
  impacto?: ImpactoPcmso | null;
  examesPorFuncao: Record<string, number>;
  outrasDivergencias: DivergenciaPcmso[];
  historico: ImpactoPcmso[];
}
export interface SituacaoImpactoObra {
  obraId: string; impactoId: string; situacao: 1 | 2 | 3 | 4 | 5; quantidadeMudancas: number; parecerIa?: 1 | 2 | null;
  numeroRevisaoPgr?: number | null; dataRevisaoPgrUtc: string; confirmadoPorNome?: string | null; confirmadoEmUtc?: string | null;
}
export interface SituacoesImpactoPcmso { situacoes: SituacaoImpactoObra[]; obrasSemPcmso: { obraId: string; obraNome: string }[] }

// Escopo para o médico elaborar o PCMSO (21/10), montado a partir do PGR vigente da obra.
export interface EscopoPcmso {
  obraId: string;
  obraNome: string;
  cnpj?: string | null;
  endereco?: string | null;
  cep?: string | null;
  cnae?: string | null;
  grauRisco?: number | null;
  dataInicio?: string | null;
  dataPrevisaoTermino?: string | null;
  trabalhadoresAtivos: number;
  pgrNome?: string | null;
  pgrDataElaboracao?: string | null;
  geradoEmUtc: string;
  pendencias: string[];
  funcoes: { gheNumero: number; gheSetor?: string | null; funcao: string; trabalhadores: number; atividades?: string | null }[];
  riscos: { gheNumero: number; tipo?: string | null; perigo: string; fonte?: string | null; atividade: string; nivel: number }[];
  atividadesCriticas: { descricao: string; funcoes: string[] }[];
}

export interface AptidaoCurso {
  cursoId: string;
  nome: string;
  normaReferencia?: string | null;
  exigidos: number;
  emDia: number;
  vencemEm30Dias: number;
  vencidos: number;
  semCurso: number;
}

export interface Treinamento {
  id: string;
  trabalhadorId: string;
  cursoTreinamentoId: string;
  dataRealizacao: string;
  dataValidade: string;
  cargaHorariaRealizada: number;
  instituicaoInstrutor?: string | null;
  numeroCertificado?: string | null;
  // Local/instalações e registro profissional do instrutor (CREA/MTE) no certificado (pedido do
  // usuário, 06/09). Sem preencher Local, o certificado usa o nome da Obra do trabalhador.
  local?: string | null;
  instrutorRegistroProfissional?: string | null;
  // Lançamento retroativo (22/09): Aahbrant = curso ministrado pela empresa, o sistema emite o
  // certificado no modelo próprio. Externo = curso feito por terceiro, só registrado aqui — a
  // emissão do modelo AAHBRANT é recusada pela API e o que se baixa é o arquivo anexado.
  origemCertificado?: OrigemCertificadoTreinamento;
  // Turma (sessão) de onde o treinamento foi gerado, quando houver — link no perfil.
  sessaoTreinamentoId?: string | null;
  // Tem certificado digitalizado anexado (07/11/2026): externo sem anexo = "Pendente de anexo".
  temArquivo?: boolean;
}

// Releitura do nº do certificado com IA (18/12/2026).
export type SituacaoLeituraNumero = 'lido' | 'sem-numero' | 'falhou' | 'confirmado' | 'deixado-sem-numero';

export interface LeituraNumeroCertificado {
  situacao: SituacaoLeituraNumero;
  confiavel: boolean;
  numeroLido?: string | null;
  nomeLido?: string | null;
  cursoLido?: string | null;
  dataLida?: string | null;
  nomeConfere?: boolean | null;
  cursoConfere?: boolean | null;
  dataConfere?: boolean | null;
  mensagem?: string | null;
  lidoEmUtc: string;
  numeroConfirmado?: string | null;
  confirmadoPorNome?: string | null;
  confirmadoEmUtc?: string | null;
}

export interface CertificadoSemNumero {
  treinamentoId: string;
  trabalhadorId: string;
  trabalhadorNome: string;
  obraId: string;
  obraNome: string;
  cursoTreinamentoId: string;
  cursoNome: string;
  atendeNr6: boolean;
  dataRealizacao: string;
  origem: 'turma' | 'externo' | 'lancado-a-mao';
  temArquivo: boolean;
  arquivoContentType?: string | null;
  arquivoAnexadoPorNome?: string | null;
  arquivoAnexadoEmUtc?: string | null;
  leitura?: LeituraNumeroCertificado | null;
}

export interface CertificadosSemNumero {
  releituraAutomatica: boolean;
  pendentes: CertificadoSemNumero[];
  concluidos: CertificadoSemNumero[];
}

export interface ResumoCertificadosSemNumero {
  semNumero: number;
  paraLerComIa: number;
}

// Certificado lido pela IA (07/11/2026): dados para o técnico conferir e quanto girar o arquivo.
export interface CertificadoLido {
  rotacao: 0 | 90 | 180 | 270;
  cursoTreinamentoId?: string | null;
  cursoLido?: string | null;
  dataRealizacao?: string | null;
  dataValidade?: string | null;
  cargaHoraria?: number | null;
  instituicao?: string | null;
  registroInstrutor?: string | null;
  numeroCertificado?: string | null;
  nomeParticipante?: string | null;
  nomeConfere: boolean;
}

export const OrigemCertificadoTreinamento = {
  Aahbrant: 1,
  Externo: 2,
} as const;
export type OrigemCertificadoTreinamento =
  (typeof OrigemCertificadoTreinamento)[keyof typeof OrigemCertificadoTreinamento];

export const origemCertificadoTreinamentoLabel: Record<number, string> = {
  1: 'AAHBRANT',
  2: 'Externo',
};

export type NovoTreinamento = Omit<Treinamento, 'id'>;
export type AtualizarTreinamento = Treinamento;

// Linha da sub-aba "Certificados" (22/09) — lista central com trabalhador/obra/curso já resolvidos,
// para lançar e conferir certificados sem entrar no perfil de um trabalhador por vez. NUNCA traz o
// conteúdo do arquivo, só se existe: a lista pode ter centenas de linhas.
export interface CertificadoTreinamento {
  id: string;
  trabalhadorId: string;
  trabalhadorNome: string;
  funcaoNome?: string | null;
  obraId: string;
  obraNome?: string | null;
  cursoTreinamentoId: string;
  cursoNome: string;
  normaReferencia?: string | null;
  atendeNr6: boolean;
  dataRealizacao: string;
  dataValidade: string;
  cargaHorariaRealizada: number;
  instituicaoInstrutor?: string | null;
  numeroCertificado?: string | null;
  local?: string | null;
  instrutorRegistroProfissional?: string | null;
  origemCertificado: OrigemCertificadoTreinamento;
  temArquivo: boolean;
  nomeArquivo?: string | null;
  contentTypeArquivo?: string | null;
}

// Sessão/Turma de Treinamento (pedido do usuário, 04/09) — reformulação do fluxo: o responsável
// abre a turma já com os participantes selecionados, registra presença de cada um por biometria
// durante a aula, anexa as 3 fotos obrigatórias e encerra — o encerramento gera 1 Treinamento (e
// certificado, com dupla assinatura já existente) por participante que confirmou presença.
export const StatusSessaoTreinamento = {
  EmAndamento: 1,
  Concluida: 2,
} as const;

export const statusSessaoTreinamentoLabel: Record<number, string> = {
  1: 'Em andamento',
  2: 'Concluída',
};

export interface SessaoTreinamento {
  id: string;
  obraId: string;
  obraNome: string;
  cursoTreinamentoId: string;
  cursoTreinamentoNome: string;
  dataRealizacao: string;
  cargaHorariaRealizada: number;
  instituicaoInstrutor?: string | null;
  instrutorTrabalhadorId?: string | null;
  numeroCertificado?: string | null;
  status: number;
  dataEncerramento?: string | null;
  totalParticipantes: number;
  totalPresencasConfirmadas: number;
  totalFotosEvidencia: number;
  // Certificados ligados à turma (inclusive excluídos); > 0 trava a exclusão definitiva.
  totalCertificadosEmitidos?: number;
}

// Exclusão definitiva de turma (só Administrador): o que vai junto e se pode ser excluída.
export interface PreviaExclusaoSessaoTreinamento {
  id: string;
  numeroCertificado?: string | null;
  cursoNome: string;
  obraNome: string;
  dataRealizacao: string;
  inscricoes: number;
  presencas: number;
  fotosEvidencia: number;
  certificadosEmitidos: number;
  listaPresencaGerada?: boolean;
  podeExcluir: boolean;
  motivo?: string | null;
}

export interface ResultadoExclusaoTurma {
  id: string;
  numero?: string | null;
  resultado: 'excluida' | 'bloqueada' | 'naoEncontrada' | 'falhou';
  motivo?: string | null;
}

export interface NovaSessaoTreinamento {
  obraId: string;
  cursoTreinamentoId: string;
  dataRealizacao: string;
  cargaHorariaRealizada: number;
  instituicaoInstrutor?: string | null;
  trabalhadoresIds: string[];
  // Dados do certificado gravados na turma (19/10) — só o Técnico de Segurança altera.
  conteudoProgramatico?: string | null;
  local?: string | null;
  instrutorRegistroProfissional?: string | null;
  validadeEmMeses?: number | null;
}

// Padrão da turma para o curso escolhido + se quem está logado pode editar (19/10).
export interface PadraoTurmaTreinamento {
  norma: string | null;
  cargaHorariaMinima: number;
  validadeEmMeses: number;
  conteudoProgramatico: string | null;
  local: string | null;
  podeEditar: boolean;
  instrutorTrabalhadorId?: string | null;
  instrutorNome?: string | null;
  instrutorRegistro?: string | null;
}

export interface ParticipanteSessaoTreinamento {
  id: string;
  trabalhadorId: string;
  trabalhadorNome: string;
  trabalhadorMatricula?: string | null;
  presencaConfirmadaEm?: string | null;
  scoreConfianca?: number | null;
  treinamentoGeradoId?: string | null;
  // Assinatura do certificado (04/09) — a mesma digital da presença já vale como assinatura do
  // trabalhador; a do instrutor é automática ao encerrar. Nulos até o encerramento ou se a
  // assinatura automática falhou (a tela oferece "Assinar" manual como reforço nesse caso).
  certificadoAssinadoPeloTrabalhadorEm?: string | null;
  certificadoAssinadoPeloInstrutorEm?: string | null;
}

export interface FotoEvidenciaSessaoTreinamento {
  dadosFoto?: DadosFoto | null;
  id: string;
  ordem: number;
}

export interface SessaoTreinamentoDetalhe {
  sessao: SessaoTreinamento;
  participantes: ParticipanteSessaoTreinamento[];
  fotosEvidencia: FotoEvidenciaSessaoTreinamento[];
  instrutor?: InstrutorSessaoTreinamento | null;
}

// Instrutor escolhido para a turma (28/10) e o andamento da assinatura dele nos certificados.
export interface InstrutorSessaoTreinamento {
  trabalhadorId: string;
  nome: string;
  formacaoDescricao: string;
  registroDescricao?: string | null;
  podeAssinarEmOutrasObras: boolean;
  totalCertificados: number;
  certificadosAssinados: number;
  // 16/11/2026: o instrutor assina por digital ou facial ANTES de encerrar a turma (o encerramento exige).
  assinouAntesDeEncerrar?: boolean;
  assinadoEmUtc?: string | null;
  /** 'biometria' (digital) | 'reconhecimentoFacial' */
  metodoAssinatura?: 'biometria' | 'reconhecimentoFacial' | null;
  temDigital?: boolean;
  temFacial?: boolean;
}

/** Resposta de POST sessoes-treinamento/{id}/instrutor/assinatura/(digital|facial). */
export interface AssinaturaInstrutorTurma {
  sessaoTreinamentoId: string;
  instrutorTrabalhadorId: string;
  metodo: 'biometria' | 'reconhecimentoFacial';
  assinadoEmUtc: string;
}

/** Dados da leitura de digital enviados junto da credencial do leitor (corpo da biometria local). */
export type CorpoDigitalInstrutor = {
  trabalhadorId: string;
  score: number;
  imagemDigital?: string | null;
};

export const FormacaoInstrutor = { TecnicoSegurancaTrabalho: 1, EngenheiroSegurancaTrabalho: 2 } as const;
export const ConselhoInstrutor = { Mte: 1, Crea: 2 } as const;

// Perfil de instrutor de treinamento (28/10): quem pode assinar como instrutor nas turmas.
export interface PerfilInstrutor {
  id: string;
  trabalhadorId: string;
  trabalhadorNome: string;
  funcaoNome?: string | null;
  obraNome?: string | null;
  formacao: number;
  formacaoDescricao: string;
  conselho?: number | null;
  numeroRegistro?: string | null;
  ufRegistro?: string | null;
  registroDescricao?: string | null;
  podeAssinarEmOutrasObras: boolean;
  autorizadoOutrasObrasEm?: string | null;
}

export interface SalvarPerfilInstrutorCorpo {
  trabalhadorId: string;
  formacao: number;
  conselho?: number | null;
  numeroRegistro?: string | null;
  ufRegistro?: string | null;
  podeAssinarEmOutrasObras: boolean;
}

// Módulo de Requisitos Legais — Motor de Aplicabilidade Legal (requisito do usuário, 2026-08-29).
// Fase 1 (fundação de dados): cadastro do requisito e seus critérios de aplicabilidade, catálogo do
// questionário e matriz de obrigatoriedade de treinamento por função. O cruzamento de fato (o
// "motor" que avalia cada obra) é uma fase seguinte, ainda não implementada.
export const CategoriaRequisitoLegal = {
  Treinamento: 1,
  Epi: 2,
  Exame: 3,
  Documento: 4,
  Inspecao: 5,
} as const;

export const categoriaRequisitoLegalLabel: Record<number, string> = {
  1: 'Treinamento',
  2: 'EPI',
  3: 'Exame',
  4: 'Documento',
  5: 'Inspeção',
};

export const StatusRequisitoLegal = {
  Ativo: 1,
  Revogado: 2,
  // Carregado do texto oficial da NR, aguardando o QSMS validar (não entra no plano da IA).
  EmRevisao: 3,
} as const;

export const statusRequisitoLegalLabel: Record<number, string> = {
  1: 'Ativo',
  2: 'Revogado',
  3: 'Em revisão',
};

export const TipoCriterioAplicabilidade = {
  Perigo: 1,
  Funcao: 2,
  Equipamento: 3,
  ItemQuestionario: 4,
} as const;

export const tipoCriterioAplicabilidadeLabel: Record<number, string> = {
  1: 'Perigo (PGR)',
  2: 'Função',
  3: 'Equipamento',
  4: 'Item do questionário',
};

export interface RequisitoLegal {
  id: string;
  norma: string;
  artigo?: string | null;
  titulo: string;
  descricao: string;
  categoria: number;
  status: number;
  fonte?: string | null;
  validadoEmUtc?: string | null;
  validadoPorNome?: string | null;
}

export type NovoRequisitoLegal = Omit<RequisitoLegal, 'id' | 'status' | 'validadoEmUtc' | 'validadoPorNome'>;
export type AtualizarRequisitoLegalPayload = Omit<RequisitoLegal, 'id' | 'validadoEmUtc' | 'validadoPorNome'>;

export interface CriterioAplicabilidadeInput {
  tipo: number;
  perigoId?: string | null;
  funcaoId?: string | null;
  tipoEquipamento?: number | null;
  itemQuestionarioAplicabilidadeId?: string | null;
}

export interface RequisitoLegalCriterio extends CriterioAplicabilidadeInput {
  id: string;
  perigoNome?: string | null;
  funcaoNome?: string | null;
  itemQuestionarioPergunta?: string | null;
  sugeridoPelaCarga?: boolean;
}

export interface RequisitoLegalDetalhe {
  requisito: RequisitoLegal;
  criterios: RequisitoLegalCriterio[];
}

export interface ItemQuestionarioAplicabilidade {
  id: string;
  pergunta: string;
  textoApoio?: string | null;
}

export interface RespostaQuestionarioObra {
  itemId: string;
  pergunta: string;
  textoApoio?: string | null;
  resposta: boolean | null;
  observacao?: string | null;
}

export interface CatalogoEpi {
  id: string;
  nome: string;
  fabricante?: string | null;
  certificadoAprovacaoNumero?: string | null;
  certificadoAprovacaoValidade?: string | null;
  vidaUtilEmMeses: number;
  // Item da obra (04/11/2026). Vazio = item antigo, compartilhado por todas as obras.
  obraId?: string | null;
  // Soma do estoque do EPI em todas as Obras (Fase 3) — somente leitura; não editável via
  // catálogo. Ver api.estoquesEpi para o estoque segmentado por Obra.
  saldoTotal: number;
  // Foto real do item (pedido do usuário, 03/09) — nunca vem embutida aqui (só o flag); o binário é
  // baixado sob demanda via api.catalogosEpi.baixarFoto, mesmo padrão de Obra.temLogo/Trabalhador.temFoto.
  temFoto: boolean;
}

export type NovoCatalogoEpi = Omit<CatalogoEpi, 'id' | 'saldoTotal' | 'temFoto'>;
export type AtualizarCatalogoEpi = Omit<CatalogoEpi, 'saldoTotal' | 'temFoto'>;

// Fase 3 — estoque de EPI segmentado por Obra (substitui o antigo saldo único global).
export const TipoMovimentacaoEstoqueEpi = {
  EntradaManual: 0,
  SaidaEntrega: 1,
  DevolucaoEntrada: 2,
  AjusteManual: 3,
} as const;

export const tipoMovimentacaoEstoqueEpiLabel: Record<number, string> = {
  4: 'Integração G-SUPRI',
  0: 'Entrada manual',
  1: 'Saída (entrega)',
  2: 'Devolução',
  3: 'Ajuste manual',
  5: 'Transferência (saída)',
  6: 'Transferência (entrada)',
  7: 'Correção de lançamento (saída)',
  8: 'Correção de lançamento (entrada)',
};

// Painel da aba Estoque (especificação 21/10/2026, Módulos 2 e 3) — tudo calculado no servidor
// (CalculadoraEstoqueEpi), para a tela, o alerta e a solicitação de reposição nunca divergirem.
export type SituacaoEstoqueEpi = 'emDia' | 'atencao' | 'abaixoMinimo' | 'zerado' | 'semMinimo';
export interface SugestaoTransferenciaEpi {
  obraId: string;
  obraNome: string;
  quantidade: number;
}
export interface EstoqueEpiPainelItem {
  catalogoEpiId: string;
  estoqueEpiId?: string | null;
  nome: string;
  fabricante?: string | null;
  certificadoAprovacaoNumero?: string | null;
  certificadoAprovacaoValidade?: string | null;
  temFoto: boolean;
  saldo: number;
  reservado: number;
  disponivel: number;
  estoqueMinimo?: number | null;
  minimoSugerido: number;
  consumoUltimos90Dias: number;
  situacao: SituacaoEstoqueEpi;
  reservasEmFalta: number;
  tamanhosEmFalta: string[];
  quantidadeSugeridaCompra: number;
  estoqueMinimoDefinidoEm?: string | null;
  estoqueMinimoDefinidoPor?: string | null;
  transferencias: SugestaoTransferenciaEpi[];
}
export interface EstoqueEpiPainel {
  obraId: string;
  obraNome: string;
  prazoReposicaoEpiDias: number;
  // true = medido pelos pedidos do G-NESIS (emissão da OC até o recebimento); false = padrão.
  prazoReposicaoCalculado: boolean;
  prazoReposicaoAmostras: number;
  itens: EstoqueEpiPainelItem[];
}
export interface SolicitacaoReposicaoEpiResumo {
  id: string;
  numeroDocumento: string;
  criadaEm: string;
  solicitanteNome: string;
  totalItens: number;
  assinada: boolean;
}

export interface EstoqueEpiPorObra {
  catalogoEpiId: string;
  catalogoEpiNome: string;
  fabricante?: string | null;
  saldo: number;
}

export interface MovimentacaoEstoqueEpi {
  id: string;
  tipo: number;
  quantidade: number;
  saldoResultante: number;
  createdAtUtc: string;
  observacao?: string | null;
  entregaEpiId?: string | null;
}

export interface RegistrarEntradaEstoqueEpi {
  catalogoEpiId: string;
  obraId: string;
  quantidade: number;
  observacao?: string | null;
}

export interface AjustarEstoqueEpi {
  catalogoEpiId: string;
  obraId: string;
  novoSaldo: number;
  observacao: string;
}

export const MotivoEntregaEpi = {
  Inicial: 0,
  Dano: 1,
  Extravio: 2,
  Vencimento: 3,
  TrocaDeFuncao: 4,
} as const;

export const motivoEntregaEpiLabel: Record<number, string> = {
  0: 'Entrega inicial',
  1: 'Dano',
  2: 'Extravio',
  3: 'Vencimento',
  4: 'Troca de função',
};

export interface EntregaEpi {
  id: string;
  trabalhadorId: string;
  catalogoEpiId: string;
  dataEntrega: string;
  dataDevolucao?: string | null;
  dataValidade?: string | null;
  quantidade: number;
  quantidadeDevolucao?: number | null;
  vistoConsorcioResponsavel?: string | null;
  motivo?: string | null;
  observacoes?: string | null;
  motivoTipo: number | null;
  numeroListaPresencaNr6?: string | null;
  dataTreinamentoNr6?: string | null;
  confirmada: boolean;
  dataConfirmacao?: string | null;
}

export type NovaEntregaEpi = Omit<EntregaEpi, 'id' | 'confirmada' | 'dataConfirmacao'> & { motivoTipo: number };
export type AtualizarEntregaEpi = EntregaEpi & { motivoTipo: number };

// EPC — Equipamento de Proteção Coletiva (aba própria, separada de EPI, pedido do usuário 04/09).
// Diferente do EPI: não é entregue/assinado por um trabalhador, e sim instalado numa Obra, com
// validade e inspeções periódicas. Não existe Matriz de EPC (decisão confirmada: só catálogo e
// estoque).
export interface CatalogoEpc {
  id: string;
  nome: string;
  fabricante?: string | null;
  certificadoAprovacaoNumero?: string | null;
  certificadoAprovacaoValidade?: string | null;
  vidaUtilEmMeses: number;
  saldoTotal: number;
  temFoto: boolean;
}

export type NovoCatalogoEpc = Omit<CatalogoEpc, 'id' | 'saldoTotal' | 'temFoto'>;
export type AtualizarCatalogoEpc = Omit<CatalogoEpc, 'saldoTotal' | 'temFoto'>;

export const TipoMovimentacaoEstoqueEpc = {
  EntradaManual: 0,
  SaidaInstalacao: 1,
  RetornoRemocao: 2,
  AjusteManual: 3,
} as const;

export const tipoMovimentacaoEstoqueEpcLabel: Record<number, string> = {
  4: 'Integração G-SUPRI',
  0: 'Entrada manual',
  1: 'Saída (instalação)',
  2: 'Retorno (remoção)',
  3: 'Ajuste manual',
};

export interface EstoqueEpcPorObra {
  catalogoEpcId: string;
  catalogoEpcNome: string;
  fabricante?: string | null;
  saldo: number;
}

export interface MovimentacaoEstoqueEpc {
  id: string;
  tipo: number;
  quantidade: number;
  saldoResultante: number;
  createdAtUtc: string;
  observacao?: string | null;
  instalacaoEpcId?: string | null;
}

export interface RegistrarEntradaEstoqueEpc {
  catalogoEpcId: string;
  obraId: string;
  quantidade: number;
  observacao?: string | null;
}

export interface AjustarEstoqueEpc {
  catalogoEpcId: string;
  obraId: string;
  novoSaldo: number;
  observacao: string;
}

export const StatusInspecaoEpc = {
  Conforme: 1,
  NaoConforme: 2,
} as const;

export const statusInspecaoEpcLabel: Record<number, string> = {
  1: 'Conforme',
  2: 'Não conforme',
};

export interface InstalacaoEpc {
  id: string;
  catalogoEpcId: string;
  obraId: string;
  localInstalacao?: string | null;
  quantidade: number;
  dataInstalacao: string;
  dataValidade?: string | null;
  dataUltimaInspecao?: string | null;
  statusUltimaInspecao?: number | null;
  observacoesInspecao?: string | null;
  dataRemocao?: string | null;
  observacoes?: string | null;
}

export type NovaInstalacaoEpc = Omit<
  InstalacaoEpc,
  'id' | 'dataUltimaInspecao' | 'statusUltimaInspecao' | 'observacoesInspecao' | 'dataRemocao' | 'observacoes'
>;

export interface RegistrarInspecaoEpc {
  dataInspecao: string;
  status: number;
  observacoes?: string | null;
}

export interface RegistrarRemocaoEpc {
  dataRemocao: string;
  observacoes?: string | null;
}

export interface CatalogoUniforme {
  referenciaVisual?: string | null;
  funcoesAtribuidas?: string[] | null;
  id: string;
  nome: string;
  categoria?: string | null;
  temFoto: boolean;
}

export type NovoCatalogoUniforme = Omit<CatalogoUniforme, 'id' | 'temFoto' | 'funcoesAtribuidas'>;
export type AtualizarCatalogoUniforme = Omit<CatalogoUniforme, 'temFoto'>;

export const MotivoEntregaUniforme = {
  Inicial: 0,
  Desgaste: 1,
  Extravio: 2,
  TrocaDeFuncao: 3,
} as const;

export const motivoEntregaUniformeLabel: Record<number, string> = {
  0: 'Entrega inicial',
  1: 'Desgaste',
  2: 'Extravio',
  3: 'Troca de função',
};

export interface EntregaUniforme {
  id: string;
  trabalhadorId: string;
  catalogoUniformeId: string;
  tamanho: string;
  quantidade: number;
  dataEntrega: string;
  motivoTipo: number;
  observacoes?: string | null;
}

export type NovaEntregaUniforme = Omit<EntregaUniforme, 'id' | 'tamanho'> & { tamanho?: string };

export const TipoMovimentacaoEstoqueUniforme = {
  EntradaManual: 0,
  SaidaEntrega: 1,
  AjusteManual: 2,
} as const;

export const tipoMovimentacaoEstoqueUniformeLabel: Record<number, string> = {
  4: 'Integração G-SUPRI',
  0: 'Entrada manual',
  1: 'Saída (entrega)',
  2: 'Ajuste manual',
};

export interface EstoqueUniformePorObra {
  catalogoUniformeId: string;
  catalogoUniformeNome: string;
  tamanho: string;
  saldo: number;
}

export interface MovimentacaoEstoqueUniforme {
  id: string;
  tipo: number;
  quantidade: number;
  saldoResultante: number;
  createdAtUtc: string;
  observacao?: string | null;
  entregaUniformeId?: string | null;
}

export interface TamanhoUniformeTrabalhador {
  catalogoUniformeId: string;
  catalogoUniformeNome: string;
  tamanho: string;
}

export interface ItemTamanhoUniforme {
  catalogoUniformeId: string;
  tamanho: string;
}

// Catálogo de APR/PT por atividade da obra (29/09): "modelo" = atividade + riscos do PGR.
export interface CatalogoDocumento {
  id: string;
  numero?: string | null;
  status: number;
  data: string;
  validade?: string | null;
  vigente: boolean;
}

export interface CatalogoAtividade {
  atividadeId: string;
  nome: string;
  descricao?: string | null;
  obraId: string;
  obraNome: string;
  pgrNome?: string | null;
  quantidadeRiscos: number;
  maiorNivelRisco?: number | null;
  aprs: CatalogoDocumento[];
  pts: CatalogoDocumento[];
}

export interface GerarDocumentoDaAtividade {
  atividadeId: string;
  local: string;
  equipeId: string | null;
  data: string;
  validade: string | null;
}

export interface Atividade {
  id: string;
  obraId: string;
  nome: string;
  descricao?: string | null;
  // Consulta da aba Atividades (07/11/2026): GHE de origem e riscos por faixa.
  gheNumero?: number | null;
  gheSetor?: string | null;
  riscosAltos?: number;
  riscosModerados?: number;
  riscosBaixos?: number;
}

export type NovaAtividade = Pick<Atividade, 'obraId' | 'nome' | 'descricao'>;

export interface EligibilityCheckItem {
  requisito: string;
  atendido: boolean;
  critico: boolean;
  detalhe?: string | null;
}

export interface EligibilityResult {
  liberado: boolean;
  itens: EligibilityCheckItem[];
  motivoBloqueioResumo?: string | null;
}

export interface AvaliarElegibilidadeQuery {
  trabalhadorId: string;
  obraId: string;
  atividadeId?: string | null;
  tipoAutorizacaoId?: string | null;
  permissaoTrabalhoId?: string | null;
  contextoModulo: string;
}

export interface Perigo {
  id: string;
  nome: string;
  agente?: string | null;
  fonte?: string | null;
  descricao?: string | null;
}

export type NovoPerigo = Omit<Perigo, 'id'>;

export const NivelRisco = {
  Trivial: 1,
  Baixo: 2,
  Moderado: 3,
  Alto: 4,
  Critico: 5,
} as const;

// Estrutura de SST da obra importada do PGR (GHE → funções → riscos) e do PCMSO (exames por função).
export interface GheFuncao {
  funcaoId: string;
  funcaoNome: string | null;
  cbo: string | null;
  quantidadeExpostos: number | null;
  descricaoAtividades: string | null;
}

export interface GheRisco {
  id: string;
  atividadeId: string;
  perigo: string | null;
  tipoAgente: string | null;
  consequencia: string | null;
  exposicao: string | null;
  probabilidade: number;
  severidade: number;
  nivelRisco: number;
  controlesExistentes: string | null;
  controlesAdicionais: string | null;
  status: number;
}

export interface Ghe {
  id: string;
  numero: number;
  setor: string | null;
  jornadaTrabalho: string | null;
  descricaoAmbiente: string | null;
  atividadesCriticas: string | null;
  fonteGeradora: string | null;
  medidasProtecaoExistentes: string | null;
  funcoes: GheFuncao[];
  riscos: GheRisco[];
}

// Atividades por função na OS (Entrega 4, 10/11/2026): a IA sugere, o técnico, o engenheiro de segurança ou o administrador da obra confirma.
export type EstadoAtividadeFuncao = 'SemDecisao' | 'Pendente' | 'Validada' | 'Descartada';
export interface FuncaoMatrizAtividades {
  funcaoId: string; nome: string; descricaoNoPgr?: string | null;
  validadas: number; pendentes: number; descartadas: number; semDecisao: number;
}
export interface AtividadeMatriz { atividadeId: string; nome: string; procedimentos: number }
export interface CelulaMatriz {
  atividadeId: string; funcaoId: string; estado: EstadoAtividadeFuncao;
  origem: 'Pgr' | 'SugestaoIa' | 'Manual' | null;
  justificativaIa?: string | null; validadoPorNome?: string | null; validadoEmUtc?: string | null;
}
export interface MatrizAtividadesFuncao {
  obraId: string; gheId: string; gheNumero: number;
  funcoes: FuncaoMatrizAtividades[]; atividades: AtividadeMatriz[]; celulas: CelulaMatriz[];
}
export interface ResultadoSugestaoAtividadesFuncao {
  sugeridos: number; preexistentesIgnorados: number; chamadasIa: number; tokensEntrada: number; tokensSaida: number;
}

export interface ExameFuncaoObra {
  id: string;
  funcaoId: string;
  funcaoNome: string | null;
  pcmsoDetalheId: string | null;
  exame: string;
  codigoExame: string | null;
  admissional: boolean;
  periodico: boolean;
  retornoTrabalho: boolean;
  mudancaRisco: boolean;
  demissional: boolean;
  periodicidadeMeses: number | null;
  observacao: string | null;
}

export const nivelRiscoLabel: Record<number, string> = {
  1: 'Trivial',
  2: 'Baixo',
  3: 'Moderado',
  4: 'Alto',
  5: 'Crítico',
};

export const StatusControleRisco = {
  Pendente: 1,
  EmAndamento: 2,
  Concluido: 3,
} as const;

export const statusControleRiscoLabel: Record<number, string> = {
  1: 'Pendente',
  2: 'Em andamento',
  3: 'Concluído',
};

export interface MatrizRiscoCelula {
  probabilidade: number;
  severidade: number;
  nivelRisco: number;
}

// Matriz versionada (25/10/2026): a vigente só se consulta; mudar é criar uma nova versão que a substitui.
export interface MatrizRiscoConfig {
  id: string;
  nome: string;
  numNiveisProbabilidade: number;
  numNiveisSeveridade: number;
  versao: number;
  vigente: boolean;
  vigenteDesdeUtc: string;
  substituidaEmUtc?: string | null;
  motivoRevisao?: string | null;
  revisadaPorNome?: string | null;
  celulas: MatrizRiscoCelula[];
}

export interface NovaVersaoMatrizRisco {
  nome: string;
  numNiveisProbabilidade: number;
  numNiveisSeveridade: number;
  celulas: MatrizRiscoCelula[];
  // Obrigatório a partir da versão 2.
  motivo?: string | null;
}

export interface Risco {
  id: string;
  atividadeId: string;
  perigoId: string;
  ambiente?: string | null;
  exposicao?: string | null;
  consequencia?: string | null;
  probabilidade: number;
  severidade: number;
  nivelRisco: number;
  controlesExistentes?: string | null;
  controlesAdicionais?: string | null;
  responsavelUsuarioId?: string | null;
  prazo?: string | null;
  status: number;
  trabalhadoresExpostosIds: string[];
}

export type NovoRisco = Omit<Risco, 'id' | 'nivelRisco'>;

export interface RiscoLoteItem {
  nomeAtividade: string;
  descricaoAtividade?: string | null;
  nomePerigo: string;
  agentePerigo?: string | null;
  ambiente?: string | null;
  exposicao?: string | null;
  consequencia?: string | null;
  probabilidade: number;
  severidade: number;
  controlesExistentes?: string | null;
  controlesAdicionais?: string | null;
}

export interface ImportarRiscosLoteResultado {
  atividadesCriadas: number;
  perigosCriados: number;
  riscosCriados: number;
}

export const StatusPgr = {
  EmElaboracao: 1,
  Vigente: 2,
  EmRevisao: 3,
  Encerrado: 4,
} as const;

export const statusPgrLabel: Record<number, string> = {
  1: 'Em elaboração',
  2: 'Vigente',
  3: 'Em revisão',
  4: 'Encerrado',
};

export interface Pgr {
  id: string;
  obraId: string;
  nome: string;
  descricao?: string | null;
  dataElaboracao: string;
  dataProximaRevisao?: string | null;
  dataTermino?: string | null;
  responsavelUsuarioId?: string | null;
  status: number;
}

export type NovoPgr = Omit<Pgr, 'id'>;

export interface RiscoClassificado {
  riscoId: string;
  perigoNome: string;
  nivelRisco: number;
  controlesExistentes?: string | null;
  controlesAdicionais?: string | null;
  status: number;
  // Ordem de Serviço (20/10/2026): avaliação confirmada e medidas por fase.
  probabilidade: number;
  severidade: number;
  consequencia?: string | null;
  avaliadoEmUtc?: string | null;
  avaliadoPorNome?: string | null;
  medidas: MedidaPrevencao[];
}

// Fase: 1 Antes, 2 Durante, 3 Após. Origem: 1 PGR, 2 Sugestão da IA, 3 Manual. Status: 1 Validada, 2 Pendente.
export interface MedidaPrevencao {
  id: string;
  fase: 1 | 2 | 3;
  texto: string;
  origem: 1 | 2 | 3;
  status: 1 | 2 | 3;
  validadoPorNome?: string | null;
  validadoEmUtc?: string | null;
}

export interface AtividadeCaracterizada {
  atividadeId: string;
  atividadeNome: string;
  itensOsPendentes: number;
  riscos: RiscoClassificado[];
}

export interface PlanoAcaoItem {
  id: string;
  pgrId: string;
  riscoId?: string | null;
  descricao: string;
  responsavelUsuarioId?: string | null;
  prazo?: string | null;
  dataConclusao?: string | null;
  status: number;
}

export type NovoPlanoAcaoItem = Omit<PlanoAcaoItem, 'id' | 'dataConclusao'>;

export interface PgrRevisao {
  id: string;
  pgrId: string;
  numeroRevisao: number;
  dataRevisao: string;
  motivo: string;
  responsavelUsuarioId?: string | null;
  // PDF da revisão (10/10/2026); o arquivo vem por obterDocumento(id).
  temDocumento?: boolean;
  documentoNomeArquivo?: string | null;
  criadoEmUtc?: string;
  criadoPorNome?: string | null;
}

export type NovaPgrRevisao = Pick<PgrRevisao, 'pgrId' | 'dataRevisao' | 'motivo' | 'responsavelUsuarioId'>;

export interface PcmsoRevisao {
  id: string;
  pcmsoDetalheId: string;
  numeroRevisao: number;
  dataRevisao: string;
  motivo: string;
  temDocumento: boolean;
  documentoNomeArquivo: string | null;
  criadoEmUtc: string;
  criadoPorNome: string | null;
}

// "Ler com IA" do PGR/PCMSO (10/10/2026). Status: 1 Pendente, 2 Lendo, 3 Concluída, 4 Falhou,
// 5 Cadastrada, 6 Descartada.
export type DocumentoLeituraIa = 'pgr' | 'pcmso';

export const StatusLeituraIa = { Pendente: 1, Lendo: 2, Concluida: 3, Falhou: 4, Cadastrada: 5, Descartada: 6 } as const;

export interface RiscoLidoIa {
  tipo: string;
  agente: string;
  danos: string | null;
  avaliacao: string | null;
  epc: string | null;
  epi: string | null;
  probabilidade: number;
  severidade: number;
  classificacaoDocumento: string | null;
  monitoramento: string | null;
}

export interface GheLidoIa {
  numero: number;
  setor: string | null;
  jornadaTrabalho: string | null;
  descricaoAmbiente: string | null;
  atividadesCriticas: string | null;
  funcoes: { nome: string; cbo: string | null; quantidadeExpostos: number | null }[];
  riscos: RiscoLidoIa[];
}

export interface ExameLidoIa {
  exame: string;
  codigo: string | null;
  admissional: boolean;
  periodico: boolean;
  retornoTrabalho: boolean;
  mudancaRisco: boolean;
  demissional: boolean;
  periodicidadeMeses: number | null;
}

export interface FuncaoLidaIa {
  nomeDocumento: string;
  cbo: string | null;
  ghes: number[];
  exames: number;
  funcaoIdSugerida: string | null;
  funcaoNomeSugerida: string | null;
  situacao: 'existe' | 'parecida' | 'nova';
}

export interface ResultadoLeituraIa {
  documento: 'PGR' | 'PCMSO';
  cabecalhoPgr: { responsavel: string | null; registro: string | null; revisao: string | null; inicio: string | null; revisaoSugerida: string | null; termino: string | null } | null;
  cabecalhoPcmso: { medicoNome: string | null; medicoCrm: string | null; dataElaboracao: string | null; validade: string | null } | null;
  ghes: GheLidoIa[];
  planoAcao: string[];
  examesPorFuncao: { funcao: string; exames: ExameLidoIa[] }[];
  funcoes: FuncaoLidaIa[];
  divergencias: { gravidade: 'alta' | 'media'; texto: string }[];
  diferencas: { tipo: 'incluido' | 'removido' | 'alterado'; oque: string; antes: string | null; depois: string | null }[];
  haEstruturaAtual: boolean;
}

export interface LeituraIa {
  id: string;
  documento: number;
  documentoId: string;
  obraId: string;
  status: number;
  etapa: string | null;
  passosConcluidos: number;
  passosTotal: number;
  erro: string | null;
  criadaEmUtc: string;
  concluidaEmUtc: string | null;
  cadastradaEmUtc: string | null;
  resultado: ResultadoLeituraIa | null;
}

export interface ResultadoCadastroEstrutura {
  ghes: number;
  riscos: number;
  exames: number;
  itensPlanoAcao: number;
  funcoesReaproveitadas: string[];
  funcoesCriadas: string[];
}

// Preenchimento do cadastro pelo PDF (16/10/2026): só a identificação do documento, para conferir.
export interface CabecalhoCadastroPgrIa {
  nome: string | null;
  obra: string | null;
  responsavel: string | null;
  registro: string | null;
  revisao: string | null;
  dataElaboracao: string | null;
  proximaRevisao: string | null;
  termino: string | null;
}

export interface CabecalhoCadastroPcmsoIa {
  nome: string | null;
  obra: string | null;
  versao: string | null;
  dataEmissao: string | null;
  validade: string | null;
  medicoNome: string | null;
  medicoCrm: string | null;
}

// "Nova revisão" do PGR/PCMSO: o PDF novo não apaga o anterior.
export interface DadosNovaRevisao {
  numeroRevisao: number | null;
  dataRevisao: string;
  motivo: string;
  arquivo: File;
}

function formularioNovaRevisao(documentoId: string, dados: DadosNovaRevisao): FormData {
  const formData = new FormData();
  formData.append('DocumentoId', documentoId);
  if (dados.numeroRevisao != null) formData.append('NumeroRevisao', String(dados.numeroRevisao));
  formData.append('DataRevisao', dados.dataRevisao);
  formData.append('Motivo', dados.motivo);
  formData.append('Arquivo', dados.arquivo);
  return formData;
}

async function enviarFormulario<T>(caminho: string, formData: FormData, signal?: AbortSignal): Promise<T> {
  const response = await fetch(`${API_BASE_URL}${caminho}`, { method: 'POST', headers: await montarHeadersAuth(), body: formData, signal });
  if (!response.ok) {
    const corpo = await response.text().catch(() => '');
    throw new Error(extrairMensagemErro(corpo, response.status, response.statusText));
  }
  return (await response.json()) as T;
}

async function baixarBlobOuNulo(caminho: string): Promise<Blob | null> {
  const response = await fetch(`${API_BASE_URL}${caminho}`, { headers: await montarHeadersAuth() });
  if (response.status === 404) return null;
  if (!response.ok) {
    const corpo = await response.text().catch(() => '');
    throw new Error(extrairMensagemErro(corpo, response.status, response.statusText));
  }
  return response.blob();
}

export interface PgrDetalhe {
  pgr: Pgr;
  atividades: AtividadeCaracterizada[];
  planoDeAcao: PlanoAcaoItem[];
  revisoes: PgrRevisao[];
}

export const StatusPcmso = {
  EmElaboracao: 1,
  Vigente: 2,
  EmRevisao: 3,
  Encerrado: 4,
} as const;

export const statusPcmsoLabel: Record<number, string> = {
  1: 'Em elaboração',
  2: 'Vigente',
  3: 'Em revisão',
  4: 'Encerrado',
};

export const TipoArea = {
  AreaDeTrabalho: 1,
  ZonaDeRisco: 2,
  Armazenamento: 3,
  Alojamento: 4,
} as const;

export const tipoAreaLabel: Record<number, string> = {
  1: 'Área de trabalho',
  2: 'Zona de risco',
  3: 'Armazenamento',
  4: 'Alojamento',
};

export const StatusArea = {
  Ativa: 1,
  Inativa: 2,
  Bloqueada: 3,
} as const;

export const statusAreaLabel: Record<number, string> = {
  1: 'Ativa',
  2: 'Inativa',
  3: 'Bloqueada',
};

export interface AreaSst {
  id: string;
  codigo: string;
  nome: string;
  tipo: number;
  obraId: string;
  detalhesLocalizacao?: string | null;
  riscos: string[];
  requisitos: string[];
  status: number;
}

export type NovaAreaSst = Omit<AreaSst, 'id'>;

export const TipoTag = {
  Ntag215: 1,
  Ntag213: 2,
  QrCode: 3,
  Rfid: 4,
} as const;

export const tipoTagLabel: Record<number, string> = {
  1: 'NTAG215',
  2: 'NTAG213',
  3: 'QR Code',
  4: 'RFID',
};

export const StatusTag = {
  Disponivel: 1,
  Vinculada: 2,
  Desativada: 3,
  Perdida: 4,
} as const;

export const statusTagLabel: Record<number, string> = {
  1: 'Disponível',
  2: 'Vinculada',
  3: 'Desativada',
  4: 'Perdida',
};

export const TipoEntidadeVinculada = {
  Area: 1,
  Ativo: 2,
  Trabalhador: 3,
  Veiculo: 4,
  ItemInspecionavel: 5,
  Alojamento: 6,
  Inspecao: 7,
} as const;

export const tipoEntidadeVinculadaLabel: Record<number, string> = {
  1: 'Área',
  2: 'Ativo',
  3: 'Funcionário',
  4: 'Veículo',
  5: 'Item de inspeção',
  6: 'Alojamento',
  7: 'Inspeção',
};

export interface TagIdentificacao {
  id: string;
  uid: string;
  tipo: number;
  status: number;
  entidadeVinculadaTipo?: number | null;
  entidadeVinculadaId?: string | null;
  // Só vem preenchido para Veículo, Item de inspeção e Alojamento (os demais a tela nomeia pelas próprias listas).
  entidadeVinculadaNome?: string | null;
}

export type NovaTagIdentificacao = { uid: string; tipo: number };

export interface ResolverTagDto {
  tagId: string;
  uid: string;
  tipo: number;
  status: number;
  entidadeVinculadaTipo?: number | null;
  entidadeVinculadaId?: string | null;
  entidadeVinculadaNome?: string | null;
}

export interface AreaPublicaDto {
  tipoRecurso: 'area';
  codigo: string;
  nome: string;
  tipo: number;
  status: number;
  riscos: string[];
  requisitos: string[];
  detalhesLocalizacao?: string | null;
}

export interface EpiAtivoPublico {
  catalogoEpiNome: string;
  dataValidade?: string | null;
}

export interface TreinamentoPublico {
  cursoNome: string;
  dataValidade: string;
}

export interface DdsPublico {
  data: string;
  obraNome: string;
  tema?: string | null;
}

// Crachá digital de um trabalhador (NTAG215/QR do capacete) — mesma rota de AreaPublicaDto,
// distinguido pelo campo tipoRecurso. Ver ResolverTrabalhadorPublicoQuery.cs: nunca inclui CPF/RG/
// admissão/ocorrências — só o suficiente pra um fiscal em campo checar aptidão/EPI/treinamento.
export interface TrabalhadorPublicoDto {
  tipoRecurso: 'trabalhador';
  trabalhadorId: string;
  nome: string;
  matricula: string;
  funcaoNome: string;
  obraNome: string;
  temFoto: boolean;
  // Ausente na leitura anônima da tag (dado de saúde só sai autenticado) — ver
  // ResolverTrabalhadorPublicoQuery.IncluirDadosSensiveis.
  statusAptidao?: string | null;
  episAtivos: EpiAtivoPublico[];
  treinamentos: TreinamentoPublico[];
  historicoDds: DdsPublico[];
}

// Adesivo de inspeção (LIBERADO / INSPECIONADO / NÃO LIBERADO). Contrato da API: GET api/inspecoes/{id}/adesivo.
export type SituacaoAdesivo = 'Liberado' | 'Inspecionado' | 'NaoLiberado';
export type FormatoAdesivo = 'A4' | 'Etiqueta';

export interface AdesivoInspecaoInfo {
  disponivel: boolean;
  motivoIndisponivel: string | null;
  situacao: SituacaoAdesivo;
  objetoIdentificacao: string;
  tema: string;
  obraNome: string;
  proximaInspecaoEm: string | null;
}

export interface GerarAdesivoRequest {
  formato: FormatoAdesivo;
  /** 1..8, só no formato A4 (grade 2 colunas x 4 linhas). */
  posicao?: number;
}

// Leitura pública do QR do adesivo (GET sst/p/{codigoOuUid}): situação ATUAL do equipamento/local, nunca
// CPF nem o detalhe das não conformidades. O contrato chama o discriminador de `tipo: "Equipamento"`;
// `tipoRecurso: 'equipamento'` é aceito também, por consistência com os outros recursos públicos.
export interface EquipamentoPublicoDto {
  tipo: 'Equipamento';
  tipoRecurso?: 'equipamento';
  situacao: SituacaoAdesivo | 'SemInspecao';
  objetoIdentificacao: string;
  /** Setor e sala do item. */
  local?: string | null;
  /** QR de item cadastrado: o técnico da obra pode inspecionar. */
  aceitaInspecao?: boolean;
  tema: string;
  obraNome: string;
  ultimaInspecaoEm: string;
  proximaInspecaoEm?: string | null;
  protocolo: string;
  protocoloAtual: string;
  inspetorNome: string;
  /** Há PDF assinado da inspeção do adesivo para abrir pelo QR (sem login, decisão do usuário em 18/11/2026). */
  temDocumento?: boolean;
}

export type RecursoPublico = AreaPublicaDto | TrabalhadorPublicoDto | EquipamentoPublicoDto;

export function ehEquipamentoPublico(recurso: RecursoPublico | null): recurso is EquipamentoPublicoDto {
  if (!recurso) return false;
  return recurso.tipoRecurso === 'equipamento' || (recurso as { tipo?: unknown }).tipo === 'Equipamento';
}

export interface QrCodeTrabalhador {
  trabalhadorId: string;
  trabalhadorNome: string;
  matricula: string;
  obraId: string;
  obraNome: string;
  tagId: string;
  uid: string;
  urlPerfil: string;
  jaExistia: boolean;
}

export const StatusApr = {
  EmElaboracao: 1,
  AguardandoAprovacao: 2,
  Aprovada: 3,
  Reprovada: 4,
  Encerrada: 5,
} as const;

export const statusAprLabel: Record<number, string> = {
  1: 'Em elaboração',
  2: 'Aguardando aprovação',
  3: 'Aprovada',
  4: 'Reprovada',
  5: 'Encerrada',
};

// Renomeado para bater com os 3 papéis literais do formulário "APR REV.02" (planilha do usuário,
// 2026-08-29): Envolvido é a linha de "Ass./Visto" da equipe exposta; Elaboração e Supervisão são os
// dois blocos formais do rodapé do documento.
export const PapelAssinaturaApr = {
  Envolvido: 1,
  Elaboracao: 2,
  Supervisao: 3,
} as const;

export const papelAssinaturaAprLabel: Record<number, string> = {
  1: 'Envolvido',
  2: 'Elaboração / SST / Responsável Técnico',
  3: 'Supervisão / Encarregado / Engenharia',
};

// Matriz de critérios própria da APR (aba "Matriz de Risco" da planilha) — fórmula fixa
// (1-4 Baixo, 5-9 Moderado, 10-15 Alto, 16-25 Crítico), distinta da matriz configurável genérica
// do módulo Riscos (NivelRisco).
export const NivelRiscoApr = {
  Baixo: 1,
  Moderado: 2,
  Alto: 3,
  Critico: 4,
} as const;

export const nivelRiscoAprLabel: Record<number, string> = {
  1: 'BAIXO',
  2: 'MODERADO',
  3: 'ALTO',
  4: 'CRÍTICO',
};

// Cores idênticas à formatação condicional da planilha original.
export const nivelRiscoAprCor: Record<number, string> = {
  1: '#A9D18E',
  2: '#FFD966',
  3: '#F4B183',
  4: '#C00000',
};

export interface Apr {
  id: string;
  numeroApr?: string | null;
  atividadeId: string;
  atividadeNome: string;
  obraId?: string | null;
  obraNome?: string | null;
  local: string;
  maquinasEquipamentos?: string | null;
  pgrReferencia?: string | null;
  equipeId?: string | null;
  equipeNome?: string | null;
  data: string;
  validade?: string | null;
  status: number;
  aprovadoPorUsuarioId?: string | null;
  aprovadoPorUsuarioNome?: string | null;
  dataAprovacao?: string | null;
  motivoReprovacao?: string | null;
  // 05/11: quem elabora e quem supervisiona (assinam por biometria).
  elaboradorTrabalhadorId?: string | null;
  elaboradorNome?: string | null;
  // Foto de quem elabora na lista (25/11/2026).
  elaboradorTemFoto?: boolean;
  supervisorTrabalhadorId?: string | null;
  supervisorNome?: string | null;
}

export interface NovaApr {
  atividadeId: string;
  local: string;
  maquinasEquipamentos?: string | null;
  pgrReferencia?: string | null;
  equipeId?: string | null;
  data: string;
  validade?: string | null;
  responsaveisIds: string[];
  elaboradorTrabalhadorId?: string | null;
  supervisorTrabalhadorId?: string | null;
}

export type AtualizarAprPayload = NovaApr & { id: string };

export interface AprEtapaRisco {
  id: string;
  aprEtapaId: string;
  perigoEventoPerigoso: string;
  fonteCircunstancia?: string | null;
  possiveisLesoes?: string | null;
  trabalhadoresExpostos?: string | null;
  probabilidadeInicial: number;
  severidadeInicial: number;
  nivelRiscoInicial: number;
  medidasPrevencao?: string | null;
  responsavel?: string | null;
  probabilidadeResidual: number;
  severidadeResidual: number;
  nivelRiscoResidual: number;
}

export type NovoAprEtapaRisco = Omit<AprEtapaRisco, 'id' | 'nivelRiscoInicial' | 'nivelRiscoResidual'>;

export interface AprEtapa {
  id: string;
  aprId: string;
  ordem: number;
  descricao: string;
  riscos: AprEtapaRisco[];
}

export interface NovaAprEtapa {
  aprId: string;
  ordem: number;
  descricao: string;
}

export interface AprResponsavel {
  id: string;
  aprId: string;
  trabalhadorId: string;
  trabalhadorNome: string;
  trabalhadorFuncaoNome?: string | null;
}

export interface AprAssinatura {
  id: string;
  aprId: string;
  trabalhadorId: string;
  trabalhadorNome: string;
  papel: number;
  dataAssinatura: string;
  trabalhadorFuncaoNome?: string | null;
  metodoAutenticacao?: number;
  // 05/11: true = assinatura por digital/facial no quiosque; false = registro antigo por clique.
  biometrica?: boolean;
}

export interface NovaAprAssinatura {
  aprId: string;
  trabalhadorId: string;
  papel: number;
}

export interface AprDetalhe {
  apr: Apr;
  etapas: AprEtapa[];
  responsaveis: AprResponsavel[];
  assinaturas: AprAssinatura[];
}

// PT REV.01 — reformulação literal do formulário "PT – PERMISSÃO DE TRABALHO" (planilha do
// usuário, 2026-08-29). Mesmo princípio da APR REV.02: os catálogos fixos do documento (§2 a §5)
// viram enums no backend (não catálogos editáveis), refletidos aqui como const objects + labels.
export const StatusPt = {
  EmElaboracao: 1,
  Autorizada: 2,
  Suspensa: 3,
  Encerrada: 4,
} as const;

export const statusPtLabel: Record<number, string> = {
  1: 'Em elaboração',
  2: 'Autorizada',
  3: 'Suspensa',
  4: 'Encerrada',
};

export const ItemPreRequisitoPt = {
  AprEspecificaRevisadaDisponivel: 1,
  PgrInventarioRiscosCompativel: 2,
  InspecoesChecklistsEquipamentosValidos: 3,
  ProcedimentoInstrucaoTrabalhoAplicavelDisponivel: 4,
  TrabalhadoresCapacitadosAutorizadosAptos: 5,
  PlanoEmergenciaMeiosComunicacaoConhecidos: 6,
} as const;

export const itemPreRequisitoPtLabel: Record<number, string> = {
  1: 'APR específica da atividade revisada e disponível',
  2: 'PGR / Inventário de Riscos compatível com a atividade',
  3: 'Inspeções / checklists dos equipamentos válidos',
  4: 'Procedimento / instrução de trabalho aplicável disponível',
  5: 'Funcionários capacitados, autorizados e aptos quando aplicável',
  6: 'Plano de emergência e meios de comunicação conhecidos pela equipe',
};

export const TipoTrabalhoEspecialPt = {
  TrabalhoEmAltura: 1,
  TrabalhoAQuenteFonteIgnicao: 2,
  BloqueioEnergiasPerigosas: 3,
  DemolicaoCortePerfuracao: 4,
  EspacoConfinado: 5,
  EscavacaoValaFundacao: 6,
  TrabalhoProximoTrafegoVias: 7,
  MaquinasEquipamentos: 8,
  EletricidadeIntervencaoEletrica: 9,
  MovimentacaoIcamentoCargas: 10,
  ProdutosQuimicosInflamaveis: 11,
  Outro: 12,
} as const;

export const tipoTrabalhoEspecialPtLabel: Record<number, string> = {
  1: 'Trabalho em altura – NR-35',
  2: 'Trabalho a quente / fonte de ignição',
  3: 'Bloqueio de energias perigosas (LOTO)',
  4: 'Demolição / corte / perfuração',
  5: 'Espaço confinado – NR-33',
  6: 'Escavação / vala / fundação',
  7: 'Trabalho próximo a tráfego / vias',
  8: 'Máquinas e equipamentos',
  9: 'Eletricidade / intervenção elétrica – NR-10',
  10: 'Movimentação e içamento de cargas',
  11: 'Produtos químicos / inflamáveis',
  12: 'Outro',
};

export const ItemVerificacaoPt = {
  AreaIsoladaSinalizadaAcessoControlado: 1,
  AprDiscutidaComEquipeAntesDoInicio: 2,
  InterferenciasExistentesIdentificadas: 3,
  FontesEnergiaIdentificadasBloqueadasTestadas: 4,
  MaquinasFerramentasAcessoriosInspecionados: 5,
  EpcsInstaladosCondicoesUso: 6,
  EpisDisponiveisAdequadosCaValido: 7,
  CondicoesAcessoCirculacaoIluminacaoOrganizacao: 8,
  CondicoesMeteorologicasPermitemExecucaoSegura: 9,
  RiscoQuedaPessoasObjetosControlado: 10,
  RiscoIncendioExplosaoControladoExtintorDisponivel: 11,
  AtmosferaAvaliadaMonitorada: 12,
  EscavacoesTaludesEscoramentosAcessosInspecionados: 13,
  PlanoIcamentoAcessoriosMovimentacaoVerificados: 14,
  VigiaObservadorSinaleiroApoioDefinido: 15,
} as const;

export const itemVerificacaoPtLabel: Record<number, string> = {
  1: 'Área isolada, sinalizada e com acesso controlado?',
  2: 'APR discutida com toda a equipe antes do início?',
  3: 'Interferências existentes identificadas (redes, tubulações, energia, tráfego etc.)?',
  4: 'Fontes de energia identificadas, bloqueadas e testadas quando aplicável?',
  5: 'Máquinas, ferramentas, acessórios e dispositivos inspecionados e adequados?',
  6: 'EPCs instalados e em condições de uso?',
  7: 'EPIs definidos na APR disponíveis, adequados, com CA válido quando aplicável?',
  8: 'Condições de acesso, circulação, iluminação e organização adequadas?',
  9: 'Condições meteorológicas permitem execução segura da atividade?',
  10: 'Risco de queda de pessoas/objetos controlado quando aplicável?',
  11: 'Risco de incêndio/explosão controlado; extintor adequado disponível quando aplicável?',
  12: 'Atmosfera avaliada/monitorada quando aplicável (O₂, inflamáveis e tóxicos)?',
  13: 'Escavações/taludes/escoramentos/acessos inspecionados quando aplicável?',
  14: 'Plano de içamento e acessórios de movimentação verificados quando aplicável?',
  15: 'Vigia, observador, sinaleiro ou funcionário de apoio definido quando aplicável?',
};

export const RespostaVerificacaoPt = {
  Conforme: 1,
  NaoConforme: 2,
  NaoAplicavel: 3,
} as const;

export const respostaVerificacaoPtLabel: Record<number, string> = {
  1: 'Conforme',
  2: 'Não Conforme',
  3: 'Não Aplicável',
};

export const ItemEpiPt = {
  Capacete: 1,
  Oculos: 2,
  ProtetorFacial: 3,
  ProtetorAuditivo: 4,
  Luvas: 5,
  Calcado: 6,
  Respirador: 7,
  CinturaoTalabarte: 8,
  VestimentaEspecifica: 9,
} as const;

export const itemEpiPtLabel: Record<number, string> = {
  1: 'Capacete',
  2: 'Óculos',
  3: 'Protetor facial',
  4: 'Protetor auditivo',
  5: 'Luvas',
  6: 'Calçado',
  7: 'Respirador',
  8: 'Cinturão/talabarte',
  9: 'Vestimenta específica',
};

export const ItemEpcPt = {
  IsolamentoBarreira: 1,
  GuardaCorpo: 2,
  LinhaDeVida: 3,
  Extintor: 4,
  ExaustaoVentilacao: 5,
  DetectorGases: 6,
  KitResgate: 7,
  Iluminacao: 8,
  Sinalizacao: 9,
} as const;

export const itemEpcPtLabel: Record<number, string> = {
  1: 'Isolamento/barreira',
  2: 'Guarda-corpo',
  3: 'Linha de vida',
  4: 'Extintor',
  5: 'Exaustão/ventilação',
  6: 'Detector de gases',
  7: 'Kit de resgate',
  8: 'Iluminação',
  9: 'Sinalização',
};

export interface PermissaoTrabalho {
  id: string;
  numeroPt?: string | null;
  atividadeId: string;
  atividadeNome: string;
  obraId?: string | null;
  obraNome?: string | null;
  descricaoAtividade: string;
  local: string;
  empresaExecutante?: string | null;
  equipeId?: string | null;
  equipeNome?: string | null;
  data: string;
  horarioInicio?: string | null;
  horarioFim?: string | null;
  validade?: string | null;
  responsavelExecucaoUsuarioId?: string | null;
  responsavelExecucaoUsuarioNome?: string | null;
  // Foto do responsável pela execução na lista (25/11/2026).
  responsavelExecucaoTrabalhadorId?: string | null;
  responsavelExecucaoTemFoto?: boolean;
  responsavelAreaUsuarioId?: string | null;
  responsavelAreaUsuarioNome?: string | null;
  status: number;
  autorizadoPorUsuarioId?: string | null;
  autorizadoPorUsuarioNome?: string | null;
  dataAutorizacao?: string | null;
  dataAssinaturaExecucao?: string | null;
  responsavelSstUsuarioId?: string | null;
  responsavelSstUsuarioNome?: string | null;
  dataAssinaturaSst?: string | null;
  suspensaPorUsuarioId?: string | null;
  suspensaPorUsuarioNome?: string | null;
  dataSuspensao?: string | null;
  motivoSuspensao?: string | null;
  revalidadaPorUsuarioId?: string | null;
  revalidadaPorUsuarioNome?: string | null;
  dataRevalidacao?: string | null;
  encerradaPorUsuarioId?: string | null;
  encerradaPorUsuarioNome?: string | null;
  dataEncerramento?: string | null;
  observacoesEncerramento?: string | null;
  outrosEpis?: string | null;
  outrosEpcs?: string | null;
}

export interface NovaPermissaoTrabalho {
  atividadeId: string;
  descricaoAtividade: string;
  local: string;
  empresaExecutante?: string | null;
  equipeId?: string | null;
  data: string;
  horarioInicio?: string | null;
  horarioFim?: string | null;
  validade?: string | null;
  responsavelExecucaoUsuarioId?: string | null;
  responsavelAreaUsuarioId?: string | null;
  responsaveisIds: string[];
}

export interface AtualizarPermissaoTrabalhoPayload extends NovaPermissaoTrabalho {
  id: string;
}

export interface PermissaoTrabalhoPreRequisito {
  id: string;
  permissaoTrabalhoId: string;
  item: number;
  atendido: boolean;
}

export interface PermissaoTrabalhoTipoTrabalho {
  id: string;
  permissaoTrabalhoId: string;
  tipo: number;
  descricaoOutro?: string | null;
}

export interface TipoTrabalhoPtInput {
  tipo: number;
  descricaoOutro?: string | null;
}

export interface PermissaoTrabalhoVerificacao {
  id: string;
  permissaoTrabalhoId: string;
  item: number;
  resposta?: number | null;
}

export interface PermissaoTrabalhoEpi {
  id: string;
  permissaoTrabalhoId: string;
  item: number;
  complemento?: string | null;
}

export interface EpiPtInput {
  item: number;
  complemento?: string | null;
}

export interface PermissaoTrabalhoEpc {
  id: string;
  permissaoTrabalhoId: string;
  item: number;
}

export interface PermissaoTrabalhoRiscoCritico {
  id: string;
  permissaoTrabalhoId: string;
  riscoCondicao: string;
  controleComplementar?: string | null;
  responsavelEvidencia?: string | null;
}

export interface NovaPermissaoTrabalhoRiscoCritico {
  permissaoTrabalhoId: string;
  riscoCondicao: string;
  controleComplementar?: string | null;
  responsavelEvidencia?: string | null;
}

export interface PermissaoTrabalhoResponsavel {
  id: string;
  permissaoTrabalhoId: string;
  trabalhadorId: string;
  trabalhadorNome: string;
  trabalhadorFuncaoNome?: string | null;
}

export interface PermissaoTrabalhoDetalhe {
  permissaoTrabalho: PermissaoTrabalho;
  preRequisitos: PermissaoTrabalhoPreRequisito[];
  tiposTrabalho: PermissaoTrabalhoTipoTrabalho[];
  verificacoes: PermissaoTrabalhoVerificacao[];
  epis: PermissaoTrabalhoEpi[];
  epcs: PermissaoTrabalhoEpc[];
  riscosCriticos: PermissaoTrabalhoRiscoCritico[];
  responsaveis: PermissaoTrabalhoResponsavel[];
}

export const StatusUsuario = {
  Ativo: 1,
  Inativo: 2,
  Bloqueado: 3,
} as const;

export const statusUsuarioLabel: Record<number, string> = {
  1: 'Ativo',
  2: 'Inativo',
  3: 'Bloqueado',
};

export const TipoPerfilAcesso = {
  Administrador: 1,
  Diretor: 2,
  GestorQsms: 3,
  EngenheiroSeguranca: 4,
  TecnicoSeguranca: 5,
  MedicoDoTrabalho: 6,
  Rh: 7,
  GestorDeObra: 8,
  Encarregado: 9,
  Trabalhador: 10,
  Auditor: 11,
  Terceiro: 12,
} as const;

export const tipoPerfilAcessoLabel: Record<number, string> = {
  1: 'Administrador',
  2: 'Diretor',
  3: 'Gestor QSMS',
  4: 'Engenheiro de Segurança',
  5: 'Técnico de Segurança',
  6: 'Médico do Trabalho',
  7: 'RH',
  8: 'Gestor de Obra',
  9: 'Encarregado',
  10: 'Funcionário',
  11: 'Auditor',
  12: 'Terceiro',
};

export const EscopoAcesso = {
  Global: 1,
  Unidade: 2,
  Obra: 3,
  Proprio: 4,
} as const;

export const escopoAcessoLabel: Record<number, string> = {
  1: 'Global',
  2: 'Unidade',
  3: 'Obra',
  4: 'Próprio',
};

export interface UsuarioPerfilObra {
  id: string;
  perfilAcessoId: string;
  perfilAcessoNome: string;
  obraId?: string | null;
  obraNome?: string | null;
}

// Relatórios gerados pelo sistema (lista de presença do DDS, boletim semanal, ocorrência): imagem + PDF, enviados
// ao Telegram e ao sininho do Teams.
export const TipoRelatorio = {
  ListaPresencaDds: 1,
  BoletimSemanal: 2,
  Ocorrencia: 3,
  AvisoDocumentosVencidos: 4,
  AuditoriaAssinaturas: 5,
} as const;

// Envios automáticos (10/12/2026): um bloco por envio (tipos 1, 4, 5 e 6) com liga/desliga, hora, dias, canais,
// pausa, quem recebe por obra e o último envio pessoa por pessoa. Substitui "Destinatários" + "Envios agendados".
export const CanalEnvioAutomatico = {
  WhatsApp: 1,
  Sininho: 2,
  Telegram: 4,
  Email: 8,
} as const;

export interface PessoaEnvioAutomatico {
  usuarioId: string;
  nome: string;
  whatsAppOk: boolean;
  telefoneFinal: string | null;
}

export interface ObraEnvioAutomatico {
  /** null = Todas as obras (consolidado). */
  obraId: string | null;
  obra: string;
  pausadoAte: string | null;
  pessoas: PessoaEnvioAutomatico[];
}

export interface EntregaUltimoEnvio {
  nome: string;
  status: 'lido' | 'entregue' | 'enviado' | 'falhou';
  erro: string | null;
}

export interface EnvioAutomatico {
  tipo: number;
  nome: string;
  descricao: string;
  ligado: boolean;
  /** "HH:mm"; null no tipo 6. */
  horario: string | null;
  /** bits 1 << dia (domingo = 0 ... sábado = 6); 127 = todo dia; 62 = seg a sex; null no tipo 6. */
  diasSemana: number | null;
  /** bits de CanalEnvioAutomatico. */
  canais: number;
  canaisDisponiveis: number;
  avisarFalha: boolean;
  /** Só tipo 6: 1 = Inspeção, 2 = Ocorrência / investigação, 4 = Lembrete de quem não assinou. */
  opcoes: number | null;
  pausadoDe: string | null;
  pausadoAte: string | null;
  emPausaHoje: boolean;
  /** Horário de Brasília, ISO sem fuso. */
  proximoEnvioEm: string | null;
  ultimaExecucaoEm: string | null;
  ultimaQuantidade: number | null;
  alteradoPorNome: string | null;
  alteradoEm: string | null;
  aguardandoMeta: boolean;
  podeTestar: boolean;
  obras: ObraEnvioAutomatico[];
  ultimoEnvio: EntregaUltimoEnvio[];
}

/** Mantido para a tela antiga (EnviosAgendadosTab), que deixou de ser usada. */
export type EnvioAgendado = EnvioAutomatico;

export interface SalvarEnvioAutomatico {
  ligado: boolean;
  pausadoDe: string | null;
  pausadoAte: string | null;
  horario: string | null;
  diasSemana: number | null;
  canais: number;
  avisarFalha: boolean;
  opcoes: number | null;
}

export interface PreviaEnvioAutomatico {
  titulo: string;
  texto: string;
  imagemBase64: string | null;
  botao: string | null;
  aviso: string | null;
}

export const tipoRelatorioLabel: Record<number, string> = {
  [TipoRelatorio.ListaPresencaDds]: 'Lista de presença',
  [TipoRelatorio.BoletimSemanal]: 'Boletim semanal',
  [TipoRelatorio.Ocorrencia]: 'Ocorrência',
};

export interface RelatorioLista {
  id: string;
  tipo: number;
  obraId: string | null;
  obraNome: string | null;
  titulo: string;
  resumo: string;
  geradoEm: string;
  temPdf: boolean;
}

export interface DestinatarioRelatorio {
  id: string;
  usuarioId: string;
  usuarioNome: string;
  usuarioEmail: string | null;
  // true quando o usuário já entrou no app pelo Teams. O sininho não depende disso (sem ele, vai pelo e-mail).
  jaEntrouNoApp: boolean;
  obraId: string | null;
  obraNome: string | null;
  listaPresenca: boolean;
  boletimSemanal: boolean;
  ocorrencia: boolean;
}

export interface SalvarDestinatarioRelatorio {
  usuarioId: string;
  obraId: string | null;
  listaPresenca: boolean;
  boletimSemanal: boolean;
  ocorrencia: boolean;
}

export type UsuarioOpcao = Pick<Usuario, 'id' | 'nome'>;

export interface Usuario {
  id: string;
  // Nulo até o primeiro login via Teams SSO: é vinculado automaticamente pelo backend
  // (claim 'oid' do token), nunca digitado manualmente no cadastro.
  azureAdObjectId: string | null;
  email: string;
  nome: string;
  status: number;
  ultimoLoginUtc?: string | null;
  trabalhadorId?: string | null;
  // WhatsApp no perfil (10/12/2026): canal principal dos avisos. E.164; só recebe com autorização LGPD.
  whatsApp?: string | null;
  consentimentoWhatsAppEm?: string | null;
  consentimentoWhatsAppRegistradoPor?: string | null;
  perfisPorObra: UsuarioPerfilObra[];
}

export interface NovoUsuario {
  email: string;
  nome: string;
  trabalhadorId?: string | null;
}

export interface AtualizarUsuarioPayload {
  id: string;
  nome: string;
  status: number;
  trabalhadorId?: string | null;
  whatsApp?: string | null;
  autorizaWhatsApp?: boolean;
}

export interface PerfilAcesso {
  id: string;
  tipo?: number | null;
  nome: string;
  descricao?: string | null;
  ehSistema: boolean;
  quantidadePermissoes: number;
}

export interface NovoPerfilAcesso {
  nome: string;
  descricao?: string | null;
}

export interface PerfilAcessoPermissao {
  id: string;
  permissaoId: string;
  permissaoCodigo: string;
  permissaoModulo: string;
  permissaoAcao: string;
  escopo: number;
  permitido: boolean;
}

export interface ItemPermissaoPerfil {
  permissaoId: string;
  escopo: number;
  permitido: boolean;
}

export interface Permissao {
  id: string;
  codigo: string;
  modulo: string;
  acao: string;
  descricao: string;
}

export const TipoInspecao = {
  Obra: 1,
  Canteiro: 2,
  Epi: 3,
  Epc: 4,
  Maquinas: 5,
  Ferramentas: 6,
  Andaimes: 7,
  Escadas: 8,
  Eletrica: 9,
  Altura: 10,
  EspacoConfinado: 11,
  Comportamental: 12,
  Terceiros: 13,
  Alojamento: 14,
  Veiculo: 15,
  // Tema criado pelo usuário (ex.: Andaime), com itens cadastrados por obra.
  Tema: 16,
} as const;

export const tipoInspecaoLabel: Record<number, string> = {
  1: 'Obra',
  2: 'Canteiro',
  3: 'EPI',
  4: 'EPC',
  5: 'Máquinas',
  6: 'Ferramentas',
  7: 'Andaimes',
  8: 'Escadas',
  9: 'Elétrica',
  10: 'Altura',
  11: 'Espaço confinado',
  12: 'Comportamental',
  13: 'Terceiros',
  14: 'Alojamento',
  15: 'Veículo',
  16: 'Tema',
};

// Tipos de veículo/equipamento com checklist próprio (planilha CHECK LIST - AT CUIA, 02/10/2026).
export const TipoVeiculo = {
  CaminhaoBasculante: 1,
  Retroescavadeira: 2,
  EscavadeiraHidraulica: 3,
  CaminhaoCarroceria: 4,
  CaminhaoMunck: 5,
} as const;

export const tipoVeiculoLabel: Record<number, string> = {
  1: 'Caminhão basculante',
  2: 'Retroescavadeira',
  3: 'Escavadeira hidráulica',
  4: 'Caminhão carroceria',
  5: 'Caminhão munck',
};

// Rótulo no plural, usado nos cards de tipo ("Retroescavadeiras").
export const tipoVeiculoLabelPlural: Record<number, string> = {
  1: 'Caminhões basculantes',
  2: 'Retroescavadeiras',
  3: 'Escavadeiras hidráulicas',
  4: 'Caminhões carroceria',
  5: 'Caminhões munck',
};

// Câmeras de monitoramento de EPI (piloto). A API serializa enums como número (sem JsonStringEnumConverter).
export const TipoCamera = { Canteiro: 1, Portaria: 2 } as const;
export const tipoCameraLabel: Record<number, string> = { 1: 'Canteiro', 2: 'Portaria' };

export const SituacaoOcorrenciaEpi = { Nova: 1, Conferida: 2, FalsoAlerta: 3 } as const;
export const situacaoOcorrenciaEpiLabel: Record<number, string> = { 1: 'Nova', 2: 'Conferida', 3: 'Falso alerta' };

export interface CameraResumo {
  id: string;
  obraId: string;
  obraNome: string;
  nome: string;
  areaSstId: string | null;
  areaNome: string | null;
  tipo: number;
  habilitada: boolean;
  intervaloMinimoAlertasMinutos: number;
  ultimaAnaliseEmUtc: string | null;
  ocorrenciasHoje: number;
  totalAnalises: number;
  // Consumo real da IA e custo em dólares; "NoDia" vale para diaDoConsumo (data em Brasília).
  totalTokensEntrada: number;
  totalTokensSaida: number;
  custoTotalUsd: number;
  diaDoConsumo: string | null;
  analisesNoDia: number;
  custoNoDiaUsd: number;
  // Câmera IP (fonte Rtsp), lida pelo agente da obra. situacaoConexao vem calculada no servidor e é nula para
  // câmera de navegador ou desligada. Campos opcionais: respostas antigas (cache do service worker) não os trazem.
  fonte?: number;
  equipamentoCameraId?: string | null;
  equipamentoNome?: string | null;
  canal?: number | null;
  stream?: number | null;
  intervaloEnvioSegundos?: number;
  situacaoConexao?: string | null;
  ultimoQuadroRecebidoEmUtc?: string | null;
  mensagemConexao?: string | null;
  // Respostas antigas (cache do service worker) não trazem estes dois: sem o campo vale 0 (imagem inteira) e true.
  parteImagem?: number;
  avisarTelegram?: boolean;
  // Regras de alerta (Fase 2). Respostas antigas não trazem: sem o campo valem 3 s, 3 s, 3 s, 300 s e modo sombra desligado.
  persistenciaCapaceteSegundos?: number;
  persistenciaColeteSegundos?: number;
  persistenciaOculosSegundos?: number;
  naoRepetirSegundos?: number;
  modoSombra?: boolean;
}

// De onde vem a imagem da câmera. A API serializa enums como número.
export const FonteCamera = { Navegador: 0, Rtsp: 1 } as const;
// Qualidade da imagem da câmera IP: stream 0 = principal, 1 = secundária (mais leve, recomendada).
export const StreamCamera = { Principal: 0, Secundaria: 1 } as const;
// Parte da imagem usada pela câmera IP: a câmera de duas lentes entrega as duas vistas empilhadas numa imagem só.
export const ParteImagemCamera = { Inteira: 0, MetadeSuperior: 1, MetadeInferior: 2 } as const;
export type ParteImagemCameraValor = (typeof ParteImagemCamera)[keyof typeof ParteImagemCamera];

export interface DadosCamera {
  obraId: string;
  nome: string;
  areaSstId: string | null;
  tipo: number;
  habilitada: boolean;
  intervaloMinimoAlertasMinutos: number;
  // Origem da imagem. Fonte omitida na edição = o servidor não mexe na origem (câmera de tablet segue como está).
  fonte?: number;
  equipamentoCameraId?: string | null;
  canal?: number | null;
  stream?: number | null;
  // Ausentes = o servidor assume 0 (imagem inteira) e true. parteImagem só vale para câmera IP.
  parteImagem?: number;
  avisarTelegram?: boolean;
  // Ausentes na edição = o servidor não muda. Na criação, o servidor assume 3, 3, 3, 300 e modo sombra ligado.
  persistenciaCapaceteSegundos?: number;
  persistenciaColeteSegundos?: number;
  persistenciaOculosSegundos?: number;
  naoRepetirSegundos?: number;
  modoSombra?: boolean;
}

// Agente de câmeras: programa instalado no PC da obra que lê as câmeras pela rede local. Nunca traz o segredo.
export interface AgenteCamera {
  id: string;
  obraId: string;
  obraNome: string;
  nome: string;
  ativo: boolean;
  versao: string | null;
  ultimoContatoEmUtc: string | null;
}

// O segredo só existe nesta resposta (no banco fica o hash): a tela mostra uma única vez.
export interface RegistroAgenteCamera {
  id: string;
  segredo: string;
}

// Equipamento = a câmera física (pode ter duas lentes, cada uma é uma câmera). Nunca traz a senha, só se ela existe.
export interface EquipamentoCamera {
  id: string;
  obraId: string;
  obraNome: string;
  agenteCameraId: string;
  agenteNome: string;
  nome: string;
  host: string;
  portaRtsp: number;
  portaOnvif: number;
  enderecoMac: string | null;
  usuario: string | null;
  senhaDefinida: boolean;
  fabricante: string | null;
  modelo: string | null;
  ultimoIpDescobertoEmUtc: string | null;
  quantidadeCameras: number;
}

export interface DadosEquipamentoCamera {
  agenteCameraId: string;
  nome: string;
  host: string;
  portaRtsp: number;
  portaOnvif: number;
  enderecoMac: string | null;
  usuario: string | null;
  fabricante: string | null;
  modelo: string | null;
}

export type SituacaoTesteConexaoCamera = 'Pendente' | 'Concluido' | 'Expirado';

export interface TesteConexaoCamera {
  id: string;
  situacao: SituacaoTesteConexaoCamera;
  sucesso: boolean | null;
  motivo: string | null;
  // Motivo estável da falha (senha_recusada, camera_nao_encontrada, sem_resposta...); nulo no sucesso, no pendente e no expirado.
  codigo: string | null;
  detalhe: string | null;
  // JPEG em base64, entregue uma única vez (na primeira consulta depois da resposta do agente).
  miniaturaBase64: string | null;
  solicitadoEmUtc: string;
  concluidoEmUtc: string | null;
}

// "Ver ao vivo" (câmera IP, imagem JPEG em sequência, nada gravado). As recusas e os encerramentos são tratados
// SEMPRE pelo código estável que o servidor envia, nunca pelo texto.
export interface SessaoAoVivoCamera {
  sessaoId: string;
  situacao: 'Aguardando' | 'AoVivo';
  fps: number;
  encerraEmSegundos: number;
}

export type ResultadoIniciarAoVivo =
  | { ok: true; sessao: SessaoAoVivoCamera }
  // status 404 = câmera fora do escopo; 409/429 trazem o código (nao_e_camera_ip, camera_desabilitada, agente_revogado,
  // agente_sem_contato, agente_desatualizado, limite_sessoes).
  | { ok: false; status: number; codigo: string | null };

export type ResultadoQuadroAoVivo =
  | { tipo: 'quadro'; imagem: Blob; sequencia: number | null; capturadoEm: string | null }
  | { tipo: 'semNovo' }
  | { tipo: 'aguardando' }
  // motivo: inatividade, tempo_maximo, encerrada, agente_sem_resposta ou falha:<codigo>.
  | { tipo: 'encerrada'; motivo: string | null }
  | { tipo: 'erro'; status: number };

async function lerCampoJson(response: Response, campo: 'codigo' | 'motivo'): Promise<string | null> {
  try {
    const json = (await response.json()) as Record<string, unknown>;
    const valor = json[campo];
    return typeof valor === 'string' ? valor : null;
  } catch {
    return null;
  }
}

export type SituacaoQuadro = 'ignorado' | 'limpo' | 'ocorrencia' | 'falha';

export interface ResultadoQuadro {
  situacao: SituacaoQuadro;
  ocorrenciaId: string | null;
  alertaEnviado: boolean;
  pessoas: number;
  semCapacete: number;
  semColete: number;
  // Quem o reconhecimento facial identificou na ocorrência. Nulo = ninguém.
  trabalhadorId?: string | null;
  trabalhadorNome?: string | null;
  // true = nenhuma ocorrência nova: a irregularidade foi somada a uma ocorrência já aberta.
  repetida?: boolean;
  // Pessoas cujo capacete/colete não foi avaliado porque a parte do corpo não aparece na imagem.
  // Não entram em semCapacete/semColete e nunca geram ocorrência sozinhos. Ausentes em respostas antigas.
  capaceteNaoAvaliavel?: number;
  coleteNaoAvaliavel?: number;
  // Óculos de proteção: não conforme e não avaliável (longe, de costas). Ausentes = 0.
  semOculos?: number;
  oculosNaoAvaliavel?: number;
  // true = só a cor do capacete foge da função (aviso de padrão, sem Telegram). Ausente = false.
  avisoCorCapacete?: boolean;
}

export interface OcorrenciaEpi {
  id: string;
  cameraId: string;
  cameraNome: string;
  obraId: string;
  obraNome: string;
  capturadaEmUtc: string;
  recebidaEmUtc: string;
  pessoasNaCena: number;
  semCapacete: number;
  semColete: number;
  confianca: number;
  alertaEnviado: boolean;
  trabalhadorId: string | null;
  trabalhadorNome: string | null;
  situacao: number;
  // true = trabalhador apontado pelo reconhecimento facial, ainda sem conferência do técnico.
  identificadoPorRosto: boolean;
  // Confiança do reconhecimento facial (0 a 100), só quando identificadoPorRosto.
  confiancaIdentificacao: number | null;
  // Repetições da mesma irregularidade somadas nesta ocorrência (1 = vista uma única vez) e a última vez.
  vezesVista: number;
  ultimaVezEmUtc: string | null;
  // Campos de óculos e de cor do capacete. Ausentes em respostas antigas = 0 / false / null.
  semOculos?: number;
  // true = ocorrência só de cor (aviso de padrão, gravidade menor, sem Telegram).
  avisoCorCapacete?: boolean;
  corCapaceteVista?: number | null;
  corCapaceteEsperada?: number | null;
  // Função do trabalhador identificado (base do "esperado amarelo (Pedreiro)").
  funcaoNome?: string | null;
  // Pessoas não conferidas (cabeça ou tronco fora da imagem, longe, de costas). Ausentes = 0.
  capaceteNaoAvaliavel?: number;
  coleteNaoAvaliavel?: number;
  oculosNaoAvaliavel?: number;
  // Confirmação e modo sombra (Fase 2). Ausentes em respostas antigas: confirmada = true, sombra = false.
  confirmada?: boolean;
  sombra?: boolean;
  // Segundos em que a irregularidade ficou à vista até confirmar (ou até expirar, se não confirmou).
  segundosObservados?: number | null;
}

export interface FiltroOcorrenciasEpi {
  obraId?: string;
  cameraId?: string;
  de?: string;
  ate?: string;
  situacao?: number;
  // Só ocorrências que tenham este item: capacete, colete, oculos ou cor (cor do capacete).
  tipo?: 'capacete' | 'colete' | 'oculos' | 'cor';
  // sombra = só as registradas em modo sombra; aviso = só as de câmera com aviso; naoConfirmadas = só as que não se
  // confirmaram. Ausente = todas (o servidor esconde as não confirmadas de câmera fora do modo sombra).
  registro?: 'sombra' | 'aviso' | 'naoConfirmadas';
}

export const StatusItemChecklist = {
  Conforme: 1,
  NaoConforme: 2,
  NaoAplicavel: 3,
} as const;

export const statusItemChecklistLabel: Record<number, string> = {
  1: 'Conforme',
  2: 'Não conforme',
  3: 'Não aplicável',
};

export const StatusInspecao = {
  EmAndamento: 1,
  Concluida: 2,
  // "Finalizar" leva para cá; só a assinatura torna a inspeção Concluída.
  AguardandoAssinatura: 3,
} as const;

export const statusInspecaoLabel: Record<number, string> = {
  1: 'Em andamento',
  2: 'Concluída',
  3: 'Aguardando assinatura',
};

export interface ChecklistModelo {
  id: string;
  nome: string;
  tipoInspecao: number;
  tipoVeiculo?: number | null;
  // Só nos checklists de temas criados pelo usuário (tipoInspecao = Tema).
  temaInspecaoId?: string | null;
  versao: number;
  checklistModeloAnteriorId?: string | null;
  quantidadeItens: number;
  interCement?: boolean;
  aguardandoAprovacao?: boolean;
  aprovadoEm?: string | null;
  aprovadoPorNome?: string | null;
}

export interface ChecklistModeloItem {
  id: string;
  checklistModeloId: string;
  ordem: number;
  descricao: string;
  secao?: string | null;
  exigeFotografia: boolean;
  exigeResponsavel: boolean;
  exigePrazo: boolean;
}

export interface NovoChecklistModeloItem {
  descricao: string;
  secao?: string | null;
  exigeFotografia: boolean;
  exigeResponsavel: boolean;
  exigePrazo: boolean;
}

export interface NovoChecklistModelo {
  nome: string;
  tipoInspecao: number;
  tipoVeiculo?: number | null;
  itens: NovoChecklistModeloItem[];
}

export interface ChecklistModeloDetalhe {
  checklistModelo: ChecklistModelo;
  itens: ChecklistModeloItem[];
}

export interface Inspecao {
  numeroDocumento?: string | null;
  id: string;
  tipoInspecao: number;
  obraId: string;
  obraNome: string;
  atividadeId?: string | null;
  atividadeNome?: string | null;
  veiculoId?: string | null;
  veiculoTipo?: number | null;
  veiculoPlacaPrefixo?: string | null;
  veiculoMarcaModelo?: string | null;
  veiculoEmpresa?: string | null;
  // Só nas inspeções de itens de temas criados pelo usuário (ex.: um andaime do tema Andaime).
  itemInspecionavelId?: string | null;
  itemInspecionavelIdentificacao?: string | null;
  temaInspecaoId?: string | null;
  temaInspecaoNome?: string | null;
  checklistModeloId: string;
  checklistModeloNome: string;
  checklistModeloVersao: number;
  data: string;
  responsavelUsuarioId: string;
  responsavelUsuarioNome: string;
  // Foto do responsável na lista (25/11/2026): funcionário vinculado e se ele tem foto.
  responsavelTrabalhadorId?: string | null;
  responsavelTemFoto?: boolean;
  status: number;
  totalItens: number;
  itensRespondidos: number;
  itensNaoConformes: number;
}

export interface NovaInspecao {
  checklistModeloId: string;
  obraId: string;
  atividadeId?: string | null;
  data: string;
  responsavelUsuarioId: string;
}

export interface InspecaoItemResposta {
  versaoResposta?: string | null;
  dadosFoto?: DadosFoto | null;
  dadosFotoDepois?: DadosFoto | null;
  id: string;
  inspecaoId: string;
  checklistModeloItemId: string;
  ordem: number;
  descricao: string;
  secao?: string | null;
  exigeFotografia: boolean;
  exigeResponsavel: boolean;
  exigePrazo: boolean;
  statusItem?: number | null;
  observacao?: string | null;
  local?: string | null;
  planoDeAcao?: string | null;
  responsavelUsuarioId?: string | null;
  responsavelUsuarioNome?: string | null;
  prazo?: string | null;
  temFoto: boolean;
  temFotoDepois: boolean;
  naoConformidadeId?: string | null;
  // 2ª foto do item (máximo 2 por item, 30/10/2026).
  fotosAdicionais?: { id: string; ordem: number; dadosFoto?: DadosFoto | null }[];
}

export interface InspecaoDetalhe {
  inspecao: Inspecao;
  respostas: InspecaoItemResposta[];
}

// Alojamento em Inspeções (Tasks 2-5, 2026-09-15): módulo de alojamentos de obra, com
// moradores e inspeção "obter ou criar" atômica.
export interface AlojamentoResumo {
  id: string;
  obraId: string;
  nome: string;
  endereco: string | null;
  totalMoradores: number;
  statusUltimaInspecao: 'nunca' | 'em-dia' | 'atrasada';
  diasDesdeUltimaInspecao: number | null;
  inspecaoEmAndamento: AlojamentoInspecaoResumo | null;
  ultimaInspecaoConcluida: AlojamentoInspecaoResumo | null;
  historicoInspecoes: AlojamentoInspecaoResumo[];
}

export interface AlojamentoInspecaoResumo {
  id: string;
  data: string;
  status: number;
  totalItens: number;
  itensRespondidos: number;
  itensNaoConformes: number;
  documentoAssinatura: AlojamentoDocumentoAssinaturaResumo | null;
}

export interface AlojamentoDocumentoAssinaturaResumo {
  id: string;
  status: number;
  temPdf: boolean;
  finalizadoEm?: string | null;
}

// Veículos em Inspeções (02/10/2026): cadastro manual por obra (sem integração), checklist por tipo,
// inspeção "obter ou criar" atômica. O resumo de cada inspeção reaproveita AlojamentoInspecaoResumo.
export interface VeiculoResumo {
  id: string;
  obraId: string;
  tipo: number;
  placaPrefixo: string;
  marcaModelo: string | null;
  ano: number | null;
  cor: string | null;
  empresa: string | null;
  responsavel: string | null;
  statusUltimaInspecao: 'nunca' | 'inspecionado';
  diasDesdeUltimaInspecao: number | null;
  inspecaoEmAndamento: AlojamentoInspecaoResumo | null;
  ultimaInspecaoConcluida: AlojamentoInspecaoResumo | null;
  historicoInspecoes: AlojamentoInspecaoResumo[];
  // Inspeção periódica: a cada N dias; o responsável recebe o aviso.
  periodicidadeInspecaoDias?: number | null;
  responsavelInspecaoUsuarioId?: string | null;
  responsavelInspecaoNome?: string | null;
  proximaInspecaoEm?: string | null;
}

export interface DadosVeiculo {
  obraId: string;
  tipo: number;
  placaPrefixo: string;
  marcaModelo?: string | null;
  ano?: number | null;
  cor?: string | null;
  empresa?: string | null;
  responsavel?: string | null;
  periodicidadeInspecaoDias?: number | null;
  responsavelInspecaoUsuarioId?: string | null;
}

// Tema de inspeção criado pelo usuário (ex.: Andaime): um card ao lado de Alojamento e Veículos.
export interface TemaInspecaoResumo {
  id: string;
  nome: string;
  totalItens: number;
  itensComInspecaoEmAndamento: number;
  totalInspecoes: number;
  checklistModeloId?: string | null;
  totalItensChecklist: number;
  // Periodicidade sugerida para os itens novos do tema.
  periodicidadeDiasPadrao?: number | null;
  // Ponto de prazo no card (25/11/2026): itens vencendo em até 7 dias e itens fora do prazo.
  itensVencendo?: number;
  itensForaDoPrazo?: number;
  // O checklist que vale na obra escolhida é o da InterCement.
  modeloInterCement?: boolean;
  // Tema sem checklist aprovado: ainda não dá para inspecionar.
  aguardandoAprovacao?: boolean;
  // Os itens têm cilindro, tipo e validades de extintor.
  controlaExtintor?: boolean;
}

// Onde o item fica e, no extintor, o que a inspeção controla. Datas em AAAA-MM-DD.
export interface DadosItemInspecionavel {
  setor?: string | null;
  local?: string | null;
  numeroCilindro?: string | null;
  tipoExtintor?: string | null;
  capacidade?: string | null;
  validadeCarga?: string | null;
  validadeTesteHidrostatico?: string | null;
}

export interface ItemInspecionavelResumo {
  id: string;
  temaInspecaoId: string;
  obraId: string;
  obraNome: string;
  identificacao: string;
  descricao?: string | null;
  statusUltimaInspecao: 'nunca' | 'inspecionado';
  diasDesdeUltimaInspecao?: number | null;
  inspecaoEmAndamento?: AlojamentoInspecaoResumo | null;
  ultimaInspecaoConcluida?: AlojamentoInspecaoResumo | null;
  historicoInspecoes: AlojamentoInspecaoResumo[];
  periodicidadeInspecaoDias?: number | null;
  responsavelInspecaoUsuarioId?: string | null;
  responsavelInspecaoNome?: string | null;
  proximaInspecaoEm?: string | null;
  dados?: DadosItemInspecionavel | null;
}

export interface NovoTemaInspecaoItem {
  descricao: string;
  secao?: string | null;
}

export interface InspecaoAtual {
  inspecaoId: string;
  foiCriadaAgora: boolean;
  responsavelUsuarioId: string;
  criadaEm: string;
}

// Catálogo global de materiais de apoio (pôsteres de sinalização, instruções técnicas) — aba
// "Documentos & Procedimentos" de Gestão de SST, pedido do usuário em 2026-09-09.
export interface MaterialApoio {
  id: string;
  nome: string;
  categoria?: string | null;
  nomeArquivo: string;
  contentType: string;
  tamanhoBytes: number;
  createdAtUtc: string;
  // Ordem de Serviço (20/10/2026). Tipo: 1 Material de apoio, 2 Procedimento, 3 Instrução de trabalho,
  // 4 Política. Situação: 1 Vigente, 2 Em revisão, 3 Obsoleto.
  tipo: 1 | 2 | 3 | 4;
  codigo?: string | null;
  revisao?: string | null;
  situacao?: 1 | 2 | 3 | null;
  formaConsulta?: string | null;
  incluirEmTodasOs: boolean;
  atividades: number;
}

// Minuta da Ordem de Serviço do trabalhador (20/10/2026). Só traz conteúdo validado; o que falta vem
// em `pendencias` e bloqueia a emissão.
export interface PendenciaOs {
  tipo: string;
  titulo: string;
  porQueBloqueia: string;
  quemResolve: 'SST' | 'RH';
  destino?: 'pgr' | 'treinamentos' | 'aso' | null;
  destinoId?: string | null;
  // Pendências agrupadas por tipo (17/11/2026): atividades afetadas, para abrir direto ou resolver em lote.
  atividadeIds?: string[] | null;
}

export interface ProcedimentosAtividade {
  atividadeId: string;
  atividadeNome: string;
  documentoIds: string[];
}

// origem: 1 = medida de prevenção por fase, 2 = item da OS (interromper / não executar sem / autorização).
export interface SugestaoPendenteOs {
  id: string;
  origem: 1 | 2;
  atividadeId: string;
  atividadeNome: string;
  perigo?: string | null;
  categoria: string;
  texto: string;
  requisito?: string | null;
}

export interface RiscoOs {
  id: string;
  perigo: string;
  nivel: number;
  consequencia?: string | null;
  antes: string[];
  durante: string[];
  apos: string[];
}

export interface AtividadeOs {
  id: string;
  nome: string;
  condicoes?: string | null;
  ferramentas: string[];
  epcs: string[];
  procedimentos: string[];
  riscos: RiscoOs[];
  interromperQuando: string[];
  restricoes: { texto: string; requisito?: string | null }[];
  autorizacoes: string[];
}

// OS emitida (03/11/2026): o funcionário assina primeiro (digital/facial), depois o técnico de segurança.
export type SituacaoOrdemServico = 'AguardandoFuncionario' | 'AguardandoTecnico' | 'Valida';

export interface AssinaturaOs {
  nome: string;
  funcao?: string | null;
  assinadoEm: string;
  metodo: number;
}

export interface OrdemServicoEmitida {
  id: string;
  numero: string;
  revisao: number;
  emitidaEm: string;
  obraId: string;
  documentoAssinaturaId?: string | null;
  situacao: SituacaoOrdemServico;
  vigente: boolean;
  funcionario?: AssinaturaOs | null;
  tecnico?: AssinaturaOs | null;
}

export interface MinutaOrdemServico {
  trabalhadorId: string;
  podeEmitir: boolean;
  obra: { id: string; nome: string; cliente?: string | null; cnpj?: string | null; endereco?: string | null; cep?: string | null; cnae?: string | null; grauRisco?: number | null };
  trabalhador: { nome: string; matricula?: string | null; cpf?: string | null; cpfMascarado: string; funcao: string; cbo?: string | null; dataAdmissao: string };
  pgr?: { id: string; nome: string; dataElaboracao: string; revisao?: number | null } | null;
  ghes: { numero: number; descricaoAtividades?: string | null }[];
  atividades: AtividadeOs[];
  epis: { nome: string; ca?: string | null }[];
  treinamentos: { curso: string; norma?: string | null; validade?: string | null; situacao: 'Valido' | 'Vencido' | 'NaoRealizado' }[];
  aso?: { resultado: number; validade?: string | null; valido: boolean } | null;
  politicas: { titulo: string; codigo?: string | null; revisao?: string | null; formaConsulta?: string | null }[];
  pendencias: PendenciaOs[];
  // false = prévia (função sem confirmação do engenheiro ou decisão parcial). Ausente em servidor antigo.
  atividadesDaFuncaoConfirmadas?: boolean;
  tecnicoResponsavel?: { nome: string; funcao?: string | null; registro?: string | null } | null;
}

// Gerador de PGR pela EAP (21/10/2026). Status: 1 Rascunho, 2 Aguardando aprovação, 3 Aprovado, 4 Devolvido.
// manual: incluído à mão no passo 2 (29/10/2026). ADM e ADM.1 são o Administrativo, padrão em toda obra.
export interface ItemEapGerado { codigo: string; nome: string; nivel: number; periodo?: string | null; usar: boolean; conferir: boolean; manual?: boolean; herdado?: boolean; detalhe?: string | null; funcoesPrevistas?: string[] | null }
// Conferência de escopo (22/12/2026): o que a EAP não trouxe, vindo das perguntas padrão ou do documento enviado.
export interface LacunaEscopo {
  id: string; origem: 'Padrao' | 'Documento'; tipo: string; nome: string; motivo?: string | null; documento?: string | null;
  trecho?: string | null; trechoConfirmado: boolean; funcoes: string[]; decisao: 'Pendente' | 'Incluida' | 'NaoSeAplica'; codigoItem?: string | null;
}
export interface ForaDoEscopo { nome: string; documento?: string | null; trecho?: string | null; trechoConfirmado: boolean }
export type CategoriaMedida = 'Eliminação' | 'EPC' | 'Administrativa' | 'EPI';
export interface MedidaGerada {
  fase: 1 | 2 | 3; texto: string; categoria?: CategoriaMedida | null; decisao: 'Pendente' | 'Aceita' | 'Descartada';
  // EPI do catálogo (só na categoria EPI): leva o CA ao documento.
  catalogoEpiId?: string | null;
}
export interface MedicaoExposicao {
  data?: string | null; valor?: number | null; unidade?: string | null; limiteTolerancia?: string | null; nivelAcao?: string | null;
  empresa?: string | null; tecnica?: string | null; equipamento?: string | null;
}
export interface ExposicaoRisco { criterio: 'Qualitativo' | 'Quantitativo'; perfil?: string | null; medicoes: MedicaoExposicao[] }
export interface RiscoGerado {
  id: string; tipo: string; perigo: string; danos?: string | null; probabilidade: number; severidade: number;
  base: string[]; medidas: MedidaGerada[]; revisado: boolean; excluido: boolean;
  // Risco acrescentado à mão pelo técnico (botão "Adicionar risco"); "Gerar de novo" nunca o descarta.
  incluidoPeloTecnico?: boolean;
  exposicao: ExposicaoRisco;
}
export interface AtividadeGerada { codigoEap: string; nome: string; riscosGerados: boolean; riscos: RiscoGerado[]; herdada?: boolean }
// CBO da tabela oficial (29/10/2026): cbo com 6 dígitos quando válido; cbo preenchido com cboTitulo nulo = fora da tabela.
export interface FuncaoGerada {
  funcaoId?: string | null; nome: string; descricao?: string | null; sugeridaPelaIa: boolean;
  cbo?: string | null; cboTitulo?: string | null; cboSugeridoPelaIa?: boolean;
}
export interface ResultadoBuscaCbo { codigo: string; codigoFormatado: string; titulo: string; sinonimo?: string | null }
export interface GheGerado {
  numero: number; nome: string; ambiente?: string | null; jornada?: string | null; funcoes: FuncaoGerada[]; atividades: AtividadeGerada[];
  // Chave das funções e atividades do GHE quando o técnico respondeu "Não se aplica" ao aviso de trabalho em altura.
  alturaNaoSeAplicaChave?: string | null;
}
export interface AcaoPlanoGerada {
  descricao: string; responsavelUsuarioId?: string | null; responsavelNome?: string | null; inicio?: string | null; prazo?: string | null;
  // Acompanhamento e aferição (NR-01, item 1.5.5.2). acompanhamentoSugeridoPelaIa fica verdadeiro até alguém conferir.
  formaAcompanhamento?: string | null; periodicidadeAcompanhamento?: string | null; criterioAfericao?: string | null; acompanhamentoSugeridoPelaIa?: boolean;
  // Texto com que a ação nasceu das medidas dos riscos (só as geradas). O servidor a usa ao remover um GHE; a tela só preserva.
  descricaoGerada?: string | null;
}
export interface ContatoEmergencia {
  chave?: 'hospital' | 'samu' | 'bombeiros' | 'pm' | 'seguranca' | null;
  local: string; endereco?: string | null; telefone?: string | null;
  distanciaKm?: number | null; tempoMinutos?: number | null; rota?: string | null; recomendado: boolean;
}
// Uma das duas assinaturas do PGR (técnico de segurança da obra e engenheiro). aMao = assina fora do sistema.
export interface AssinanteGeracaoPgr {
  usuarioId?: string | null; nome?: string | null; registro?: string | null; aMao: boolean;
}
export interface AssinanteDisponivel { usuarioId: string; nome: string; vinculado: boolean; registro?: string | null }
export interface AssinantesGeracaoPgr { tecnicos: AssinanteDisponivel[]; engenheiros: AssinanteDisponivel[] }
// Dados da obra que o PGR exige e o sistema não tem em outro lugar: o técnico preenche uma vez.
export interface DadosComplementaresPgr {
  tecnico?: AssinanteGeracaoPgr | null; engenheiro?: AssinanteGeracaoPgr | null;
  cnae?: string | null; grauRisco?: number | null; cep?: string | null;
  responsavelTecnicoRegistro?: string | null; responsavelImplantacaoNome?: string | null; responsavelImplantacaoCargo?: string | null;
  contatosEmergencia: ContatoEmergencia[]; cenariosEmergencia: string[];
  rotasCalculadasEmUtc?: string | null; rotasFonte?: string | null;
}
export interface OpcaoEmergencia {
  id: string; chave: 'hospital' | 'bombeiros' | 'pm'; nome: string; endereco?: string | null; telefone?: string | null;
  atendeUrgencia: boolean; distanciaKm: number; tempoMinutos: number; rota: string; recomendado: boolean;
  justificativa?: string | null; linkMapa: string;
}
export interface SugestaoEmergencia {
  fonte: string; calculadoEmUtc: string; enderecoEncontrado?: string | null; localizacaoAproximada: boolean; usouIa: boolean;
  opcoes: OpcaoEmergencia[]; cenariosSugeridos: string[]; avisos: string[];
}
export interface EstruturaGeracaoPgr {
  lacunas?: LacunaEscopo[]; foraDoEscopo?: ForaDoEscopo[]; documentosConferidos?: string[];
  itens: ItemEapGerado[]; ghes: GheGerado[]; dataTermino?: string | null; acoesPlano: AcaoPlanoGerada[];
  complementares: DadosComplementaresPgr;
  // Formato antigo (uma ação por linha); o servidor já converte para acoesPlano ao ler.
  planoAcao: string[];
  // Revisão do PGR (07/11/2026): nula = geração do zero.
  revisao?: {
    tipo: 'Mudanca' | 'Periodica';
    geracaoAnteriorId: string;
    observacao?: string | null;
    reavaliacaoConfirmada: boolean;
    reavaliadoPorNome?: string | null;
    reavaliadoEmUtc?: string | null;
  } | null;
}

export interface NovaRevisaoPgr {
  obraId: string;
  tipo: 'Mudanca' | 'Periodica';
  dataElaboracao: string;
  dataProximaRevisao?: string | null;
  dataTermino?: string | null;
  observacao?: string | null;
  reavaliacaoConfirmada: boolean;
}
// Resumo por função do PGR (23/11/2026): riscos, EPIs e treinamentos de cada função, juntando os GHEs dela.
export interface RiscoDaFuncaoPgr {
  perigo: string; tipo: string; probabilidade: number; severidade: number; nivel: number | null;
  medidas: number; ghesSemMedida: number[]; incluidoPeloTecnico: boolean;
}
export interface ResumoFuncaoPgr {
  nome: string; cbo: string | null; cboTitulo: string | null;
  ghes: { numero: number; nome: string }[];
  riscos: RiscoDaFuncaoPgr[];
  epis: { nome: string; especificacao: string; perigos: string[] }[];
  treinamentos: { norma: string; descricao: string; motivos: string[] }[];
  temQuedaDeAltura: boolean;
  riscosSemMedida: number;
}
export interface ResumoPorFuncaoGeracaoPgr { geracaoId: string; totalGhes: number; funcoes: ResumoFuncaoPgr[] }

export interface GeracaoPgrEap {
  id: string; obraId: string; obraNome: string; nome: string; dataElaboracao: string; dataProximaRevisao?: string | null;
  elaboradoPorNome?: string | null; nomeArquivoEap: string; status: 1 | 2 | 3 | 4; passo: number; motivoDevolucao?: string | null;
  aprovadoPorNome?: string | null; aprovadoEmUtc?: string | null; pgrId?: string | null; estrutura: EstruturaGeracaoPgr;
  funcoesPrevistasSemGhe?: string[];
  pendenciasAprovacao: string[]; faltandoCadastroObra?: string[]; funcoesCadastradas: { id: string; nome: string }[]; maxProbabilidade: number; maxSeveridade: number;
  // Células da matriz vigente: nível (NivelRisco, 1 a 5) de cada combinação de probabilidade e severidade.
  matriz?: { probabilidade: number; severidade: number; nivel: number }[];
}
// Cursos obrigatórios por função de cada GHE (cronograma de treinamentos do PGR aprovado, NR-01 item 1.7).
export interface LinhaTreinamentoPgr {
  gheNumero: number; funcao: string; curso: string; norma?: string | null; cargaHorariaMinima: number; validadeEmMeses: number;
  motivo?: string | null; aprovado: boolean;
}
export interface CronogramaTreinamentosGeracao { ghes: { numero: number; nome: string }[]; linhas: LinhaTreinamentoPgr[] }
export interface ResumoGeracaoPgrEap { id: string; nome: string; obraNome: string; status: 1 | 2 | 3 | 4; passo: number; criadoEmUtc: string; pgrId?: string | null; aprovadoPorNome?: string | null }

export interface DadosDocumentoSst {
  tipo: 1 | 2 | 3 | 4;
  codigo?: string | null;
  revisao?: string | null;
  situacao?: 1 | 2 | 3 | null;
  formaConsulta?: string | null;
  incluirEmTodasOs: boolean;
}

// Tipo do item: 1 Interromper quando, 2 Não executar sem, 3 Autorização.
export interface ItemAtividadeOs {
  id: string;
  tipo: 1 | 2 | 3;
  texto: string;
  requisito?: string | null;
  origem: 1 | 2 | 3;
  status: 1 | 2 | 3;
  validadoPorNome?: string | null;
  validadoEmUtc?: string | null;
}

export interface DetalhesOsAtividade {
  atividadeId: string;
  atividadeNome: string;
  condicoes?: string | null;
  condicoesDoPgr: boolean;
  ferramentas: string[];
  epcs: { id: string; nome: string }[];
  documentos: { id: string; tipo: number; codigo?: string | null; titulo: string; revisao?: string | null; situacao?: number | null }[];
  treinamentos: { curso: string; norma?: string | null; funcao: string }[];
  itens: ItemAtividadeOs[];
}

export const StatusDds = {
  EmAndamento: 1,
  Concluido: 2,
} as const;

export const statusDdsLabel: Record<number, string> = {
  1: 'Em andamento',
  2: 'Concluído',
};

// Reformulação 31/08 — DDS passou a ser um registro DIÁRIO dentro de uma DdsSemanal (ver abaixo).

export interface DdsTemaAtividade {
  atividadeId: string;
  atividadeNome: string;
  perigoNome?: string | null;
  perigoDescricao?: string | null;
  consequencia?: string | null;
  controlesExistentes?: string | null;
  controlesAdicionais?: string | null;
}

export interface Dds {
  id: string;
  obraId: string;
  obraNome: string;
  ddsSemanalId?: string | null;
  data: string;
  responsavelUsuarioId: string;
  responsavelUsuarioNome: string;
  catalogoTemaDdsId?: string | null;
  temaLivreNome?: string | null;
  temaLivreDescricao?: string | null;
  status: number;
  temasAtividades: DdsTemaAtividade[];
  atividadesNomes: string[];
  totalItensChecklist: number;
  itensVerificados: number;
  totalParticipantes: number;
  totalFotosEvidencia: number;
  semExpediente: boolean;
  motivoSemExpediente?: string | null;
}

export interface NovaDds {
  ddsSemanalId: string;
  atividadesIds: string[];
  data: string;
  catalogoTemaDdsId?: string | null;
}

export interface DdsItemChecklist {
  id: string;
  ddsId: string;
  riscoId?: string | null;
  descricao: string;
  verificado: boolean;
}

export const TipoFotoParticipante = {
  Pessoa: 1,
  DocumentoAssinado: 2,
  Biometria: 3,
  Facial: 4,
} as const;

export const tipoFotoParticipanteLabel: Record<number, string> = {
  1: 'Foto da pessoa',
  2: 'Documento assinado',
  3: 'Biometria Validada',
  4: 'Reconhecimento facial',
};

export interface DdsParticipante {
  id: string;
  trabalhadorId: string;
  trabalhadorNome: string;
  fotoTipo: number;
  scoreConfianca?: number | null;
  // Assinatura do DDS (04/09) — a mesma digital da presença já vale como assinatura eletrônica,
  // sem precisar ler de novo na tela "Assinar DDS".
  assinadoEm?: string | null;
}

export interface DdsFotoEvidencia {
  dadosFoto?: DadosFoto | null;
  id: string;
  ordem: number;
}

export interface DdsDetalhe {
  dds: Dds;
  itensChecklist: DdsItemChecklist[];
  participantes: DdsParticipante[];
  funcionariosSelecionados: DdsFuncionario[];
  fotosEvidencia: DdsFotoEvidencia[];
  // 06/11: técnico responsável assina na mesma fila (null = sem cadastro de funcionário).
  responsavelTrabalhadorId?: string | null;
  responsavelAssinadoEm?: string | null;
  responsavelMetodoAssinatura?: number | null;
}

export interface DdsFuncionario {
  trabalhadorId: string;
  nome: string;
  matricula: string | null;
}

// DDS Semanal (31/08) — contêiner que agrupa os 5 registros diários (Seg-Sex) de uma semana, seguindo
// o modelo em papel "Registro Semanal de DDS - Empregados Próprios/Terceirizados". O DDS de cada dia
// continua sendo feito e assinado todo dia (ver Dds acima); só é "realmente finalizado" aqui.
export const TipoDdsSemanal = {
  Proprios: 1,
  Terceirizados: 2,
  ProprioseTerceirizados: 3,
} as const;

export const tipoDdsSemanalLabel: Record<number, string> = {
  1: 'Empregados Próprios',
  2: 'Empregados Terceirizados',
  3: 'Empregados Próprios e Terceirizados',
};

// Espelha TipoDdsSemanalExtensions.IncluiTerceirizados do backend.
export function tipoDdsSemanalIncluiTerceirizados(tipo: number): boolean {
  return tipo === TipoDdsSemanal.Terceirizados || tipo === TipoDdsSemanal.ProprioseTerceirizados;
}

export const StatusDdsSemanal = {
  EmAndamento: 1,
  Concluida: 2,
} as const;

export const statusDdsSemanalLabel: Record<number, string> = {
  1: 'Em andamento',
  2: 'Concluída',
};

export interface DdsSemanal {
  id: string;
  obraId: string;
  obraNome: string;
  tipo: number;
  empresaTerceirizada?: string | null;
  numeroDocumento?: string | null;
  localFrenteServico?: string | null;
  responsavelUsuarioId: string;
  responsavelUsuarioNome: string;
  dataInicioSemana: string;
  dataFimSemana: string;
  status: number;
  responsavelObraSstNome?: string | null;
  responsavelEmpresaTerceirizadaNome?: string | null;
  responsavelEmpresaTerceirizadaFuncao?: string | null;
  encerradaEm?: string | null;
  totalDiasRegistrados: number;
  totalDiasConcluidos: number;
  // Lista de semanas (25/11/2026): dias com registro e se foram concluídos; foto do responsável.
  diasResumo?: { data: string; concluido: boolean }[];
  responsavelTrabalhadorId?: string | null;
  responsavelTemFoto?: boolean;
}

export interface NovaDdsSemanal {
  obraId: string;
  tipo: number;
  empresaTerceirizada?: string | null;
  localFrenteServico?: string | null;
  dataInicioSemana: string;
}

export interface DdsSemanalDia {
  diaSemana: number;
  data: string;
  ddsId?: string | null;
  atividadesNomes: string[];
  temaLivreNome?: string | null;
  status?: number | null;
  totalFotosEvidencia: number;
  totalParticipantes: number;
  semExpediente: boolean;
  motivoSemExpediente?: string | null;
  // Paralisação da obra (20/12): dia paralisado não conta como falta de DDS. Opcional (cache offline).
  obraParalisada?: boolean;
  motivoParalisacao?: string | null;
}

// Quem assinou um dos dois campos do documento semanal e quando (null = ainda não assinado).
export interface DdsSemanalAssinatura {
  nome: string;
  assinadoEm: string;
}

export interface DdsSemanalDetalhe {
  semanal: DdsSemanal;
  dias: DdsSemanalDia[];
  assinaturaResponsavelDds?: DdsSemanalAssinatura | null;
  assinaturaResponsavelObraSst?: DdsSemanalAssinatura | null;
}

export interface CatalogoTemaDds {
  id: string;
  nome: string;
  descricao?: string | null;
}

export interface TemaCronogramaDds {
  catalogoTemaDdsId: string;
  nome: string;
  descricao?: string | null;
}
export interface DiaCronogramaDds {
  data: string;
  temas: TemaCronogramaDds[];
}
export interface CronogramaMensalDds {
  id: string | null;
  obraId: string;
  ano: number;
  mes: number;
  versao: number;
  numeroDocumento: string | null;
  dias: DiaCronogramaDds[];
  revisoes: { id: string; numero: number; versaoOrigem: number; emitidoEmUtc: string }[];
}

// Motor de Assinatura Eletrônica (docs/Motor-Assinatura-Eletronica.md §3/§5, etapa 6) — genérico,
// identificado por EntidadeTipo/EntidadeId (ex.: "Dds" + ddsId). Primeiro consumidor: AssinarDdsPage.
// PIN/crachá-QR e WebAuthn/FIDO2 foram removidos do sistema em 31/08 (decisão do usuário: único
// método de assinatura é a digital via leitor Futronic FS80H) — como o sistema ainda está em fase de
// testes (sem nenhuma assinatura real registrada por esses métodos), os valores 2/3/4 do enum
// também foram removidos, não só deixados de fora da UI.
export const MetodoAutenticacaoAssinatura = {
  Biometria: 1,
  SessaoLogada: 5,
  // Faltava aqui (só existia no enum do backend, Enums.cs) — sem isso, qualquer tela que precisasse
  // distinguir "assinatura do receptor" por valor de enum (em vez de só listar o histórico) tratava
  // uma assinatura por reconhecimento facial como se não tivesse assinado (achado ao implementar
  // AssinaturaEntregaEpiLoteDialog.tsx, 21/09).
  ReconhecimentoFacial: 6,
} as const;

export const metodoAutenticacaoAssinaturaLabel: Record<number, string> = {
  1: 'Digital (Futronic FS80H)',
  5: 'Sessão logada',
  6: 'Reconhecimento facial',
};

export const StatusDocumentoAssinatura = {
  EmAndamento: 1,
  Finalizado: 2,
  Cancelado: 3,
} as const;

export const statusDocumentoAssinaturaLabel: Record<number, string> = {
  1: 'Em andamento',
  2: 'Finalizado',
  3: 'Cancelado',
};

export interface DocumentoSignatario {
  trabalhadorId: string;
  trabalhadorNome: string;
  metodoAutenticacao: number;
  assinadoEm: string;
  // 9 = responsável de segurança por facial (fim do login, 10/12/2026).
  papel?: number | null;
}

// Assinatura do técnico/engenheiro no lugar do antigo login: sessão logada (antigas) ou papel 9 (facial).
export function ehAssinaturaDoResponsavel(s: { metodoAutenticacao: number; papel?: number | null }): boolean {
  return s.metodoAutenticacao === 5 || s.papel === 9;
}

// Termo de Recebimento e Compromisso de Uso do EPI (03/10): um por funcionário. Digital = assinou
// no Motor (digital/facial); Manual = já assinou em papel e alguém registrou isso no sistema.
export const SituacaoTermoCompromissoEpi = { Pendente: 0, Digital: 1, Manual: 2 } as const;

export interface TermoCompromissoEpi {
  situacao: number;
  // Digital: instante da assinatura (UTC). Manual: dia que consta no papel.
  dataAssinatura?: string | null;
  metodo?: number | null;
  registradoPorNome?: string | null;
  registradoEm?: string | null;
  observacao?: string | null;
  temArquivo: boolean;
  arquivoNome?: string | null;
}

export interface AssinanteResumo {
  nome: string;
  assinadoEm: string;
}

export interface SituacaoAssinaturaEntregaEpi {
  entregaId: string;
  tecnico: AssinanteResumo | null;
  funcionario: AssinanteResumo | null;
}

export type TipoRegistroTravavel = 'EntregaEpi' | 'EntregaUniforme' | 'Inspecao' | 'Apr' | 'PermissaoTrabalho' | 'Treinamento' | 'Dds';

export interface DocumentoAssinatura {
  id: string;
  entidadeTipo: string;
  entidadeId: string;
  status: number;
  signatarios: DocumentoSignatario[];
}

// Página pública de validação (/#/validar/{token}, etapa 11) — deliberadamente sem id/entidadeId
// (ver DocumentoPublicoDto no backend: "nunca expor Id/EntidadeId/dado pessoal na página pública").
export interface DocumentoPublicoSignatario {
  trabalhadorNome: string;
  trabalhadorCpfMascarado?: string | null;
  trabalhadorFuncaoNome?: string | null;
  metodoAutenticacao: number;
  assinadoEm: string;
  // Origem de rede da assinatura, já mascarada pelo backend (IpMascarador) — a página é anônima,
  // então o endereço completo nunca sai daqui.
  origemRede?: string | null;
}

export interface DocumentoPublico {
  entidadeTipo: string;
  emitidoEm: string;
  conteudoHash: string;
  assinado: boolean;
  signatarios: DocumentoPublicoSignatario[];
  // Rótulo institucional do tipo, resolvido no backend (TipoDocumentoAssinatura) — nome técnico da
  // entidade nunca aparece para quem escaneia o QR.
  entidadeTipoRotulo: string;
  // Documento que agrega N registros individuais (Ficha de EPI, Ata de Sessão, DDS Semanal): não
  // recebe assinatura própria, e `signatarios` vem dos registros agregados.
  consolidado: boolean;
  origemAssinaturas?: string | null;
  // SHA-256 do PDF exato que foi emitido — é o que prova que o conteúdo não mudou. `conteudoHash`
  // acima cobre apenas a lista de signatários.
  hashPdf?: string | null;
  arquivoAtualizadoEm?: string | null;
}

// Painel administrativo (etapa 12) — ao contrário de DocumentoPublico, aqui o consumidor já está
// autenticado/autorizado (assinatura:ver), então id/entidadeId aparecem: os botões de ação precisam
// deles (baixar PDF, copiar link público).
export interface DocumentoAssinaturaResumo {
  id: string;
  entidadeTipo: string;
  entidadeTipoRotulo: string;
  entidadeId: string;
  status: number;
  criadoEm: string;
  finalizadoEm?: string | null;
  quantidadeSignatarios: number;
  temPdf: boolean;
  tokenValidacaoPublica?: string | null;
}

// Motor Central de Alertas + Cadastro de Ativos (requisito do usuário, 2026-08-25): entidade única
// AtivoSst com campo discriminador TipoAtivo — a validade aqui é um campo fixo (DataValidade), não
// calculada a partir de um histórico de registros.
export const TipoAtivo = {
  Extintor: 1,
  Equipamento: 2,
} as const;

export const tipoAtivoLabel: Record<number, string> = {
  1: 'Extintor',
  2: 'Equipamento',
};

export interface AtivoSst {
  id: string;
  obraId: string;
  obraNome: string;
  tipoAtivo: number;
  identificacao: string;
  descricao: string;
  localizacao?: string | null;
  dataValidade: string;
  observacoes?: string | null;
}

export type NovoAtivoSst = Omit<AtivoSst, 'id' | 'obraNome'>;

export interface TrilhaAuditoria {
  id: string;
  timestamp: string;
  usuarioId?: string | null;
  usuarioNome?: string | null;
  acao: string;
  entidadeTipo: string;
  entidadeId: string;
  dadosAntesJson?: string | null;
  dadosDepoisJson?: string | null;
}

export const OrigemNaoConformidade = {
  Inspecao: 1,
  Auditoria: 2,
  Denuncia: 3,
  ObservacaoDireta: 4,
  Outro: 5,
} as const;

export const origemNaoConformidadeLabel: Record<number, string> = {
  1: 'Inspeção',
  2: 'Auditoria',
  3: 'Denúncia',
  4: 'Observação direta',
  5: 'Outro',
};

export const StatusNaoConformidade = {
  Aberta: 1,
  EmAndamento: 2,
  AguardandoValidacao: 3,
  Encerrada: 4,
  Enviada: 5,
  EmAnalise: 6,
  Devolvida: 7,
} as const;

export const statusNaoConformidadeLabel: Record<number, string> = {
  1: 'Aberta',
  2: 'Em andamento',
  3: 'Aguardando validação',
  4: 'Encerrada',
  5: 'Enviada',
  6: 'Em análise',
  7: 'Devolvida',
};

export const PrioridadeAcao = {
  Critica: 1,
  Alta: 2,
  Media: 3,
  Baixa: 4,
} as const;

export const prioridadeAcaoLabel: Record<number, string> = {
  1: 'Crítica',
  2: 'Alta',
  3: 'Média',
  4: 'Baixa',
};

export const TipoAcaoPlano = {
  Corretiva: 1,
  Preventiva: 2,
  Melhoria: 3,
  // Recompor o que um terceiro danificou (ex.: barreira derrubada): não é corretiva, não houve falha da obra.
  Restabelecimento: 4,
} as const;

export const tipoAcaoPlanoLabel: Record<number, string> = {
  1: 'Corretiva',
  2: 'Preventiva',
  3: 'Melhoria',
  4: 'Restabelecimento',
};

// Reaproveita o mesmo enum de StatusControleRisco (Pendente/EmAndamento/Concluido/Vencido) do
// módulo de Riscos — decisão própria, ver disclosure em AcaoPlano.cs.
export const StatusAcaoPlano = {
  Pendente: 1,
  EmAndamento: 2,
  Concluido: 3,
  Vencido: 4,
} as const;

export const statusAcaoPlanoLabel: Record<number, string> = {
  1: 'Pendente',
  2: 'Em andamento',
  3: 'Concluído',
  4: 'Vencido',
};

export interface NaoConformidade {
  id: string;
  origemDeteccao: number;
  requisitoRelacionado?: string | null;
  descricao: string;
  local?: string | null;
  obraId?: string | null;
  obraNome?: string | null;
  atividadeId?: string | null;
  atividadeNome?: string | null;
  riscoId?: string | null;
  responsavelUsuarioId?: string | null;
  responsavelUsuarioNome?: string | null;
  prazo?: string | null;
  status: number;
  dataConclusao?: string | null;
  observacoesEncerramento?: string | null;
  motivoDevolucao?: string | null;
  inspecaoItemRespostaId?: string | null;
}

export interface NovaNaoConformidade {
  origemDeteccao: number;
  obraId?: string | null;
  requisitoRelacionado?: string | null;
  descricao: string;
  local?: string | null;
  atividadeId?: string | null;
  riscoId?: string | null;
  responsavelUsuarioId?: string | null;
  prazo?: string | null;
}

export type AtualizarNaoConformidadePayload = NovaNaoConformidade;

export interface AcaoPlano {
  id: string;
  origemTipo: string;
  origemId: string;
  tipo: number;
  descricao: string;
  // De onde veio a ação sugerida pela IA (PGR, requisito legal, método ou "sem base, validar").
  fundamentacao?: string | null;
  responsavelUsuarioId?: string | null;
  responsavelUsuarioNome?: string | null;
  prioridade: number;
  prazo?: string | null;
  status: number;
  dataConclusao?: string | null;
  dataValidacao?: string | null;
  validadoPorUsuarioId?: string | null;
  validadoPorUsuarioNome?: string | null;
  // Conclusão manual: quem concluiu (pelo login) e o que foi feito.
  concluidoPorUsuarioNome?: string | null;
  descricaoConclusao?: string | null;
  // Só no detalhe da ocorrência: ação que o sistema conclui sozinho e como.
  tipoResolucaoAutomatica?: 'Dds' | 'Reuniao' | 'Treinamento' | 'Inspecao' | 'EntregaEpi' | null;
  resolucaoAutomatica?: string | null;
  // Vínculo que conclui sozinho (treinamento/inspeção/EPI), o andamento e o rótulo de espera.
  tipoResolucao?: number | null;
  resolucaoCursoTreinamentoId?: string | null;
  resolucaoTipoInspecao?: number | null;
  resolucaoTemaInspecaoId?: string | null;
  resolucaoCatalogoEpiId?: string | null;
  progressoResolucao?: string | null;
  rotuloAguardando?: string | null;
  // Documento que prova a conclusão (08/12/2026): botão Abrir na linha e anexo no PDF.
  evidenciaInspecaoId?: string | null;
  evidenciaDdsId?: string | null;
  evidenciaResumo?: string | null;
}

// Como uma ação do plano se conclui (nulo = manual). Dds (08/12/2026): só conclui vinculando o DDS.
export const TipoResolucaoAcaoPlano = { Treinamento: 1, Inspecao: 2, EntregaEpi: 3, Dds: 4 } as const;

// Inspeção ou DDS da obra que pode (ou ainda não pode) ser vinculado como evidência de uma ação.
export interface EvidenciaDisponivel {
  id: string;
  tipo: 'Inspecao' | 'Dds';
  resumo: string;
  data: string;
  selecionavel: boolean;
  motivo?: string | null;
}

export interface NaoConformidadeDetalhe {
  naoConformidade: NaoConformidade;
  acoesPlano: AcaoPlano[];
}

export interface NovaAcaoPlano {
  origemTipo: string;
  origemId: string;
  tipo: number;
  descricao: string;
  responsavelUsuarioId?: string | null;
  prioridade: number;
  prazo?: string | null;
  // "Como se resolve": obrigatório nas ações de ocorrência (não existe mais conclusão manual).
  tipoResolucao?: number | null;
  resolucaoCursoTreinamentoId?: string | null;
  resolucaoTipoInspecao?: number | null;
  resolucaoTemaInspecaoId?: string | null;
  resolucaoCatalogoEpiId?: string | null;
}

export interface AtualizarAcaoPlanoPayload {
  tipo: number;
  descricao: string;
  responsavelUsuarioId?: string | null;
  prioridade: number;
  prazo?: string | null;
  status: number;
  dataConclusao?: string | null;
}

// Seção 27 da Base de Conhecimento — vocabulário literal de tipo de ocorrência.
export const TipoOcorrencia = {
  Acidente: 1,
  Incidente: 2,
  QuaseAcidente: 3,
  CondicaoInsegura: 4,
  AtoInseguro: 5,
  DoencaOcupacional: 6,
  // Vítima que não é funcionária (terceiro, visitante, transeunte). Só existe na criação: não entra no
  // CAT nem nos indicadores de frequência/gravidade da NBR 14280.
  PessoaExterna: 7,
  // Relatório de Registro de Ocorrência (08/12/2026): fato fora da obra, nas proximidades, com pessoa sem
  // vínculo e sem responsabilidade da obra. Aba própria; a API só devolve com tipo=8, então nenhum
  // painel, contador de dias sem acidente ou indicador conta esse registro.
  RegistroOcorrencia: 8,
} as const;

export const tipoOcorrenciaLabel: Record<number, string> = {
  1: 'Acidente',
  2: 'Incidente',
  3: 'Quase acidente',
  4: 'Condição insegura',
  5: 'Ato inseguro',
  6: 'Doença ocupacional',
  7: 'Ocorrência com pessoa externa',
  8: 'Registro de ocorrência',
};

// Vínculo da pessoa externa com a obra, resultado para ela e papel do funcionário na ocorrência.
export const VinculoPessoaExterna = { Terceiro: 1, Visitante: 2, Transeunte: 3, Outro: 4 } as const;
export const vinculoPessoaExternaLabel: Record<number, string> = {
  1: 'Terceiro / prestador',
  2: 'Visitante',
  3: 'Transeunte / público externo',
  4: 'Outro',
};
export const ResultadoPessoaExterna = { SemLesao: 1, Lesao: 2, Obito: 3 } as const;
export const resultadoPessoaExternaLabel: Record<number, string> = { 1: 'Sem lesão', 2: 'Lesão', 3: 'Óbito' };
export const PapelEnvolvido = { Envolvido: 1, Testemunha: 2 } as const;

export const MAXIMO_PESSOAS_EXTERNAS = 20;

// Seção 28 da Base de Conhecimento — vocabulário literal de metodologias de investigação.
export const MetodologiaInvestigacao = {
  AnaliseCausaRaiz: 1,
  CincoPorques: 2,
  ArvoreDeCausas: 3,
  FatoresContribuintes: 4,
  FalhasDeBarreira: 5,
} as const;

export const metodologiaInvestigacaoLabel: Record<number, string> = {
  1: 'Análise de causa raiz',
  2: '5 Porquês',
  3: 'Árvore de causas',
  4: 'Fatores contribuintes',
  5: 'Falhas de barreira',
};

// Documento não lista vocabulário literal para o status da investigação — proposta própria
// (mesma decisão do backend, ver Domain/Enums/Enums.cs StatusAcidente).
export const StatusAcidente = {
  Registrado: 1,
  EmInvestigacao: 2,
  Concluido: 3,
  // Investigação pausada à espera do laudo oficial (ex.: óbito). Volta para "Em investigação" ao retomar.
  AguardandoLaudo: 4,
} as const;

export const statusAcidenteLabel: Record<number, string> = {
  1: 'Registrado',
  2: 'Em investigação',
  3: 'Concluído',
  4: 'Aguardando laudo',
};

// Classificação de gravidade do acidente, usada para calcular Dias Debitados na Taxa de
// Gravidade (NBR 14280). Vocabulário não citado literalmente na Base de Conhecimento —
// proposta própria, mesma natureza de StatusAcidente acima.
export const GravidadeAcidente = {
  SemAfastamento: 1,
  ComAfastamento: 2,
  IncapacidadePermanenteParcial: 3,
  IncapacidadePermanenteTotal: 4,
  Obito: 5,
} as const;

export const gravidadeAcidenteLabel: Record<number, string> = {
  1: 'Sem afastamento',
  2: 'Com afastamento',
  3: 'Incapacidade permanente parcial',
  4: 'Incapacidade permanente total',
  5: 'Óbito',
};

// CPF e telefone chegam sempre mascarados; o valor em claro só por api.acidentes.obterDadosPessoaisPessoaExterna.
export interface PessoaExternaAcidente {
  id: string;
  nome: string;
  vinculo: number;
  empresa?: string | null;
  cpfMascarado?: string | null;
  telefoneMascarado?: string | null;
  idade?: number | null;
  lesao?: string | null;
  atendimento?: string | null;
  resultado: number;
}

export interface FuncionarioNaOcorrencia {
  trabalhadorId: string;
  nome: string;
  papel?: number;
}

export interface ProvidenciaObito {
  codigo: string;
  descricao: string;
  concluida: boolean;
  concluidaEm?: string | null;
  observacao?: string | null;
}

// Pessoa externa enviada no registro/atualização. `id` preenchido atualiza a linha; vazio cria. cpf/telefone:
// ausente ou valor mascarado = mantém o gravado; "" = apaga; dígitos novos = substitui.
export interface PessoaExternaPayload {
  id?: string | null;
  nome: string;
  vinculo: number;
  empresa?: string | null;
  cpf?: string | null;
  telefone?: string | null;
  idade?: number | null;
  lesao?: string | null;
  atendimento?: string | null;
  resultado: number;
}

export interface DadosPessoaisPessoaExterna {
  id: string;
  nome: string;
  cpf?: string | null;
  telefone?: string | null;
}

export interface Acidente {
  id: string;
  tipo: number;
  obraId: string;
  obraNome?: string | null;
  trabalhadorId?: string | null;
  trabalhadorNome?: string | null;
  // Só funcionários com papel Envolvido; quem presenciou vem em `testemunhas`.
  envolvidos: FuncionarioNaOcorrencia[];
  testemunhas?: FuncionarioNaOcorrencia[];
  pessoasExternas?: PessoaExternaAcidente[];
  // Só no detalhe.
  providenciasObito?: ProvidenciaObito[];
  conclusaoInvestigacao?: string | null;
  laudoObservacao?: string | null;
  aguardandoLaudoDesde?: string | null;
  // Calculado no servidor com a regra real das 3 fotos. Ausente = false (fotos opcionais).
  exigeTresFotos?: boolean;
  atividadeId?: string | null;
  atividadeNome?: string | null;
  local: string;
  data: string;
  hora?: string | null;
  descricao: string;
  lesao?: string | null;
  // Partes do corpo atingidas (mapa corporal). Vem só no detalhe.
  regioesCorpo?: string[];
  consequencia?: string | null;
  atendimento?: string | null;
  houveAfastamento: boolean;
  diasAfastamento?: number | null;
  numeroCat?: string | null;
  // Prazo da CAT (09/12/2026) — calculado no servidor (PrazoCatAcidente); a tela só segue os valores.
  exigeCat?: boolean;
  prazoCat?: string | null;
  situacaoCat?: SituacaoCat;
  catControlada?: boolean;
  dataEmissaoCat?: string | null;
  tipoCat?: TipoCat | null;
  motivoAtrasoCat?: string | null;
  catRegistradaPorNome?: string | null;
  temComprovanteCat?: boolean;
  gravidade: number;
  diasDebitados: number;
  metodologiaInvestigacao?: number | null;
  causas?: string | null;
  status: number;
  dataConclusaoInvestigacao?: string | null;
}

export const SituacaoCat = {
  NaoSeAplica: 0,
  AguardandoEmissao: 1,
  PrazoEncerrado: 2,
  EmitidaNoPrazo: 3,
  EmitidaForaDoPrazo: 4,
  Emitida: 5,
} as const;
export type SituacaoCat = (typeof SituacaoCat)[keyof typeof SituacaoCat];

export const TipoCat = {
  Inicial: 1,
  Reabertura: 2,
  ComunicacaoObito: 3,
} as const;
export type TipoCat = (typeof TipoCat)[keyof typeof TipoCat];

export const tipoCatLabel: Record<number, string> = {
  [TipoCat.Inicial]: 'Inicial',
  [TipoCat.Reabertura]: 'Reabertura',
  [TipoCat.ComunicacaoObito]: 'Comunicação de óbito',
};

// Relato de ocorrência por IA — sugestão de preenchimento; nada é gravado até o técnico registrar.
export interface PerguntaRelatoOcorrencia {
  campo: string;
  pergunta: string;
}

export interface RespostaPerguntaRelato {
  pergunta: string;
  resposta: string;
}

export interface RelatoOcorrenciaSugestao {
  tipo: number;
  gravidade: number;
  local: string | null;
  data: string | null;
  hora: string | null;
  descricao: string;
  lesao: string | null;
  consequencia: string | null;
  atendimento: string | null;
  houveAfastamento: boolean;
  diasAfastamento: number | null;
  atividadeId: string | null;
  trabalhadoresIds: string[];
  perguntas: PerguntaRelatoOcorrencia[];
  avisos: string[];
  // Pessoas citadas no relato que não são funcionárias. Ausente em servidor antigo: tratar como lista vazia.
  pessoasExternasSugeridas?: PessoaExternaSugerida[];
}

export interface PessoaExternaSugerida {
  nome: string;
  vinculo: number;
  trecho?: string | null;
}

export interface RelatoOcorrenciaResposta {
  transcricao: string;
  // null quando a classificação falhou: só a transcrição volta, para o técnico completar.
  sugestao: RelatoOcorrenciaSugestao | null;
}

// Análise de causas + plano de ação sugeridos pela IA para a ocorrência ainda não registrada.
export interface AcaoPlanoSugerida {
  tipo: number;
  descricao: string;
  prioridade: number;
  prazo: string;
  responsavelUsuarioId: string | null;
  responsavelNome: string | null;
  papelResponsavel: string;
  avisoResponsavel: string | null;
  fundamentacao: string;
  baseConfirmada: boolean;
  // Como a ação se resolve; nulo quando a IA não achou item que case (o técnico escolhe).
  vinculo?: VinculoSugerido | null;
}

export interface VinculoSugerido {
  tipoResolucao: number;
  cursoTreinamentoId: string | null;
  tipoInspecao: number | null;
  temaInspecaoId: string | null;
  catalogoEpiId: string | null;
  rotulo: string;
}

export interface PlanoAcaoSugerido {
  metodologia: number | null;
  causas: string | null;
  acoes: AcaoPlanoSugerida[];
  // Tema obrigatório do DDS do próximo dia útil da obra.
  temaDds: { nome: string; roteiro: string; data: string };
  // Só em Acidente e Doença ocupacional: reunião de análise obrigatória no Teams.
  reuniao: ReuniaoSugerida | null;
}

export interface ParticipanteReuniao {
  usuarioId: string;
  nome: string;
  papel: string;
  organizador: boolean;
}

export interface ReuniaoSugerida {
  inicio: string; // horário de Brasília, sem fuso
  duracaoMinutos: number;
  participantes: ParticipanteReuniao[];
  aviso: string | null;
}

export const SituacaoReuniaoTeams = { Pendente: 1, Criada: 2, NaoCriada: 3 } as const;

export interface ReuniaoAnalise {
  inicio: string;
  fim: string;
  participantes: string[];
  situacao: number;
  linkTeams: string | null;
  motivoFalha: string | null;
  // Preenchidos quando a reunião foi registrada como realizada (horário de Brasília, sem fuso).
  realizadaEm: string | null;
  presentes: string[] | null;
  ata: string | null;
}

export interface TemaDdsAgendado {
  id: string;
  catalogoTemaDdsId: string;
  nome: string;
  roteiro: string | null;
  descricaoOrigem: string | null;
}

export interface PlanoSugeridoOcorrenciaRequisicao {
  obraId: string;
  atividadeId: string | null;
  tipo: number;
  gravidade: number;
  descricao: string;
  lesao: string | null;
  consequencia: string | null;
  atendimento: string | null;
}

// Ação do plano enviada junto com o registro da ocorrência (já revisada pelo técnico).
export interface AcaoPlanoNovaOcorrencia {
  tipo: number;
  descricao: string;
  prioridade: number;
  prazo: string | null;
  responsavelUsuarioId: string | null;
  fundamentacao: string | null;
  tipoResolucao: number | null;
  resolucaoCursoTreinamentoId: string | null;
  resolucaoTipoInspecao: number | null;
  resolucaoTemaInspecaoId: string | null;
  resolucaoCatalogoEpiId: string | null;
}

export interface NovoAcidente {
  tipo: number;
  obraId: string;
  trabalhadorId?: string | null;
  // Funcionários envolvidos; o primeiro vira o principal (trabalhadorId) no backend.
  trabalhadoresIds?: string[];
  // Pessoas que não são funcionárias. Na atualização, omitir mantém as gravadas; lista (mesmo vazia) substitui.
  pessoasExternas?: PessoaExternaPayload[];
  // Funcionários que presenciaram (papel Testemunha). Omitir mantém as gravadas.
  testemunhas?: string[];
  atividadeId?: string | null;
  local: string;
  data: string;
  hora?: string | null;
  descricao: string;
  lesao?: string | null;
  consequencia?: string | null;
  atendimento?: string | null;
  // Mapa corporal. Na atualização, omitir mantém o que está gravado; [] limpa.
  regioesCorpo?: string[];
  houveAfastamento: boolean;
  diasAfastamento?: number | null;
  numeroCat?: string | null;
  gravidade: number;
  diasDebitadosInformados?: number | null;
  metodologiaInvestigacao?: number | null;
  causas?: string | null;
  // Só no registro por relato (IA): plano de ação revisado, criado junto com a ocorrência.
  acoesPlano?: AcaoPlanoNovaOcorrencia[];
  // Só no registro por relato (IA): tema obrigatório agendado para o DDS do próximo dia útil.
  temaDds?: { nome: string; roteiro: string };
  // Só em acidente por relato: reunião de análise obrigatória no Teams.
  reuniao?: { inicio: string; duracaoMinutos: number; participantesUsuarioIds: string[] };
}

export type AtualizarAcidentePayload = NovoAcidente;

export interface RevisaoRegistroAcidente {
  quando: string;
  acao: string;
  usuario?: string | null;
  motivo?: string | null;
  descricaoAntes?: string | null;
  descricaoDepois?: string | null;
  conclusaoAntes?: string | null;
  conclusaoDepois?: string | null;
  arquivo?: string | null;
}

// Documentos anexos da ocorrência (10/12/2026).
export interface DocumentoAcidente {
  id: string;
  tipo: number;
  tipoRotulo: string;
  nomeArquivo: string;
  contentType: string;
  tamanho: number;
  descricao?: string | null;
  hashSha256: string;
  anexadoEmUtc: string;
  anexadoPor?: string | null;
  aposAssinatura: boolean;
  motivoAposAssinatura?: string | null;
}

export interface DocumentosAcidente {
  assinada: boolean;
  documentos: DocumentoAcidente[];
}

export interface AcidenteDetalhe {
  fotos: DdsFotoEvidencia[];
  acidente: Acidente;
  acoesPlano: AcaoPlano[];
  reuniao?: ReuniaoAnalise | null;
  // 23/11/2026: a ocorrência é assinada pelo técnico (digital/facial) e pelo engenheiro de segurança (login).
  assinaturaTecnicoFeita?: boolean;
  assinaturaEngenheiroFeita?: boolean;
}

// Lançamento mensal de HHT (Horas-Homem Trabalhadas) por obra, usado no cálculo da Taxa de
// Gravidade (NBR 14280) — TG = (Dias Perdidos + Dias Debitados) × 1.000.000 / HHT.
export interface RegistroHhtMensal {
  id: string;
  obraId: string;
  obraNome?: string | null;
  ano: number;
  mes: number;
  horasHomemTrabalhadas: number;
}

export type NovoRegistroHhtMensal = Omit<RegistroHhtMensal, 'id' | 'obraNome'>;

export type AtualizarRegistroHhtMensalPayload = NovoRegistroHhtMensal;

// PR-SST-003 — PCMSO reaproveitava DocumentoGestao (Tipo="PCMSO") como documento controlado +
// PcmsoDetalhe com os campos clínicos específicos. Id abaixo é o Id do próprio PcmsoDetalhe;
// documentoGestaoId aponta para o DocumentoGestao vinculado (edição/exclusão usam este último).
export interface Pcmso {
  id: string;
  numeroDocumento?: string | null;
  nome: string;
  versao?: string | null;
  validade?: string | null;
  dataEmissao: string;
  responsavelUsuarioId?: string | null;
  responsavelUsuarioNome?: string | null;
  obraId?: string | null;
  setorId?: string | null;
  status: number;
  medicoResponsavelNome?: string | null;
  medicoResponsavelCrm?: string | null;
  funcoesContempladas?: string | null;
  riscosConsiderados?: string | null;
  examesPrevistos?: string | null;
  periodicidades?: string | null;
  unidadesObrasAbrangidas?: string | null;
}

export interface NovoPcmso {
  nome: string;
  versao?: string | null;
  validade?: string | null;
  dataEmissao: string;
  responsavelUsuarioId?: string | null;
  obraId?: string | null;
  setorId?: string | null;
  medicoResponsavelNome?: string | null;
  medicoResponsavelCrm?: string | null;
  funcoesContempladas?: string | null;
  riscosConsiderados?: string | null;
  examesPrevistos?: string | null;
  periodicidades?: string | null;
  unidadesObrasAbrangidas?: string | null;
}

export type AtualizarPcmsoPayload = NovoPcmso;

// Vocabulário de status do PCMSO (PR-SST-003) — espelha o enum StatusPcmsoDocumento do backend
// (Domain/Enums/Enums.cs), reintroduzido em 2026-09-03 com os mesmos valores do antigo
// StatusDocumentoGestao (Gestão Documental/Conformidade, removido em 2026-08-28). Nome diferente de
// StatusPcmso (Domain) de propósito: aquele é do PCMSO v1 antigo, descontinuado, vocabulário
// numérico incompatível.
export const StatusPcmsoDocumento = {
  Rascunho: 1,
  EmAprovacao: 2,
  Vigente: 3,
  Obsoleto: 4,
  Cancelado: 5,
} as const;

export const statusPcmsoDocumentoLabel: Record<number, string> = {
  1: 'Rascunho',
  2: 'Em aprovação',
  3: 'Vigente',
  4: 'Obsoleto',
  5: 'Cancelado',
};

// PENDENTE: DocumentoAlertaProvider.cs (Alertas/Motor) ainda não gera alerta de "PCMSO vencendo/
// vencido" a partir de PcmsoDetalhe.Validade — retorna lista vazia deliberadamente. Não bloqueia o
// cadastro/edição de PCMSO (já reformulados em 2026-09-03), só o alerta automático de vencimento.

export const TipoAlerta = {
  AsoVencendo: 1,
  AsoVencido: 2,
  TreinamentoVencendo: 3,
  TreinamentoVencido: 4,
  AutorizacaoVencendo: 5,
  AutorizacaoVencida: 6,
  EpiValidadeProxima: 7,
  EpiVencido: 8,
  InspecaoPendente: 9,
  NaoConformidadeAberta: 10,
  AcaoAtrasada: 11,
  DocumentoVencendo: 12,
  DocumentoVencido: 13,
  AtividadeBloqueada: 14,
  PtVencida: 15,
  // 16 reservado (módulo Higienização removido) — não reaproveitar, alertas antigos podem ter esse tipo gravado.
  ExtintorVencendo: 17,
  ExtintorVencido: 18,
  EquipamentoVencendo: 19,
  EquipamentoVencido: 20,
} as const;

export const tipoAlertaLabel: Record<number, string> = {
  1: 'ASO vencendo',
  2: 'ASO vencido',
  3: 'Treinamento vencendo',
  4: 'Treinamento vencido',
  5: 'Autorização vencendo',
  6: 'Autorização vencida',
  7: 'EPI com validade próxima',
  8: 'EPI vencido',
  9: 'Inspeção pendente',
  10: 'Não conformidade aberta',
  11: 'Ação atrasada',
  12: 'Documento vencendo',
  13: 'Documento vencido',
  14: 'Atividade bloqueada',
  15: 'PT vencida',
  16: 'Higienização vencendo',
  17: 'Extintor vencendo',
  18: 'Extintor vencido',
  19: 'Equipamento vencendo',
  20: 'Equipamento vencido',
  28: 'Exame da função vencendo',
  29: 'Exame da função vencido',
  30: 'Cadastro facial para refazer',
  33: 'Funcionário novo',
  34: 'EPI abaixo do mínimo',
  35: 'Documento de terceirizado vencendo',
  36: 'Documento de terceirizado vencido',
  38: 'Óbito: providências pendentes',
  39: 'Ocorrência aguardando laudo',
  40: 'Troca de função sem ASO de mudança de risco',
};

export const SeveridadeAlerta = {
  Info: 1,
  Atencao: 2,
  Critico: 3,
} as const;

export const severidadeAlertaLabel: Record<number, string> = {
  1: 'Informativo',
  2: 'Atenção',
  3: 'Crítico',
};

export const StatusAlerta = {
  Aberto: 1,
  EmTratamento: 2,
  Escalonado: 3,
  Resolvido: 4,
  Ignorado: 5,
} as const;

export const statusAlertaLabel: Record<number, string> = {
  1: 'Aberto',
  2: 'Em tratamento',
  3: 'Escalonado',
  4: 'Resolvido',
  5: 'Ignorado',
};

// Rótulo amigável do módulo de origem do alerta (Alerta.EntidadeOrigemTipo) — alimentado tanto
// pelos IAlertaOrigemProvider do Motor Central de Alertas (Aso, Treinamento, AtivoSst) quanto por
// alertas criados manualmente, cujo EntidadeOrigemTipo é texto livre (ver CriarAlertaCommand); por
// isso o fallback retorna o próprio valor quando não reconhecido. ItemHigienizacao é mantido aqui
// (módulo Higienização removido) só para exibir corretamente alertas antigos já gravados no banco.
export const categoriaAlertaLabel: Record<string, string> = {
  Aso: 'ASO',
  Treinamento: 'Treinamentos',
  ItemHigienizacao: 'Higienização',
  AtivoSst: 'Ativos (Extintores/Equipamentos)',
  ExtintorCarga: 'Extintores (recarga)',
  ExtintorTesteHidrostatico: 'Extintores (teste hidrostático)',
  NaoConformidade: 'Ocorrências de inspeção',
  AcaoPlano: 'Ações do plano',
  AcidenteObito: 'Ocorrências (óbito)',
  AcidenteLaudo: 'Ocorrências (laudo)',
};

export function categoriaAlertaRotulo(entidadeOrigemTipo: string): string {
  return categoriaAlertaLabel[entidadeOrigemTipo] ?? entidadeOrigemTipo;
}

// Estado do envio ao sininho do Teams (GET /api/alertas/saude-envio-teams) — ver ObterSaudeEnvioTeamsQuery.
export interface SaudeEnvioTeams {
  falhando: boolean;
  falhasDesdeUltimoSucesso: number;
  ultimaFalhaEmUtc: string | null;
  ultimoSucessoEmUtc: string | null;
  ultimoErro: string | null;
}

// Prévia do próximo aviso diário de itens vencidos das obras (GET /api/alertas/aviso-documentos-vencidos/previa).
export interface PreviaAvisoItem {
  tipo: string;
  nome: string;
  obra: string;
  vencimento: string;
  diasVencido: number;
  divergencias: number;
}

export interface PreviaAvisoDestinatario {
  nome: string;
  email: string;
  motivos: string[];
  recebeSininho: boolean;
  motivoSemSininho: string | null;
  itens: PreviaAvisoItem[];
}

export interface PreviaAvisoDocumentosVencidos {
  dataEnvio: string;
  destinatarios: PreviaAvisoDestinatario[];
}

export interface Alerta {
  id: string;
  tipo: number;
  severidade: number;
  status: number;
  titulo: string;
  descricao?: string | null;
  entidadeOrigemTipo: string;
  entidadeOrigemId: string;
  trabalhadorId?: string | null;
  trabalhadorNome?: string | null;
  obraId?: string | null;
  obraNome?: string | null;
  destinatarioUsuarioId?: string | null;
  destinatarioUsuarioNome?: string | null;
  dataLimiteTratamento?: string | null;
  escalonadoParaUsuarioId?: string | null;
  escalonadoParaUsuarioNome?: string | null;
  dataEscalonamento?: string | null;
  createdAtUtc: string;
}

export interface NovoAlerta {
  tipo: number;
  severidade: number;
  titulo: string;
  descricao?: string | null;
  entidadeOrigemTipo: string;
  entidadeOrigemId: string;
  trabalhadorId?: string | null;
  obraId?: string | null;
  destinatarioUsuarioId?: string | null;
  dataLimiteTratamento?: string | null;
}

export interface AtualizarAlertaPayload {
  tipo: number;
  severidade: number;
  titulo: string;
  descricao?: string | null;
  trabalhadorId?: string | null;
  obraId?: string | null;
  destinatarioUsuarioId?: string | null;
  dataLimiteTratamento?: string | null;
}

// "Quero o calendário dentro do aplicativo, tem que ser o Teams" (requisito do usuário,
// 2026-08-29) — combina os eventos reais do Outlook/Teams do usuário logado (lidos via Microsoft
// Graph) com os vencimentos que o Motor de Alertas já gera para ele. Só a própria agenda do
// usuário logado (endpoint não recebe usuarioId — ver CalendarioController).
export interface EventoGraphCalendario {
  graphEventId: string;
  assunto: string;
  inicio: string;
  fim: string;
  diaInteiro: boolean;
  local?: string | null;
  organizadorNome?: string | null;
  reuniaoOnline: boolean;
  linkReuniaoOnline?: string | null;
}

export interface EventoSstCalendario {
  alertaId: string;
  titulo: string;
  descricao?: string | null;
  data: string;
  tipo: number;
  severidade: number;
  status: number;
  entidadeOrigemTipo: string;
  entidadeOrigemId: string;
}

// Nova reunião do Teams pelo Calendário (09/11/2026). inicio/fim no horário de Brasília, sem fuso.
export interface ConvidavelReuniao {
  id: string;
  nome: string;
  email: string;
}
export interface NovaReuniaoCalendario {
  titulo: string;
  pauta?: string | null;
  inicio: string;
  fim: string;
  convidadosUsuarioIds: string[];
  emailsExternos: string[];
  obraId?: string | null;
  /** 1 = semanal, 2 = quinzenal, 3 = mensal. */
  repetir?: 1 | 2 | 3 | null;
  /** "yyyy-MM-dd", obrigatório quando repetir. */
  repetirAte?: string | null;
}
export interface ReuniaoCalendarioCriada {
  graphEventId: string;
  linkTeams: string | null;
  totalConvidados: number;
  /** true = criada na agenda de quem clicou (é o organizador); false = criada pela caixa sst@. */
  naSuaAgenda: boolean;
}
export interface Calendario {
  usuarioIdentificado: boolean;
  graphDisponivel: boolean;
  mensagemErroGraph?: string | null;
  eventosGraph: EventoGraphCalendario[];
  eventosSst: EventoSstCalendario[];
}

// Motor Central de Alertas (requisito do usuário, 2026-08-25): tela de administração que permite
// ajustar RegraAlerta.DiasAntecedencia/Severidade por módulo, hoje só editável direto no banco. O
// AlertaEngineService escolhe a regra mais urgente cujo DiasAntecedencia cobre os dias restantes —
// ver AAHBRANT.SST.Application/Alertas/Motor/AlertaEngineService.cs.
export const TipoModuloAlerta = {
  Aso: 1,
  Treinamento: 2,
  // 3 reservado (módulo Higienização removido) — não reaproveitar, regras/alertas antigos podem ter esse módulo gravado.
  Epi: 4,
  Documento: 5,
  Inspecao: 6,
  Extintor: 7,
  Equipamento: 8,
  Dds: 9,
  PlanoAcao: 10,
  Outro: 11,
  Pgr: 12,
  // Exames do PCMSO pela função do trabalhador (ExamesFuncaoAlertaProvider).
  ExamesFuncao: 13,
  // Cadastros faciais com falhas repetidas de reconhecimento (CadastroFacialAlertaProvider).
  CadastroFacial: 14,
  // Validade do PCMSO (PcmsoAlertaProvider).
  Pcmso: 15,
  // Documentos da empresa terceirizada (DocumentoEmpresaTerceirizadaAlertaProvider).
  DocumentoTerceirizado: 16,
  // Ocorrências: providências de óbito e laudo em espera (AcidenteAlertaProvider).
  Acidente: 17,
  // Troca de função sem ASO de mudança de risco (TrocaFuncaoSemAsoAlertaProvider).
  TrocaFuncao: 18,
  // Exigências de SSMA da InterCement (ExigenciaClienteAlertaProvider).
  ExigenciaCliente: 19,
} as const;

export const moduloAlertaLabel: Record<number, string> = {
  1: 'ASO',
  2: 'Treinamento',
  3: 'Higienização',
  4: 'EPI',
  5: 'Documento',
  6: 'Inspeção',
  7: 'Extintor',
  8: 'Equipamento',
  9: 'DDS',
  10: 'Plano de ação',
  11: 'Outro',
  12: 'PGR',
  13: 'Exames da função (PCMSO)',
  14: 'Cadastro facial',
  15: 'PCMSO',
  16: 'Documentos de terceirizados',
  17: 'Ocorrências',
  18: 'Troca de função (ASO de mudança de risco)',
  19: 'Exigências InterCement',
};

export interface RegraAlerta {
  id: string;
  modulo: number;
  diasAntecedencia: number;
  severidade: number;
  responsavelUsuarioId?: string | null;
  responsavelUsuarioNome?: string | null;
}

export type NovaRegraAlerta = Omit<RegraAlerta, 'id'>;

// Perfil de Vida do Trabalhador — espelha PerfilCompletoTrabalhadorDto (backend), reaproveitando os
// tipos Aso/Treinamento/EntregaEpi já existentes acima para as sub-listas correspondentes.
export interface FrequenciaTrocaEpi {
  catalogoEpiId: string;
  catalogoEpiNome: string;
  quantidadeTrocas: number;
}

export interface AssiduidadeDds {
  totalRealizados: number;
  totalParticipados: number;
}

// Dashboard do Trabalhador (03/09) — "troca" é entrega com motivoTipo diferente de Inicial
// (reposição por dano/extravio/vencimento/troca de função), no ano corrente. Não confundir com
// FrequenciaTrocaEpi, que conta todas as entregas por item de catálogo (incluindo a inicial).
export interface MotivoTrocaEpi {
  motivo: number;
  quantidade: number;
}

export interface RiscoExpostoPerfil {
  riscoId: string;
  perigoNome: string;
  atividadeNome: string;
  ambiente?: string | null;
  exposicao?: string | null;
  consequencia?: string | null;
  probabilidade: number;
  severidade: number;
  nivelRisco: number;
  controlesExistentes?: string | null;
  controlesAdicionais?: string | null;
  status: number;
}

export interface OcorrenciaPerfil {
  id: string;
  tipo: number;
  data: string;
  local: string;
  descricao: string;
  gravidade: number;
  houveAfastamento: boolean;
  diasAfastamento?: number | null;
  status: number;
  // 2 = Testemunha. Ausente (servidor antigo) = envolvido.
  papel?: number;
}

export interface AssinaturaPerfil {
  signatarioId: string;
  documentoAssinaturaId: string;
  entidadeTipo: string;
  entidadeId: string;
  metodo: number;
  assinadoEm: string;
  ipAddress?: string | null;
  temPdf: boolean;
  temFotoEvidencia: boolean;
  fotoEvidenciaHash?: string | null;
}

// Histórico de DDS no perfil: cada DDS da obra desde a admissão, com presença ou falta.
export interface ParticipacaoDds {
  ddsId: string;
  data: string;
  numeroDocumento?: string | null;
  tema: string;
  responsavelNome?: string | null;
  status: number;
  semExpediente: boolean;
  motivoSemExpediente?: string | null;
  quantidadeAtividades: number;
  quantidadeParticipantes: number;
  presente: boolean;
  metodoPresenca?: number | null;
  scoreConfianca?: number | null;
  presencaRegistradaEm?: string | null;
}

export interface PerfilCompletoTrabalhador {
  id: string;
  nome: string;
  matricula: string;
  cpf: string;
  rg?: string | null;
  obraId: string;
  obraNome: string;
  funcaoId: string;
  funcaoNome: string;
  /** CBO da pessoa (G-RH) ou, sem ele, o da função. */
  cbo?: string | null;
  vinculo: number;
  dataAdmissao: string;
  temFoto: boolean;
  temBiometria: boolean;
  statusAptidao: string;
  asos: Aso[];
  episAtivos: EntregaEpi[];
  frequenciaTrocas: FrequenciaTrocaEpi[];
  treinamentos: Treinamento[];
  assiduidadeDds: AssiduidadeDds;
  riscos: RiscoExpostoPerfil[];
  ocorrencias: OcorrenciaPerfil[];
  assinaturas: AssinaturaPerfil[];
  trocasNoAno: number;
  motivosTroca: MotivoTrocaEpi[];
  empresaId?: string | null;
  empresaRazaoSocial?: string | null;
  contratoId?: string | null;
  numeroContrato?: string | null;
}

// Módulos com suporte a uso offline (piloto acordado com o usuário em 24/08: módulos de campo,
// onde falta de sinal é mais comum — obra/canteiro). Os demais ~25 módulos seguem com fetch
// direto, sem fila local nem cache — extensão do piloto é trabalho futuro, módulo a módulo.
const PREFIXOS_OFFLINE = ['/api/dds', '/api/inspecoes', '/api/checklistmodelos', '/api/aprs', '/api/aprEtapas', '/api/aprAssinaturas'];

function ehRotaOffline(path: string): boolean {
  return PREFIXOS_OFFLINE.some((prefixo) => path.startsWith(prefixo));
}

// Listas de apoio dos formulários de campo: cache só de leitura. Alterações administrativas
// continuam exigindo rede. Sem isso, Promise.all com /obras derrubava até o DDS já salvo localmente.
function ehLeituraDeApoioOffline(path: string): boolean {
  return /^\/api\/(obras|atividades|usuarios|catalogotemasdds)(\?|$)/.test(path);
}

// Erro de resposta da API com o código HTTP, para a tela distinguir "registro não existe mais" (404) de uma falha comum.
export class ErroApi extends Error {
  readonly status: number;

  constructor(mensagem: string, status: number) {
    super(mensagem);
    this.name = 'ErroApi';
    this.status = status;
  }
}

// O backend só deveria responder JSON, mas em falhas de infraestrutura (proxy/ingress
// devolvendo a página estática do próprio front em vez da API, por exemplo) um 200 pode chegar
// com corpo HTML. `JSON.parse`/`response.json()` cru nesse caso lança um SyntaxError críptico
// ("Unexpected token '<', <!doctype... is not valid JSON") direto pro usuário — aqui a gente
// troca por uma mensagem que já diz o status HTTP recebido, pra dar pra diagnosticar de verdade.
// O backend (TratamentoDeExcecaoMiddleware) sempre responde erro como {"erro": "mensagem"}; um 404
// de rota que nem chega a um controller (ex.: endpoint que não existe) vem no formato padrão do
// ASP.NET Core, {"title": "Not Found", ...}. Sem isso, o usuário via literalmente
// "400 Bad Request: {\"erro\":\"O campo Local é obrigatório.\"}" na tela em vez da mensagem limpa.
function extrairMensagemErro(corpo: string, status: number, statusText: string): string {
  if (status === 401) {
    return 'Sessão não autenticada (401). Entre com sua conta Microsoft/Entra para acessar o sistema.';
  }
  if (corpo) {
    try {
      const json = JSON.parse(corpo) as { erro?: string; title?: string };
      if (typeof json.erro === 'string' && json.erro) return json.erro;
      if (typeof json.title === 'string' && json.title) return json.title;
    } catch {
      // corpo não era JSON — cai no texto bruto abaixo
    }
  }
  return corpo ? `${statusText} (${status}): ${corpo}` : `${statusText} (${status})`;
}

function parsearJsonSeguro<T>(texto: string, response: Response): T {
  if (!texto) {
    return undefined as T;
  }
  try {
    return JSON.parse(texto) as T;
  } catch {
    throw new Error(
      `Resposta inesperada do servidor (HTTP ${response.status} ${response.statusText}): esperava JSON e recebeu outro tipo de conteúdo.`,
    );
  }
}

async function baixarArquivoRelatorio(caminho: string): Promise<Blob> {
  const response = await fetch(`${API_BASE_URL}${caminho}`, { headers: await montarHeadersAuth() });
  if (!response.ok) {
    const corpo = await response.text().catch(() => '');
    throw new Error(extrairMensagemErro(corpo, response.status, response.statusText));
  }
  return response.blob();
}

async function enviarAudioAcidente<T>(caminho: string, audio: Blob, nomeArquivo: string, obraId?: string): Promise<T> {
  const formData = new FormData();
  formData.append('audio', audio, nomeArquivo);
  if (obraId) formData.append('obraId', obraId);
  const response = await fetch(`${API_BASE_URL}${caminho}`, {
    method: 'POST',
    headers: await montarHeadersAuth(),
    body: formData,
  });
  if (!response.ok) {
    const corpo = await response.text().catch(() => '');
    throw new Error(extrairMensagemErro(corpo, response.status, response.statusText));
  }
  return (await response.json()) as T;
}

export interface ContatoEmailRelatorio { id: string; nome: string | null; email: string; padraoObra: boolean }
export interface EnvioEmailInspecao { id: string; enviadoEmUtc: string; enviadoPorNome: string; destinatarios: string[]; falhas: string[]; mensagem: string | null }
export interface EnvioEmailInspecaoPainel { podeEnviar: boolean; contatos: ContatoEmailRelatorio[]; envios: EnvioEmailInspecao[] }
export interface EnviarEmailInspecaoRequest { emails: string[]; mensagem?: string | null; salvarEmails: string[]; salvarNaObra: boolean }

// Igual a request, mas sem a fila offline — para ações que só fazem sentido com rede (ex.: enviar e-mail).
async function requestOnline<T>(path: string, init?: RequestInit): Promise<T> {
  const response = await fetch(`${API_BASE_URL}${path}`, {
    ...init,
    headers: { 'Content-Type': 'application/json', ...(await montarHeadersAuth()), ...init?.headers },
  });
  if (!response.ok) {
    const corpo = await response.text().catch(() => '');
    throw new Error(extrairMensagemErro(corpo, response.status, response.statusText));
  }
  if (response.status === 204) return undefined as T;
  return parsearJsonSeguro<T>(await response.text(), response);
}

async function request<T>(path: string, init?: RequestInit): Promise<T> {
  const authHeaders = await montarHeadersAuth();
  const metodo = (init?.method ?? 'GET').toUpperCase();

  if (ehRotaOffline(path) || (metodo === 'GET' && ehLeituraDeApoioOffline(path))) {
    if (metodo === 'GET') {
      return syncFetchJson<T>(path, init, authHeaders);
    }
    const corpo = init?.body ? JSON.parse(init.body as string) : undefined;
    return syncMutateJson<T>(path, metodo as 'POST' | 'PUT' | 'DELETE', corpo, authHeaders);
  }

  const response = await fetch(`${API_BASE_URL}${path}`, {
    ...init,
    headers: {
      'Content-Type': 'application/json',
      ...authHeaders,
      ...init?.headers,
    },
  });

  if (!response.ok) {
    const corpo = await response.text().catch(() => '');
    throw new ErroApi(extrairMensagemErro(corpo, response.status, response.statusText), response.status);
  }

  if (response.status === 204) {
    return undefined as T;
  }

  const texto = await response.text();
  return parsearJsonSeguro<T>(texto, response);
}

// Assinatura facial do instrutor/técnico (16/11/2026): multipart SEM fila offline — a resposta (aceita ou
// recusada) precisa chegar na hora, porque a tela decide o próximo passo da fila por ela. O servidor busca o
// grupo de rostos pela obra do instrutor/da OS, por isso não vai obraId. Erros: 400 {erro, motivo}, 409, 404.
async function enviarFotoAssinaturaFacial<T>(caminho: string, foto: File, enviarCapturadaEm = false): Promise<T> {
  const formData = new FormData();
  formData.append('foto', foto);
  anexarDadosFoto(formData, foto);
  if (enviarCapturadaEm) formData.append('capturadaEm', new Date().toISOString());
  const localizacao = await obterLocalizacaoAssinatura();
  formData.append('localizacaoStatus', String(localizacao.status));
  if (localizacao.latitude != null) formData.append('latitude', String(localizacao.latitude));
  if (localizacao.longitude != null) formData.append('longitude', String(localizacao.longitude));
  if (localizacao.precisaoMetros != null) formData.append('precisaoMetros', String(localizacao.precisaoMetros));
  const response = await fetch(`${API_BASE_URL}${caminho}`, { method: 'POST', headers: await montarHeadersAuth(), body: formData });
  if (!response.ok) {
    const corpo = await response.text().catch(() => '');
    throw new Error(extrairMensagemErro(corpo, response.status, response.statusText));
  }
  return parsearJsonSeguro<T>(await response.text(), response);
}

async function requestPublico<T>(path: string, init?: RequestInit): Promise<T> {
  const response = await fetch(`${API_BASE_URL}${path}`, {
    ...init,
    headers: {
      'Content-Type': 'application/json',
      ...init?.headers,
    },
  });

  if (!response.ok) {
    const corpo = await response.text().catch(() => '');
    throw new Error(extrairMensagemErro(corpo, response.status, response.statusText));
  }

  if (response.status === 204) {
    return undefined as T;
  }

  const texto = await response.text();
  return parsearJsonSeguro<T>(texto, response);
}

// Módulo CIPA (NR-5, requisito do usuário, 2026-08-31) — dentro do pilar Operação. Ver disclosure
// completo em Domain/Entidades/Cipa/Cipa.cs (backend): dimensionamento é sempre informado
// manualmente (o sistema não calcula o Quadro I da NR-5); apuração da eleição é manual (sem urna
// digital); plano de ações das reuniões reaproveita api.acoesPlano (OrigemTipo="ReuniaoCipa").
export const StatusProcessoEleitoralCipa = {
  Convocado: 1,
  InscricoesAbertas: 2,
  InscricoesEncerradas: 3,
  VotacaoRealizada: 4,
  Apurado: 5,
  Encerrado: 6,
  VotacaoAberta: 7,
} as const;

export const statusProcessoEleitoralCipaLabel: Record<number, string> = {
  1: 'Convocado',
  2: 'Inscrições abertas',
  3: 'Inscrições encerradas',
  4: 'Votação realizada',
  5: 'Apurado',
  6: 'Encerrado',
  7: 'Votação aberta',
};

// Urna biométrica da CIPA (16/11/2026) — ver UrnaCipaCommands.cs. Sem fila offline: voto só com rede.
export interface CandidatoUrnaCipa {
  candidatoId: string;
  trabalhadorId: string;
  nome: string;
  funcao: string;
  temFoto: boolean;
}
export interface UrnaCipa {
  processoEleitoralId: string;
  obraId: string;
  obraNome: string;
  numeroDocumento: string | null;
  status: number;
  votacaoAbertaEmUtc: string | null;
  votacaoEncerradaEmUtc: string | null;
  totalEleitoresAptos: number;
  totalVotantes: number;
  candidatos: CandidatoUrnaCipa[];
}
export interface CedulaCipa {
  cedulaId: string;
  eleitorNome: string;
  eleitorFuncao: string;
  expiraEmUtc: string;
}
export interface ResultadoEncerramentoCipa {
  apurado: boolean;
  votantes: number;
  aptos: number;
  mensagem: string;
}

export const StatusCandidatoCipa = {
  Inscrito: 1,
  Deferido: 2,
  Indeferido: 3,
  Eleito: 4,
  Suplente: 5,
  NaoEleito: 6,
} as const;

export const statusCandidatoCipaLabel: Record<number, string> = {
  1: 'Inscrito',
  2: 'Deferido',
  3: 'Indeferido',
  4: 'Eleito (titular)',
  5: 'Eleito (suplente)',
  6: 'Não eleito',
};

export const OrigemMembroCipa = {
  Empregador: 1,
  Empregado: 2,
} as const;

export const origemMembroCipaLabel: Record<number, string> = {
  1: 'Indicado pelo empregador',
  2: 'Eleito pelos empregados',
};

export const CargoMembroCipa = {
  Titular: 1,
  Suplente: 2,
  Presidente: 3,
  VicePresidente: 4,
  Secretario: 5,
} as const;

export const cargoMembroCipaLabel: Record<number, string> = {
  1: 'Titular',
  2: 'Suplente',
  3: 'Presidente',
  4: 'Vice-Presidente',
  5: 'Secretário',
};

export const TipoReuniaoCipa = {
  Ordinaria: 1,
  Extraordinaria: 2,
} as const;

export const tipoReuniaoCipaLabel: Record<number, string> = {
  1: 'Ordinária',
  2: 'Extraordinária',
};

export const StatusReuniaoCipa = {
  Agendada: 1,
  Realizada: 2,
  AtaRegistrada: 3,
} as const;

export const statusReuniaoCipaLabel: Record<number, string> = {
  1: 'Agendada',
  2: 'Realizada',
  3: 'Ata registrada',
};

// Situação da CIPA por obra — ver ObterSituacaoCipaPorObraQuery (backend). Empregados = CLT ativos
// contados do cadastro; terceirizados aparecem só como informação.
export const SituacaoCipaObraTipo = {
  PrecisaDeCipa: 1,
  ConvocarEleicao: 2,
  NomearRepresentante: 3,
  EleicaoEmAndamento: 4,
  RepresentanteNomeado: 5,
  CipaAtiva: 6,
} as const;
export type SituacaoCipaObraTipo = (typeof SituacaoCipaObraTipo)[keyof typeof SituacaoCipaObraTipo];

export const situacaoCipaObraLabel: Record<number, string> = {
  1: 'Precisa de CIPA',
  2: 'Convocar eleição',
  3: 'Nomear representante',
  4: 'Eleição em andamento',
  5: 'Representante nomeado',
  6: 'CIPA ativa',
};

export interface SituacaoCipaObra {
  obraId: string;
  obraNome: string;
  obraCodigo: string;
  empregadosAtivos: number;
  terceirizadosAtivos: number;
  terceirosExigemRepresentante: boolean;
  situacao: SituacaoCipaObraTipo;
  membrosComMandatoVigente: number;
  fimMandatoVigente: string | null;
  processoEleitoralId: string | null;
  statusProcessoEleitoral: number | null;
  dataVotacao: string | null;
  ultimoDimensionamentoData: string | null;
  ultimoDimensionamentoFuncionarios: number | null;
  ultimoDimensionamentoGrauRisco: number | null;
  titularesDimensionados: number | null;
  suplentesDimensionados: number | null;
  dimensionamentoDesatualizado: boolean;
}

export interface DimensionamentoCipa {
  id: string;
  obraId: string;
  obraNome: string;
  cnae: string;
  grauRisco: number;
  numeroFuncionarios: number;
  numeroTitulares: number;
  numeroSuplentes: number;
  dataCalculo: string;
  observacoes?: string | null;
}

export interface NovoDimensionamentoCipa {
  obraId: string;
  cnae: string;
  grauRisco: number;
  numeroFuncionarios: number;
  numeroTitulares: number;
  numeroSuplentes: number;
  observacoes?: string | null;
}

export interface CandidatoCipa {
  id: string;
  processoEleitoralId: string;
  trabalhadorId: string;
  trabalhadorNome: string;
  trabalhadorMatricula: string;
  dataInscricao: string;
  status: number;
  motivoIndeferimento?: string | null;
  votosRecebidos: number;
}

export interface ProcessoEleitoralCipa {
  id: string;
  obraId: string;
  obraNome: string;
  numeroDocumento?: string | null;
  dataConvocacao: string;
  dataInicioInscricoes: string;
  dataFimInscricoes: string;
  dataVotacao: string;
  dataApuracao?: string | null;
  status: number;
  totalCandidatos: number;
}

export interface NovoProcessoEleitoralCipa {
  obraId: string;
  dataConvocacao: string;
  dataInicioInscricoes: string;
  dataFimInscricoes: string;
  dataVotacao: string;
}

export interface ProcessoEleitoralCipaDetalhe {
  processo: ProcessoEleitoralCipa;
  candidatos: CandidatoCipa[];
}

export interface VotoApuradoCipa {
  candidatoId: string;
  votos: number;
}

export interface TreinamentoCipa {
  id: string;
  membroCipaId: string;
  cargaHoraria: number;
  conteudoProgramatico?: string | null;
  dataRealizacao: string;
  dataValidade?: string | null;
  instituicaoInstrutor?: string | null;
  temCertificado: boolean;
  temListaPresenca: boolean;
}

export interface MembroCipa {
  id: string;
  obraId: string;
  obraNome: string;
  trabalhadorId: string;
  trabalhadorNome: string;
  trabalhadorMatricula: string;
  origemMembro: number;
  cargo: number;
  dataInicioMandato: string;
  dataFimMandato: string;
  mandatoAtivo: boolean;
  totalTreinamentos: number;
}

export interface NovoMembroCipa {
  obraId: string;
  trabalhadorId: string;
  origemMembro: number;
  cargo: number;
  dataInicioMandato: string;
  dataFimMandato: string;
}

export interface MembroCipaDetalhe {
  membro: MembroCipa;
  treinamentos: TreinamentoCipa[];
}

export interface ParticipanteReuniaoCipa {
  id: string;
  trabalhadorId: string;
  trabalhadorNome: string;
  presente: boolean;
}

export interface ReuniaoCipa {
  id: string;
  obraId: string;
  obraNome: string;
  tipo: number;
  dataReuniao: string;
  pauta?: string | null;
  deliberacoes?: string | null;
  status: number;
  totalParticipantes: number;
  totalPresentes: number;
}

export interface NovaReuniaoCipa {
  obraId: string;
  tipo: number;
  dataReuniao: string;
  pauta?: string | null;
}

export interface ReuniaoCipaDetalhe {
  reuniao: ReuniaoCipa;
  participantes: ParticipanteReuniaoCipa[];
}

export interface InspecaoCipa {
  id: string;
  obraId: string;
  obraNome: string;
  membroCipaId?: string | null;
  membroCipaNome?: string | null;
  data: string;
  local: string;
  riscoIdentificado: string;
  grauRisco?: number | null;
  naoConformidadeId?: string | null;
}

export interface NovaInspecaoCipa {
  obraId: string;
  membroCipaId?: string | null;
  data: string;
  local: string;
  riscoIdentificado: string;
  grauRisco?: number | null;
}

export interface AtividadeSipat {
  id: string;
  data: string;
  horario?: string | null;
  temaPalestra: string;
  palestrante?: string | null;
}

export interface EventoSipat {
  id: string;
  obraId: string;
  obraNome: string;
  anoReferencia: number;
  dataInicio: string;
  dataFim: string;
  tema?: string | null;
  programacao?: string | null;
  totalAtividades: number;
}

export interface NovoEventoSipat {
  obraId: string;
  anoReferencia: number;
  dataInicio: string;
  dataFim: string;
  tema?: string | null;
  programacao?: string | null;
}

export interface EventoSipatDetalhe {
  evento: EventoSipat;
  atividades: AtividadeSipat[];
}

export const TipoSolicitacaoSuporteIa = {
  Erro: 1,
  Duvida: 2,
  Melhoria: 3,
} as const;

export const tipoSolicitacaoSuporteIaLabel: Record<number, string> = {
  1: 'Erro',
  2: 'Dúvida',
  3: 'Melhoria',
};

export const SeveridadeSolicitacaoSuporteIa = {
  Baixa: 1,
  Media: 2,
  Alta: 3,
  Critica: 4,
} as const;

export const severidadeSolicitacaoSuporteIaLabel: Record<number, string> = {
  1: 'Baixa',
  2: 'Média',
  3: 'Alta',
  4: 'Crítica',
};

export const ResultadoTriagemSuporteIa = {
  RespostaAoUsuario: 1,
  DemandaTecnica: 2,
} as const;

export const resultadoTriagemSuporteIaLabel: Record<number, string> = {
  1: 'Resposta ao usuário',
  2: 'Demanda técnica',
};

export const StatusSolicitacaoSuporteIa = {
  Recebida: 1,
  Respondida: 2,
  Encaminhada: 3,
  EmAnaliseTecnica: 4,
  Resolvida: 5,
  Cancelada: 6,
  AguardandoValidacao: 7,
  Reaberta: 8,
} as const;

export const statusSolicitacaoSuporteIaLabel: Record<number, string> = {
  1: 'Recebida',
  2: 'Respondida',
  3: 'Encaminhada',
  4: 'Em análise técnica',
  5: 'Resolvida',
  6: 'Cancelada',
  7: 'Aguardando validação',
  8: 'Reaberta',
};

export interface SuporteIaSolicitacao {
  id: string;
  tipo: number;
  severidadeInformada: number;
  status: number;
  titulo: string;
  descricao: string;
  modulo?: string | null;
  urlContexto?: string | null;
  solicitanteUsuarioId?: string | null;
  solicitanteNome?: string | null;
  solicitanteEmail?: string | null;
  resultadoTriagem: number;
  requerAlteracaoCodigo: boolean;
  respostaAoUsuario: string;
  demandaReduzida: string;
  solucaoProposta: string;
  evidenciasTecnicas?: string | null;
  createdAtUtc: string;
  triadoEmUtc: string;
  encaminhadoEmUtc?: string | null;
  responsavelUsuarioId?: string | null;
  responsavelNome?: string | null;
  aprovadoEmUtc?: string | null;
  notaFechamento?: string | null;
  concluidoEmUtc?: string | null;
  validacaoConfirmada?: boolean | null;
  comentarioValidacao?: string | null;
  validadoEmUtc?: string | null;
  souSolicitante: boolean;
}

// Sugestão da IA a partir do relato falado — o usuário confere antes de abrir o chamado.
export interface ChamadoSugeridoSuporteIa {
  tipo: number;
  severidade: number;
  titulo: string;
  modulo: string | null;
  descricao: string;
}

export interface RelatoVozSuporteIa {
  transcricao: string;
  // null quando a classificação falhou: só a transcrição volta, para o usuário completar.
  sugestao: ChamadoSugeridoSuporteIa | null;
}

/**
 * Evento da resposta do SST IA. "delta" = pedaço de texto em geração (id = mensagem); "mensagem" =
 * texto final da mensagem id (substitui os deltas); "status" = pensando/consultando; "fim"; "erro".
 */
export interface EventoAgenteIa {
  tipo: 'delta' | 'mensagem' | 'status' | 'fim' | 'erro';
  id?: string | null;
  texto?: string | null;
}

/** Falha HTTP do SST IA; 404 = conversa expirada ou de outro usuário (abrir uma nova). */
export class ErroAgenteIa extends Error {
  readonly status: number;
  constructor(message: string, status: number) {
    super(message);
    this.status = status;
  }
}

export interface NovaSolicitacaoSuporteIa {
  tipo: number;
  severidadeInformada: number;
  titulo: string;
  descricao: string;
  modulo?: string | null;
  urlContexto?: string | null;
}

// Pop-up de novidades da versão (requisito do usuário, 18/09) — aparece uma vez por usuário, ao
// logar, com o que mudou desde o último acesso.
export const CategoriaNovidade = {
  Correcao: 1,
  Melhoria: 2,
  Novidade: 3,
} as const;

export interface NovidadeVersaoItem {
  id: string;
  categoria: number;
  descricao: string;
  antes?: string | null;
  agora?: string | null;
  ordem: number;
}

export interface NovidadeVersao {
  id: string;
  titulo: string;
  versao: string;
  dataPublicacao: string;
  itens: NovidadeVersaoItem[];
  nomeUsuario?: string | null;
}

export interface NovidadeVersaoItemInput {
  categoria: number;
  descricao: string;
  antes?: string | null;
  agora?: string | null;
}

export interface NovaNovidadeVersao {
  titulo: string;
  versao: string;
  dataPublicacao: string;
  itens: NovidadeVersaoItemInput[];
}

// Plano de integração do funcionário novo (especificação 21/10/2026, Módulo 1) — pop-up que aparece
// depois das Novidades para o Técnico de Segurança e o Administrador.
export type SituacaoPassoIntegracao = 'feito' | 'pendente' | 'agendado' | 'aguardando' | 'naoConfigurado' | 'emAndamento';
export type SituacaoItemKit = 'separado' | 'emFalta' | 'entregue';
// Pop-up de pendências automáticas por obra (03/11): recadastro facial e digitais (uma de cada mão).
export const TipoPendenciaAutomatica = {
  RecadastroFacial: 1,
  DigitaisIncompletas: 2,
} as const;
export type TipoPendenciaAutomatica = (typeof TipoPendenciaAutomatica)[keyof typeof TipoPendenciaAutomatica];
export const FrequenciaPendenciaAutomatica = {
  TodaEntrada: 1,
  UmaVezPorDia: 2,
} as const;
export type FrequenciaPendenciaAutomatica = (typeof FrequenciaPendenciaAutomatica)[keyof typeof FrequenciaPendenciaAutomatica];
export interface ConfiguracaoPendenciaAutomatica {
  tipo: TipoPendenciaAutomatica;
  ligada: boolean;
  frequencia: FrequenciaPendenciaAutomatica;
  podeFechar: boolean;
}
export interface ConfiguracaoPendenciaComTotal extends ConfiguracaoPendenciaAutomatica {
  totalPendentes: number;
}
export interface TrabalhadorPendente {
  trabalhadorId: string;
  nome: string;
  funcao: string;
  falta: string;
}
export interface ObraPendencia {
  obraId: string;
  obraNome: string;
  totalTrabalhadores: number;
  pendentes: TrabalhadorPendente[];
}
export interface PendenciaAutomatica {
  configuracao: ConfiguracaoPendenciaAutomatica;
  obras: ObraPendencia[];
}
export const MotivoPlanoIntegracao = {
  Admissao: 1,
  TrocaFuncao: 2,
  TransferenciaObra: 3,
} as const;
export type MotivoPlanoIntegracao = (typeof MotivoPlanoIntegracao)[keyof typeof MotivoPlanoIntegracao];
export interface PassoPlanoIntegracao {
  codigo: string;
  titulo: string;
  situacao: SituacaoPassoIntegracao;
  detalhe?: string | null;
  rota?: string | null;
  sessaoTreinamentoId?: string | null;
  dataTurma?: string | null;
  /** Com a integração em etapas ligada: atendimento em que o passo está. */
  integracaoAtendimentoId?: string | null;
}
export interface ItemKitEpi {
  catalogoEpiId: string;
  nome: string;
  tamanho?: string | null;
  situacao: SituacaoItemKit;
}
export interface PlanoIntegracao {
  id: string;
  trabalhadorId: string;
  nome: string;
  matricula?: string | null;
  funcao: string;
  obraId: string;
  obraNome: string;
  equipeNome?: string | null;
  dataAdmissao: string;
  temFoto: boolean;
  motivo: MotivoPlanoIntegracao;
  abertoEm: string;
  responsavelNome?: string | null;
  assumidoEm?: string | null;
  passosConcluidos: number;
  passos: PassoPlanoIntegracao[];
  kit: ItemKitEpi[];
}

// ---- Realizar integração em etapas (11/11/2026) ----
// Contrato de api/integracoes-atendimento (IntegracaoAtendimentoDtos.cs; docs/2026-11-11-realizar-integracao-
// contrato.md). Ordem fixa das etapas: NR-06, NR-12, NR-18, NR-35 e Ordem de Serviço (NR-01). Uma assinatura
// biométrica por curso e por pessoa (a presença da turma da etapa); a OS tem assinatura própria. Nesta API os
// enums saem como texto camelCase (não como número).
export type TipoEtapaIntegracao = 'nr06' | 'nr12' | 'nr18' | 'nr35' | 'ordemServico';
export type StatusIntegracaoAtendimento = 'emAndamento' | 'concluido' | 'cancelado';
export type StatusEtapaIntegracao = 'pendente' | 'emAndamento' | 'concluida' | 'pulada';

export interface BloqueioIntegracao {
  codigo: string;
  mensagem: string;
  rota?: string | null;
}

export interface AtendimentoEmAndamentoResumo {
  id: string;
  numero: string;
  status: StatusIntegracaoAtendimento;
  etapaAtualOrdem?: number | null;
}

export type SituacaoPessoaEtapaIntegracao = 'nestaIntegracao' | 'valido' | 'naoExigido';

export interface CandidatoIntegracao {
  trabalhadorId: string;
  nome: string;
  funcaoId: string;
  funcao: string;
  planoIntegracaoId?: string | null;
  temPlanoAberto: boolean;
  jaParticipa: boolean;
  /** Prévia das 5 etapas da pessoa, pela calculadora do servidor. */
  etapas?: { tipo: TipoEtapaIntegracao; ordem: number; situacao: SituacaoPessoaEtapaIntegracao; detalhe?: string | null }[];
}

export interface InstrutorIntegracao {
  trabalhadorId: string;
  nome: string;
  registro?: string | null;
  /** 16/11/2026: o instrutor precisa de digital ou facial cadastrada para assinar cada etapa. Ausente em servidor antigo. */
  temDigital?: boolean;
  temFacial?: boolean;
}

/** Segundos de espera das fotos automáticas: 1ª depois da abertura da etapa, 2ª depois da 1ª, 3ª depois da 2ª. */
export interface FotosAutomaticasIntegracao {
  primeiraAposSegundos: number;
  segundaAposSegundos: number;
  terceiraAposSegundos: number;
}

export interface ConfiguracaoIntegracao {
  habilitada: boolean;
  fotosAutomaticas: FotosAutomaticasIntegracao;
}

export interface EntradaIntegracao {
  habilitada: boolean;
  obraId: string;
  obraNome: string;
  atendimentoEmAndamento?: AtendimentoEmAndamentoResumo | null;
  podeIniciar: boolean;
  bloqueios: BloqueioIntegracao[];
  candidatos: CandidatoIntegracao[];
  instrutores: InstrutorIntegracao[];
  fotosAutomaticas?: FotosAutomaticasIntegracao;
}

export interface ParticipanteIntegracaoAtendimento {
  trabalhadorId: string;
  nome: string;
  funcaoId: string;
  funcao: string;
  planoIntegracaoId?: string | null;
  ordemServicoId?: string | null;
}

export interface PeriodoEtapaIntegracao {
  id: string;
  /** yyyy-MM-dd */
  data: string;
  /** HH:mm */
  inicio: string;
  /** HH:mm */
  fim: string;
  minutos: number;
  /** Lançado pelo sistema ao abrir a etapa (16/11/2026). Ajustar = remover este e lançar um manual. */
  automatico?: boolean;
}

export interface ParticipanteEtapaIntegracao {
  trabalhadorId: string;
  nome: string;
  /** A presença biométrica confirmada é a assinatura do certificado do curso. */
  presencaConfirmada: boolean;
  presencaEmUtc?: string | null;
  /** 'biometria' (digital) | 'reconhecimentoFacial' */
  metodo?: 'biometria' | 'reconhecimentoFacial' | string | null;
  temDigital: boolean;
  temFacial: boolean;
  /** Marcado pelo técnico: a pessoa não assinou o curso, não recebe certificado e sai da lista de presença. */
  naoAssinou?: boolean;
  motivoNaoAssinou?: string | null;
}

export interface EtapaIntegracao {
  id: string;
  ordem: number;
  tipo: TipoEtapaIntegracao;
  titulo: string;
  /** Conteúdo programático do curso (null na OS). */
  conteudo?: string | null;
  /** Ex.: "Vale para Pedreiro, Carpinteiro e Armador"; null quando é de todos. */
  aplicabilidade?: string | null;
  status: StatusEtapaIntegracao;
  cursoTreinamentoId?: string | null;
  /** Só existe com a etapa de curso em andamento ou concluída. */
  sessaoTreinamentoId?: string | null;
  /** Carga mínima em horas (0 = sem trava). */
  cargaMinimaHoras: number;
  /** Soma dos períodos lançados, em minutos. */
  cargaLancadaMinutos: number;
  iniciadaEmUtc?: string | null;
  concluidaEmUtc?: string | null;
  fotosRegistradas: number;
  fotosNecessarias: number;
  participantes: ParticipanteEtapaIntegracao[];
  periodos: PeriodoEtapaIntegracao[];
  /** Só na etapa em andamento: o que ainda impede o "Avançar" (texto do servidor). */
  faltas: string[];
  /** Mesma lista de `faltas`, na mesma ordem, com código estável (ver CODIGOS_PENDENCIA em helpers). */
  pendencias?: PendenciaEtapaIntegracao[];
  /** O instrutor assina cada etapa de curso por digital ou facial (16/11/2026). 'biometria' = digital. */
  instrutorAssinou?: boolean;
  instrutorAssinadoEmUtc?: string | null;
  instrutorMetodo?: 'biometria' | 'reconhecimentoFacial' | null;
  instrutorTemDigital?: boolean;
  instrutorTemFacial?: boolean;
}

export interface PendenciaEtapaIntegracao {
  codigo: string;
  texto: string;
}

export interface IntegracaoAtendimentoDetalhe {
  id: string;
  numero: string;
  obraId: string;
  obraNome: string;
  status: StatusIntegracaoAtendimento;
  etapaAtualOrdem?: number | null;
  iniciadaEmUtc: string;
  concluidaEmUtc?: string | null;
  responsavelUsuarioId?: string | null;
  /** Opcional: nome de quem iniciou, quando o servidor informar. */
  responsavelNome?: string | null;
  instrutorTrabalhadorId: string;
  instrutorNome?: string | null;
  versao: number;
  podeEditarParticipantes: boolean;
  participantes: ParticipanteIntegracaoAtendimento[];
  etapas: EtapaIntegracao[];
}

/** "naoEmitida" | "aguardandoFuncionario" | "aguardandoTecnico" | "assinada" | "pendente" (RH) | "bloqueada" (PGR/engenheiro, segura a conclusão) */
export type SituacaoOsIntegracao = 'naoEmitida' | 'aguardandoFuncionario' | 'aguardandoTecnico' | 'assinada' | 'pendente' | 'bloqueada';

export interface LinhaOsIntegracao {
  trabalhadorId: string;
  nome: string;
  funcao: string;
  situacao: SituacaoOsIntegracao;
  ordemServicoId?: string | null;
  numero?: string | null;
  assinadaEmUtc?: string | null;
  podeEmitir: boolean;
  pendencias: string[];
}

export interface PendenciaAgrupadaOs {
  tipo: string;
  titulo: string;
  quemResolve: string;
  trabalhadoresIds: string[];
  nomes: string[];
}

export interface OsIntegracao {
  integracaoId: string;
  etapaOsEmAndamento: boolean;
  totalPessoas: number;
  assinadas: number;
  pendentes: number;
  podeConcluir: boolean;
  pessoas: LinhaOsIntegracao[];
  pendenciasAgrupadas: PendenciaAgrupadaOs[];
}

export interface ResumoIntegracaoAtendimento {
  id: string;
  numero: string;
  obraNome: string;
  status: StatusIntegracaoAtendimento;
  etapaAtualOrdem?: number | null;
  etapaAtualTitulo?: string | null;
  participantes: number;
  iniciadaEmUtc: string;
  concluidaEmUtc?: string | null;
  responsavelNome?: string | null;
}

export interface RegistroIntegracaoRealizada {
  id: string;
  realizadaEmUtc: string;
  obraId: string;
  obraNome: string;
  tecnicoNome: string;
  funcaoNome?: string | null;
  numeroAtendimento: string;
}

// 05/11: localização do aparelho na presença por facial (campos do formulário). Nunca bloqueia.
async function anexarLocalizacaoPresenca(formData: FormData) {
  const localizacao = await obterLocalizacaoAssinatura();
  formData.append('LocalizacaoStatus', String(localizacao.status));
  if (localizacao.latitude != null) formData.append('Latitude', String(localizacao.latitude));
  if (localizacao.longitude != null) formData.append('Longitude', String(localizacao.longitude));
  if (localizacao.precisaoMetros != null) formData.append('PrecisaoMetros', String(localizacao.precisaoMetros));
}

// Contatos fixos da obra que recebem documentos + histórico de envios (09/12/2026).
export const PapelContatoObra = {
  Gestor: 1,
  Engenheiro: 2,
  Encarregado: 3,
  ClienteFiscal: 4,
  EngenheiroSeguranca: 5,
  TecnicoSeguranca: 6,
} as const;
export type PapelContatoObra = (typeof PapelContatoObra)[keyof typeof PapelContatoObra];
export const papelContatoObraLabel: Record<PapelContatoObra, string> = {
  1: 'Gestor da obra',
  2: 'Engenheiro de produção',
  3: 'Encarregado',
  4: 'Cliente / Fiscal',
  5: 'Engenheiro de segurança',
  6: 'Técnico de segurança',
};
export interface EtapaTrilha {
  enviadoEm: string;
  entregueEm: string | null;
  lidoEm: string | null;
  falhouEm: string | null;
  erro: string | null;
  abriuLinkEm: string | null;
  assinouEm: string | null;
}
export type SituacaoTrilha = 'assinado' | 'documento_assinado' | 'falhou' | 'abriu' | 'lido' | 'entregue' | 'enviado';
// Botão "Enviar para assinatura no WhatsApp" (10/12/2026).
export interface ContatoAssinaturaWhatsApp {
  id: string;
  nome: string;
  papel: string;
  telefoneFinal: string | null;
  podeReceber: boolean;
  motivo: string | null;
}

export interface ContatosAssinaturaWhatsApp {
  obraId: string;
  obra: string;
  whatsAppConfigurado: boolean;
  contatos: ContatoAssinaturaWhatsApp[];
}

export interface DestinatarioTrilha {
  rastreioId: string;
  usuarioId: string | null;
  nome: string;
  papel: string | null;
  telefoneFinal: string;
  etapas: EtapaTrilha;
  situacao: SituacaoTrilha;
}
export interface TrilhaAssinatura {
  entidadeTipo: string;
  entidadeId: string;
  documento: string | null;
  documentoAssinado: boolean;
  documentoFinalizadoEm: string | null;
  destinatarios: DestinatarioTrilha[];
  assinaturas: { nome: string; assinadoEm: string }[];
}
export interface SugestaoContatoObra {
  papel: PapelContatoObra;
  usuarioId: string;
  nome: string;
  email: string;
  cargo: string;
}
export const CanalPreferidoContato = { WhatsApp: 1, Email: 2, Ambos: 3 } as const;
export type CanalPreferidoContato = (typeof CanalPreferidoContato)[keyof typeof CanalPreferidoContato];
export const CanalEnvio = { Email: 1, WhatsApp: 2 } as const;
export type CanalEnvio = (typeof CanalEnvio)[keyof typeof CanalEnvio];
export const StatusEnvioDocumento = { Pendente: 1, Enviado: 2, Falhou: 3, Indisponivel: 4 } as const;
export type StatusEnvioDocumento = (typeof StatusEnvioDocumento)[keyof typeof StatusEnvioDocumento];

export interface ContatoObra {
  id: string;
  obraId: string;
  papel: PapelContatoObra;
  nome: string;
  cargo: string | null;
  whatsApp: string | null;
  email: string | null;
  recebeOcorrencias: boolean;
  recebeRelatorios: boolean;
  recebeDds: boolean;
  recebeInspecoes: boolean;
  canalPreferido: CanalPreferidoContato;
  substitutoNome: string | null;
  substitutoWhatsApp: string | null;
  substitutoEmail: string | null;
  consentimentoWhatsAppEm: string | null;
  consentimentoWhatsAppRegistradoPor: string | null;
}

export interface SalvarContatoObra {
  papel: PapelContatoObra;
  nome: string;
  cargo: string | null;
  whatsApp: string | null;
  email: string | null;
  recebeOcorrencias: boolean;
  recebeRelatorios: boolean;
  recebeDds: boolean;
  recebeInspecoes: boolean;
  canalPreferido: CanalPreferidoContato;
  substitutoNome: string | null;
  substitutoWhatsApp: string | null;
  substitutoEmail: string | null;
  consentimentoWhatsApp: boolean;
}

export interface EnvioDocumento {
  id: string;
  enviadoEmUtc: string;
  enviadoPorNome: string;
  destinatarioNome: string;
  papel: PapelContatoObra | null;
  destino: string;
  canal: CanalEnvio;
  status: StatusEnvioDocumento;
  erro: string | null;
}

export interface EnvioOcorrenciaPainel {
  podeEnviar: boolean;
  motivoBloqueio: string | null;
  obraNome: string;
  resumo: string;
  contatos: ContatoObra[];
  envios: EnvioDocumento[];
}

export const api = {
  fotos: {
    // Endereço por extenso do carimbo da foto (Azure Maps). Lista vazia quando o serviço está desligado.
    endereco: (latitude: number, longitude: number) =>
      request<{ linhas: string[] }>(`/api/fotos/endereco?latitude=${latitude}&longitude=${longitude}`),
  },
  catalogo: {
    atividades: (obraId?: string) =>
      request<CatalogoAtividade[]>(`/api/catalogo/atividades${obraId ? `?obraId=${obraId}` : ''}`),
    gerarApr: (dados: GerarDocumentoDaAtividade) =>
      request<{ id: string }>('/api/catalogo/apr', { method: 'POST', body: JSON.stringify(dados) }),
    gerarPt: (dados: GerarDocumentoDaAtividade) =>
      request<{ id: string }>('/api/catalogo/pt', { method: 'POST', body: JSON.stringify(dados) }),
  },
  obras: {
    listar: () => request<Obra[]>('/api/obras'),
    // Logomarca obrigatória no cadastro (decisão do usuário, 31/08) — a criação passa a ser
    // multipart/form-data (como o anexarLogo abaixo) em vez de JSON, para enviar obra + logo numa
    // única chamada, já que o backend agora exige o arquivo para finalizar o cadastro da obra.
    criar: async (obra: NovaObra, logo: File) => {
      const formData = new FormData();
      formData.append('Codigo', obra.codigo);
      formData.append('Nome', obra.nome);
      if (obra.cliente) formData.append('Cliente', obra.cliente);
      formData.append('Status', String(obra.status));
      if (obra.dataInicio) formData.append('DataInicio', obra.dataInicio);
      if (obra.dataPrevisaoTermino) formData.append('DataPrevisaoTermino', obra.dataPrevisaoTermino);
      if (obra.endereco) formData.append('Endereco', obra.endereco);
      if (obra.cidade) formData.append('Cidade', obra.cidade);
      if (obra.uf) formData.append('Uf', obra.uf);
      if (obra.cep) formData.append('Cep', obra.cep);
      if (obra.cnpj) formData.append('Cnpj', obra.cnpj);
      if (obra.cnae) formData.append('Cnae', obra.cnae);
      if (obra.grauRisco != null) formData.append('GrauRisco', String(obra.grauRisco));
      if (obra.cno) formData.append('Cno', obra.cno);
      formData.append('Logo', logo);
      const response = await fetch(`${API_BASE_URL}/api/obras`, {
        method: 'POST',
        headers: await montarHeadersAuth(),
        body: formData,
      });
      if (!response.ok) {
        const corpo = await response.text().catch(() => '');
        throw new Error(extrairMensagemErro(corpo, response.status, response.statusText));
      }
      return response.json() as Promise<{ id: string }>;
    },
    excluir: (id: string) => request<void>(`/api/obras/${id}`, { method: 'DELETE' }),
    atualizarMetodosAssinatura: (id: string, metodos: { biometria: boolean; reconhecimentoFacial: boolean }) =>
      request<void>(`/api/obras/${id}/metodos-assinatura`, { method: 'PUT', body: JSON.stringify(metodos) }),
    atualizar: (id: string, obra: NovaObra & { dataTerminoReal?: string | null }) =>
      request<void>(`/api/obras/${id}`, {
        method: 'PUT',
        body: JSON.stringify({
          id,
          codigo: obra.codigo,
          nome: obra.nome,
          cliente: obra.cliente || null,
          status: obra.status,
          dataInicio: obra.dataInicio || null,
          dataPrevisaoTermino: obra.dataPrevisaoTermino || null,
          dataTerminoReal: obra.dataTerminoReal || null,
          endereco: obra.endereco || null,
          cidade: obra.cidade || null,
          uf: obra.uf || null,
          cep: obra.cep || null,
          cnpj: obra.cnpj || null,
          cnae: obra.cnae || null,
          grauRisco: obra.grauRisco ?? null,
          cno: obra.cno ?? null,
        }),
      }),
    listarParalisacoes: (id: string) => request<ParalisacaoObra[]>(`/api/obras/${id}/paralisacoes`),
    paralisar: (id: string, dados: NovaParalisacaoObra) =>
      request<ParalisacaoObra>(`/api/obras/${id}/paralisacoes`, { method: 'POST', body: JSON.stringify(dados) }),
    retomar: (id: string, dados: RetomadaObra = {}) =>
      request<ParalisacaoObra>(`/api/obras/${id}/paralisacoes/retomar`, { method: 'POST', body: JSON.stringify(dados) }),
    atualizarParalisacao: (id: string, paralisacaoId: string, dados: AtualizacaoParalisacaoObra) =>
      request<ParalisacaoObra>(`/api/obras/${id}/paralisacoes/${paralisacaoId}`, { method: 'PUT', body: JSON.stringify(dados) }),
    excluirParalisacao: (id: string, paralisacaoId: string) =>
      request<void>(`/api/obras/${id}/paralisacoes/${paralisacaoId}`, { method: 'DELETE' }),
    anexarLogo: async (id: string, arquivo: File) => {
      const formData = new FormData();
      formData.append('Logo', arquivo);
      const response = await fetch(`${API_BASE_URL}/api/obras/${id}/logo`, {
        method: 'POST',
        headers: await montarHeadersAuth(),
        body: formData,
      });
      if (!response.ok) {
        const corpo = await response.text().catch(() => '');
        throw new Error(extrairMensagemErro(corpo, response.status, response.statusText));
      }
    },
    baixarLogo: async (id: string) => {
      const response = await fetch(`${API_BASE_URL}/api/obras/${id}/logo`, { headers: await montarHeadersAuth() });
      if (!response.ok) {
        const corpo = await response.text().catch(() => '');
        throw new Error(extrairMensagemErro(corpo, response.status, response.statusText));
      }
      return response.blob();
    },
  },
  trabalhadores: {
    liberacao: (obraId?: string) =>
      request<LiberacaoTrabalho>(`/api/trabalhadores/liberacao${obraId ? `?obraId=${obraId}` : ''}`),
    listar: (obraId?: string) =>
      request<Trabalhador[]>(`/api/trabalhadores${obraId ? `?obraId=${obraId}` : ''}`),
    criar: (trabalhador: NovoTrabalhador) =>
      request<{ id: string }>('/api/trabalhadores', { method: 'POST', body: JSON.stringify(trabalhador) }),
    excluir: (id: string) => request<void>(`/api/trabalhadores/${id}`, { method: 'DELETE' }),
    enviarFoto: async (id: string, arquivo: File) => {
      const formData = new FormData();
      formData.append('Foto', arquivo);
      const response = await fetch(`${API_BASE_URL}/api/trabalhadores/${id}/foto`, {
        method: 'POST',
        headers: await montarHeadersAuth(),
        body: formData,
      });
      if (!response.ok) {
        const corpo = await response.text().catch(() => '');
        throw new Error(extrairMensagemErro(corpo, response.status, response.statusText));
      }
    },
    baixarFoto: async (id: string) => {
      const response = await fetch(`${API_BASE_URL}/api/trabalhadores/${id}/foto`, {
        headers: await montarHeadersAuth(),
      });
      if (!response.ok) {
        const corpo = await response.text().catch(() => '');
        throw new Error(extrairMensagemErro(corpo, response.status, response.statusText));
      }
      return response.blob();
    },
    listarFotosCadastroFacial: (id: string) =>
      request<FotoCadastroFacial[]>(`/api/trabalhadores/${id}/assinatura/facial/fotos`),
    baixarFotoCadastroFacial: async (id: string, fotoId: string) => {
      const response = await fetch(`${API_BASE_URL}/api/trabalhadores/${id}/assinatura/facial/fotos/${fotoId}`, {
        headers: await montarHeadersAuth(),
      });
      if (!response.ok) {
        const corpo = await response.text().catch(() => '');
        throw new Error(extrairMensagemErro(corpo, response.status, response.statusText));
      }
      return response.blob();
    },
    registrarTermoAceiteAssinatura: (id: string) =>
      request<void>(`/api/trabalhadores/${id}/assinatura/termo-aceite`, { method: 'POST' }),
    registrarConsentimentoBiometria: (id: string) =>
      request<void>(`/api/trabalhadores/${id}/assinatura/consentimento-biometria`, { method: 'POST' }),
    // LGPD: retira o consentimento; o servidor desativa a digital e o facial do trabalhador.
    revogarConsentimentoBiometria: (id: string, motivo: string) =>
      request<void>(`/api/trabalhadores/${id}/assinatura/consentimento-biometria/revogar`, {
        method: 'POST',
        body: JSON.stringify({ motivo }),
      }),
    // Funcionários com 3 ou mais falhas de reconhecimento facial em 30 dias contra o cadastro atual.
    listarFalhasReconhecimentoFacial: (dias: number, obraId?: string) =>
      request<FalhaReconhecimentoFacial[]>(
        `/api/trabalhadores/falhas-reconhecimento-facial?dias=${dias}${obraId ? `&obraId=${obraId}` : ''}`,
      ),
    listarCadastrosFaciaisFracos: (obraId?: string) =>
      request<CadastroFacialFraco[]>(`/api/trabalhadores/cadastros-faciais-fracos${obraId ? `?obraId=${obraId}` : ''}`),
    obterStatusCadastroBiometrico: (id: string) =>
      request<StatusCadastroBiometrico>(`/api/trabalhadores/${id}/assinatura/status-cadastro`),
    listarParticipacoesDds: (id: string) =>
      request<ParticipacaoDds[]>(`/api/trabalhadores/${id}/participacoes-dds`),
    obterPerfilCompleto: (id: string) =>
      request<PerfilCompletoTrabalhador>(`/api/trabalhadores/${id}/perfil-completo`),
    baixarRelatorioFiscalizacao: async (id: string) => {
      const response = await fetch(`${API_BASE_URL}/api/trabalhadores/${id}/relatorio-pdf`, { headers: await montarHeadersAuth() });
      if (!response.ok) {
        const corpo = await response.text().catch(() => '');
        throw new Error(extrairMensagemErro(corpo, response.status, response.statusText));
      }
      return response.blob();
    },
    baixarDossie: async (id: string) => {
      const response = await fetch(`${API_BASE_URL}/api/trabalhadores/${id}/dossie-pdf`, { headers: await montarHeadersAuth() });
      if (!response.ok) {
        const corpo = await response.text().catch(() => '');
        throw new Error(extrairMensagemErro(corpo, response.status, response.statusText));
      }
      return response.blob();
    },
    // Cadastro de digital via agente local (Futronic FS80H) — templateBruto vem em base64 do
    // agente (fetch local a /api/capturar-bruto); o backend criptografa antes de persistir.
    cadastrarBiometriaLocal: (id: string, templateBrutoBase64: string, imagemCadastroBase64?: string | null, dedo?: DedoBiometria) =>
      request<void>(`/api/trabalhadores/${id}/assinatura/biometria-local/cadastro`, {
        method: 'POST',
        body: JSON.stringify({
          templateBruto: templateBrutoBase64,
          imagemCadastro: imagemCadastroBase64 ?? null,
          dedo: dedo ?? null,
        }),
      }),
    // Cadastro de reconhecimento facial (Azure Face API) — multipart, não passa por request<T>
    // (que sempre força Content-Type: application/json, incompatível com FormData) nem pelo motor
    // de sincronização offline (cadastro é ação administrativa, sempre com internet).
    cadastrarFacial: async (id: string, foto: File): Promise<void> => {
      const formData = new FormData();
      formData.append('foto', foto);
      anexarDadosFoto(formData, foto);
      const response = await fetch(`${API_BASE_URL}/api/trabalhadores/${id}/assinatura/facial/cadastro`, {
        method: 'POST',
        headers: await montarHeadersAuth(),
        body: formData,
      });
      if (!response.ok) {
        const corpo = await response.text().catch(() => '');
        throw new Error(`${response.status} ${response.statusText}: ${corpo}`);
      }
    },
    // Só Administrador (o backend recusa os demais): apaga a foto e o cadastro no Azure Face para o
    // trabalhador poder capturar uma foto nova. O motivo é obrigatório e fica na trilha de auditoria.
    refazerCadastroFacial: (id: string, motivo: string) =>
      request<void>(`/api/trabalhadores/${id}/assinatura/facial/refazer`, { method: 'POST', body: JSON.stringify({ motivo }) }),
    // Carga inicial única do cadastro do G-RH (Integração G-RH) — a atualização contínua depois
    // disso é automática, via evento de Service Bus; não faz sentido rodar isto repetidamente.
    importarGrh: () =>
      request<ImportarColaboradoresGrhResultado>('/api/trabalhadores/importar-grh', { method: 'POST' }),
    listarTamanhosUniforme: (id: string) => request<TamanhoUniformeTrabalhador[]>(`/api/trabalhadores/${id}/uniformes`),
    definirTamanhosUniforme: (id: string, itens: ItemTamanhoUniforme[]) =>
      request<void>(`/api/trabalhadores/${id}/uniformes`, { method: 'PUT', body: JSON.stringify({ itens }) }),
  },
  dispositivosAgente: {
    listar: (obraId?: string) =>
      request<DispositivoAgente[]>(`/api/dispositivos-agente${obraId ? `?obraId=${obraId}` : ''}`),
    registrar: (obraId: string, nome: string) =>
      request<RegistroDispositivoAgente>('/api/dispositivos-agente', {
        method: 'POST',
        body: JSON.stringify({ obraId, nome }),
      }),
    revogar: (id: string) => request<void>(`/api/dispositivos-agente/${id}`, { method: 'DELETE' }),
    // Desafio de uso único para cada leitura de digital (o agente o assina junto com o resultado).
    emitirDesafio: async (id: string) =>
      (await request<{ desafio: string }>(`/api/dispositivos-agente/${id}/desafios`, { method: 'POST' })).desafio,
  },
  funcoes: {
    listar: () => request<Funcao[]>('/api/funcoes'),
    criar: (funcao: NovaFuncao) =>
      request<{ id: string }>('/api/funcoes', { method: 'POST', body: JSON.stringify(funcao) }),
    excluir: (id: string) => request<void>(`/api/funcoes/${id}`, { method: 'DELETE' }),
    listarDuplicadas: () => request<GrupoFuncaoDuplicada[]>('/api/funcoes/duplicadas'),
    mesclarDuplicada: (funcaoManterId: string, funcaoRemoverId: string) =>
      request<void>('/api/funcoes/duplicadas/mesclar', {
        method: 'POST',
        body: JSON.stringify({ funcaoManterId, funcaoRemoverId }),
      }),
    listarOrfas: () => request<FuncaoOrfa[]>('/api/funcoes/orfas'),
    excluirOrfas: (funcaoIds: string[]) =>
      request<{ quantidadeExcluida: number }>('/api/funcoes/orfas/excluir', {
        method: 'POST',
        body: JSON.stringify({ funcaoIds }),
      }),
    listarInativasComTrabalhador: () =>
      request<FuncaoInativaComTrabalhador[]>('/api/funcoes/inativas-com-trabalhador'),
    reativar: (id: string) => request<void>(`/api/funcoes/${id}/reativar`, { method: 'POST' }),
    listarSemTrabalhador: () => request<FuncaoSemTrabalhador[]>('/api/funcoes/sem-trabalhador'),
    // Sugestão do padrão AAHBRANT de cor do capacete por função; nada é salvo aqui.
    // Altera os dados da função; corCapacete é opcional no servidor (ausente = não muda).
    atualizarCorCapacete: (funcao: Funcao, cor: number) =>
      request<void>(`/api/funcoes/${funcao.id}`, {
        method: 'PUT',
        body: JSON.stringify({
          id: funcao.id,
          nome: funcao.nome,
          cboCodigo: funcao.cboCodigo ?? null,
          descricao: funcao.descricao ?? null,
          corCapacete: cor,
        }),
      }),
    listarSugestoesCorCapacete: () => request<SugestaoCorCapaceteApi[]>('/api/funcoes/cor-capacete/sugestoes'),
    // Grava a cor escolhida nas funções informadas (204).
    aplicarCorCapacete: (itens: { funcaoId: string; cor: number }[]) =>
      request<void>('/api/funcoes/cor-capacete/aplicar', { method: 'POST', body: JSON.stringify(itens) }),
    // Com obraId: a matriz que vale para a obra (a dela, ou a antiga enquanto ela não tiver a própria).
    listarEpis: (funcaoId: string, obraId?: string) =>
      request<CatalogoEpi[]>(`/api/funcoes/${funcaoId}/epis${obraId ? `?obraId=${encodeURIComponent(obraId)}` : ''}`),
    definirEpis: (funcaoId: string, catalogoEpiIds: string[], obraId?: string) =>
      request<void>(`/api/funcoes/${funcaoId}/epis`, {
        method: 'PUT',
        body: JSON.stringify({ catalogoEpiIds, obraId: obraId || null }),
      }),
    // Capacetes sugeridos pela cor da função, para o técnico/engenheiro de segurança aprovar ou recusar (por obra).
    listarCapacetesSugeridos: (obraId: string) =>
      request<CapaceteSugerido[]>(`/api/funcoes/capacetes-sugeridos?obraId=${encodeURIComponent(obraId)}`),
    aprovarCapaceteSugerido: (funcaoId: string, obraId: string, catalogoEpiId: string) =>
      request<void>(`/api/funcoes/${funcaoId}/capacete-sugerido/aprovar`, {
        method: 'POST',
        body: JSON.stringify({ obraId, catalogoEpiId }),
      }),
    recusarCapaceteSugerido: (funcaoId: string, obraId: string, catalogoEpiId: string) =>
      request<void>(`/api/funcoes/${funcaoId}/capacete-sugerido/recusar`, {
        method: 'POST',
        body: JSON.stringify({ obraId, catalogoEpiId }),
      }),
    listarTreinamentosObrigatorios: (funcaoId: string) =>
      request<CursoTreinamento[]>(`/api/funcoes/${funcaoId}/treinamentos-obrigatorios`),
    definirTreinamentosObrigatorios: (funcaoId: string, cursoTreinamentoIds: string[]) =>
      request<void>(`/api/funcoes/${funcaoId}/treinamentos-obrigatorios`, {
        method: 'PUT',
        body: JSON.stringify({ cursoTreinamentoIds }),
      }),
    listarUniformes: (funcaoId: string) => request<CatalogoUniforme[]>(`/api/funcoes/${funcaoId}/uniformes`),
    definirUniformes: (funcaoId: string, catalogoUniformeIds: string[]) =>
      request<void>(`/api/funcoes/${funcaoId}/uniformes`, {
        method: 'PUT',
        body: JSON.stringify({ catalogoUniformeIds }),
      }),
    listarEpcs: (funcaoId: string) => request<CatalogoEpc[]>(`/api/funcoes/${funcaoId}/epcs`),
    definirEpcs: (funcaoId: string, catalogoEpcIds: string[]) =>
      request<void>(`/api/funcoes/${funcaoId}/epcs`, {
        method: 'PUT',
        body: JSON.stringify({ catalogoEpcIds }),
      }),
  },
  setores: {
    listar: (obraId?: string) => request<Setor[]>(`/api/setores${obraId ? `?obraId=${obraId}` : ''}`),
    criar: (setor: NovoSetor) =>
      request<{ id: string }>('/api/setores', { method: 'POST', body: JSON.stringify(setor) }),
    excluir: (id: string) => request<void>(`/api/setores/${id}`, { method: 'DELETE' }),
  },
  equipes: {
    listar: (params?: { obraId?: string; setorId?: string }) => {
      const query = new URLSearchParams();
      if (params?.obraId) query.set('obraId', params.obraId);
      if (params?.setorId) query.set('setorId', params.setorId);
      const qs = query.toString();
      return request<Equipe[]>(`/api/equipes${qs ? `?${qs}` : ''}`);
    },
    criar: (equipe: NovaEquipe) =>
      request<{ id: string }>('/api/equipes', { method: 'POST', body: JSON.stringify(equipe) }),
    criarComMembros: (equipe: NovaEquipeComMembros) =>
      request<{ id: string }>('/api/equipes/com-membros', { method: 'POST', body: JSON.stringify(equipe) }),
    excluir: (id: string) => request<void>(`/api/equipes/${id}`, { method: 'DELETE' }),
  },
  asos: {
    listar: (trabalhadorId?: string, obraId?: string) => {
      const params = new URLSearchParams();
      if (trabalhadorId) params.set('trabalhadorId', trabalhadorId);
      if (obraId) params.set('obraId', obraId);
      const query = params.toString();
      return request<Aso[]>(`/api/asos${query ? `?${query}` : ''}`);
    },
    obterPorId: (id: string) => request<Aso>(`/api/asos/${id}`),
    criar: (aso: NovoAso) => request<{ id: string }>('/api/asos', { method: 'POST', body: JSON.stringify(aso) }),
    atualizar: (aso: Aso) => request<void>(`/api/asos/${aso.id}`, { method: 'PUT', body: JSON.stringify(aso) }),
    excluir: (id: string) => request<void>(`/api/asos/${id}`, { method: 'DELETE' }),
    importarGrh: () => request<ImportarAsoGrhResultado>('/api/asos/importar-grh', { method: 'POST' }),
    // PDF/foto do ASO (23/10/2026). Reenviar substitui.
    anexarArquivo: (id: string, arquivo: File) => {
      const formData = new FormData();
      formData.append('Arquivo', arquivo);
      return enviarFormulario<{ id: string }>(`/api/asos/${id}/arquivo`, formData);
    },
  },
  examesComplementares: {
    listar: (trabalhadorId?: string) =>
      request<ExameComplementar[]>(`/api/examescomplementares${trabalhadorId ? `?trabalhadorId=${trabalhadorId}` : ''}`),
    obterPorId: (id: string) => request<ExameComplementar>(`/api/examescomplementares/${id}`),
    criar: (exame: NovoExameComplementar) =>
      request<{ id: string }>('/api/examescomplementares', { method: 'POST', body: JSON.stringify(exame) }),
    atualizar: (exame: AtualizarExameComplementarPayload) =>
      request<void>(`/api/examescomplementares/${exame.id}`, { method: 'PUT', body: JSON.stringify(exame) }),
    excluir: (id: string) => request<void>(`/api/examescomplementares/${id}`, { method: 'DELETE' }),
  },
  aptidoes: {
    listar: (trabalhadorId?: string) =>
      request<Aptidao[]>(`/api/aptidoes${trabalhadorId ? `?trabalhadorId=${trabalhadorId}` : ''}`),
    obterPorId: (id: string) => request<Aptidao>(`/api/aptidoes/${id}`),
    criar: (aptidao: NovaAptidao) =>
      request<{ id: string }>('/api/aptidoes', { method: 'POST', body: JSON.stringify(aptidao) }),
    atualizar: (aptidao: AtualizarAptidaoPayload) =>
      request<void>(`/api/aptidoes/${aptidao.id}`, { method: 'PUT', body: JSON.stringify(aptidao) }),
    excluir: (id: string) => request<void>(`/api/aptidoes/${id}`, { method: 'DELETE' }),
  },
  estruturaSst: {
    listarGhes: (obraId: string) => request<Ghe[]>(`/api/obras/${obraId}/ghes`),
    obterMatrizAtividadesFuncao: (obraId: string, gheId: string) =>
      request<MatrizAtividadesFuncao>(`/api/obras/${obraId}/ghes/${gheId}/atividades-funcao`),
    sugerirAtividadesFuncaoComIa: (obraId: string, gheId: string) =>
      request<ResultadoSugestaoAtividadesFuncao>(`/api/obras/${obraId}/ghes/${gheId}/atividades-funcao/sugerir-com-ia`, { method: 'POST' }),
    decidirAtividadesFuncao: (obraId: string, itens: { atividadeId: string; funcaoId: string; executa: boolean }[]) =>
      request<{ decididos: number }>(`/api/obras/${obraId}/atividades-funcao/decidir`, { method: 'POST', body: JSON.stringify({ itens }) }),
    listarExamesFuncao: (obraId: string, funcaoId?: string) =>
      request<ExameFuncaoObra[]>(`/api/obras/${obraId}/exames-funcao${funcaoId ? `?funcaoId=${funcaoId}` : ''}`),
  },
  pcmsos: {
    listarRevisoes: (id: string) => request<PcmsoRevisao[]>(`/api/pcmsos/${id}/revisoes`),
    novaRevisao: (id: string, dados: DadosNovaRevisao) =>
      enviarFormulario<{ id: string }>(`/api/pcmsos/${id}/revisoes`, formularioNovaRevisao(id, dados)),
    obterDocumentoRevisao: (revisaoId: string) => baixarBlobOuNulo(`/api/pcmsos/revisoes/${revisaoId}/documento`),
    listar: (obraId?: string) => request<Pcmso[]>(`/api/pcmsos${obraId ? `?obraId=${obraId}` : ''}`),
    obterPorId: (id: string) => request<Pcmso>(`/api/pcmsos/${id}`),
    criar: (pcmso: NovoPcmso) => request<{ id: string }>('/api/pcmsos', { method: 'POST', body: JSON.stringify(pcmso) }),
    atualizar: (id: string, pcmso: AtualizarPcmsoPayload) =>
      request<void>(`/api/pcmsos/${id}`, { method: 'PUT', body: JSON.stringify({ ...pcmso, id }) }),
    excluir: (id: string) => request<void>(`/api/pcmsos/${id}`, { method: 'DELETE' }),
    obterDocumento: async (id: string): Promise<Blob | null> => {
      const response = await fetch(`${API_BASE_URL}/api/pcmsos/${id}/documento`, {
        headers: await montarHeadersAuth(),
      });
      if (response.status === 404) return null;
      if (!response.ok) {
        const corpo = await response.text().catch(() => '');
        throw new Error(extrairMensagemErro(corpo, response.status, response.statusText));
      }
      return response.blob();
    },
    enviarDocumento: async (id: string, arquivo: File) => {
      const formData = new FormData();
      formData.append('Arquivo', arquivo);
      const response = await fetch(`${API_BASE_URL}/api/pcmsos/${id}/documento`, {
        method: 'POST',
        headers: await montarHeadersAuth(),
        body: formData,
      });
      if (!response.ok) {
        const corpo = await response.text().catch(() => '');
        throw new Error(extrairMensagemErro(corpo, response.status, response.statusText));
      }
    },
  },
  cursosTreinamento: {
    listar: () => request<CursoTreinamento[]>('/api/cursostreinamento'),
    criar: (curso: NovoCursoTreinamento) =>
      request<{ id: string }>('/api/cursostreinamento', { method: 'POST', body: JSON.stringify(curso) }),
    atualizar: (id: string, curso: CursoTreinamento) =>
      request<void>(`/api/cursostreinamento/${id}`, { method: 'PUT', body: JSON.stringify(curso) }),
    excluir: (id: string) => request<void>(`/api/cursostreinamento/${id}`, { method: 'DELETE' }),
    nr06SemMarcador: () => request<CursoNr6SemMarcador[]>('/api/cursostreinamento/nr06-sem-marcador'),
    // Card "Aptidão por treinamento" do Início: por curso exigido na matriz de funções.
    aptidao: (obraId?: string) =>
      request<AptidaoCurso[]>(`/api/cursostreinamento/aptidao${obraId ? `?obraId=${obraId}` : ''}`),
    padroesNr: () => request<PadraoNr[]>('/api/cursostreinamento/padroes-nr'),
  },
  escopoPcmso: {
    obter: (obraId: string) => request<EscopoPcmso>(`/api/escopo-pcmso/obras/${obraId}`),
    pdf: (obraId: string) => baixarArquivoRelatorio(`/api/escopo-pcmso/obras/${obraId}/pdf`),
    impactoPgr: (obraId: string) => request<ImpactoPcmsoObra>(`/api/escopo-pcmso/obras/${obraId}/impacto-pgr`),
    situacoesImpactoPgr: () => request<SituacoesImpactoPcmso>('/api/escopo-pcmso/impactos-pgr'),
    gerarParecerIa: (impactoId: string) => request<ImpactoPcmso>(`/api/escopo-pcmso/impactos-pgr/${impactoId}/parecer-ia`, { method: 'POST' }),
    // Só o Engenheiro de Segurança; a justificativa é obrigatória.
    confirmarSemImpacto: (impactoId: string, justificativa: string) =>
      request<void>(`/api/escopo-pcmso/impactos-pgr/${impactoId}/confirmar-sem-impacto`, { method: 'POST', body: JSON.stringify({ justificativa }) }),
    enviarMudancas: (impactoId: string, emailMedico: string, nomeMedico?: string, mensagem?: string) =>
      request<void>(`/api/escopo-pcmso/impactos-pgr/${impactoId}/enviar`, {
        method: 'POST',
        body: JSON.stringify({ emailMedico, nomeMedico: nomeMedico || null, mensagem: mensagem || null }),
      }),
    // Só funções e riscos do PGR vigente; exames e médico ficam em branco. O servidor recusa se já houver PCMSO ativo na obra.
    criarRascunho: (obraId: string) => request<{ id: string }>(`/api/escopo-pcmso/obras/${obraId}/rascunho`, { method: 'POST' }),
    enviar: (obraId: string, emailMedico: string, nomeMedico?: string, mensagem?: string) =>
      request<void>(`/api/escopo-pcmso/obras/${obraId}/enviar`, {
        method: 'POST',
        body: JSON.stringify({ emailMedico, nomeMedico: nomeMedico || null, mensagem: mensagem || null }),
      }),
  },
  cursosObrigatorios: {
    listar: (obraId: string) => request<CursosObrigatoriosObra>(`/api/cursos-obrigatorios/obras/${obraId}`),
    gerar: (obraId: string) =>
      request<ResultadoGeracaoCursosObrigatorios>(`/api/cursos-obrigatorios/obras/${obraId}/gerar`, { method: 'POST' }),
    aprovarSugestoes: (obraId: string) =>
      request<{ aprovados: number }>(`/api/cursos-obrigatorios/obras/${obraId}/aprovar-sugestoes`, { method: 'POST' }),
    adicionar: (obraId: string, funcaoId: string, cursoTreinamentoId: string) =>
      request<{ id: string }>(`/api/cursos-obrigatorios/obras/${obraId}`, {
        method: 'POST',
        body: JSON.stringify({ funcaoId, cursoTreinamentoId }),
      }),
    decidir: (id: string, aprovar: boolean, justificativa?: string) =>
      request<void>(`/api/cursos-obrigatorios/${id}/decidir`, {
        method: 'POST',
        body: JSON.stringify({ aprovar, justificativa: justificativa ?? null }),
      }),
    regras: () => request<RegraCursoObrigatorio[]>('/api/cursos-obrigatorios/regras'),
    salvarRegra: (regra: SalvarRegraCursoObrigatorio) =>
      request<{ id: string }>('/api/cursos-obrigatorios/regras', { method: 'POST', body: JSON.stringify(regra) }),
    simularRegra: (regra: SalvarRegraCursoObrigatorio) =>
      request<SimulacaoRegraCursoObrigatorio>('/api/cursos-obrigatorios/regras/simular', {
        method: 'POST',
        body: JSON.stringify(regra),
      }),
    perigosPadrao: () => request<string[]>('/api/cursos-obrigatorios/regras/perigos-padrao'),
  },
  treinamentos: {
    listar: (trabalhadorId?: string, obraId?: string) => {
      const params = new URLSearchParams();
      if (trabalhadorId) params.set('trabalhadorId', trabalhadorId);
      if (obraId) params.set('obraId', obraId);
      const query = params.toString();
      return request<Treinamento[]>(`/api/treinamentos${query ? `?${query}` : ''}`);
    },
    obterPorId: (id: string) => request<Treinamento>(`/api/treinamentos/${id}`),
    criar: (treinamento: NovoTreinamento) =>
      request<{ id: string }>('/api/treinamentos', { method: 'POST', body: JSON.stringify(treinamento) }),
    atualizar: (treinamento: AtualizarTreinamento) =>
      request<void>(`/api/treinamentos/${treinamento.id}`, { method: 'PUT', body: JSON.stringify(treinamento) }),
    excluir: (id: string) => request<void>(`/api/treinamentos/${id}`, { method: 'DELETE' }),
    baixarCertificado: async (id: string) => {
      const response = await fetch(`${API_BASE_URL}/api/treinamentos/${id}/certificado/pdf`, {
        headers: await montarHeadersAuth(),
      });
      if (!response.ok) {
        const corpo = await response.text().catch(() => '');
        throw new Error(extrairMensagemErro(corpo, response.status, response.statusText));
      }
      return response.blob();
    },
    listarCertificados: (filtros?: { obraId?: string; cursoTreinamentoId?: string; trabalhadorId?: string }) => {
      const params = new URLSearchParams();
      if (filtros?.obraId) params.set('obraId', filtros.obraId);
      if (filtros?.cursoTreinamentoId) params.set('cursoTreinamentoId', filtros.cursoTreinamentoId);
      if (filtros?.trabalhadorId) params.set('trabalhadorId', filtros.trabalhadorId);
      const query = params.toString();
      return request<CertificadoTreinamento[]>(`/api/treinamentos/certificados${query ? `?${query}` : ''}`);
    },
    // Certificado digitalizado do lançamento retroativo (22/09): PDF original ou foto do papel.
    // Reenviar substitui o anterior — é o caminho quando a primeira foto sai ilegível.
    anexarArquivoCertificado: async (id: string, arquivo: File, rotacao = 0) => {
      const formData = new FormData();
      formData.append('arquivo', arquivo);
      if (rotacao) formData.append('rotacao', String(rotacao));
      const authHeaders = await montarHeadersAuth();
      return syncMutateMultipart<{ id: string }>(`/api/treinamentos/${id}/certificado/arquivo`, formData, authHeaders);
    },
    baixarArquivoCertificado: async (id: string) => {
      const authHeaders = await montarHeadersAuth();
      return syncFetchBlob(`/api/treinamentos/${id}/certificado/arquivo`, authHeaders);
    },
    removerArquivoCertificado: (id: string) =>
      request<void>(`/api/treinamentos/${id}/certificado/arquivo`, { method: 'DELETE' }),
    // IA lê o certificado e diz quanto girar (07/11/2026). Nada é gravado.
    lerCertificado: async (trabalhadorId: string, arquivo: File) => {
      const formData = new FormData();
      formData.append('arquivo', arquivo);
      formData.append('trabalhadorId', trabalhadorId);
      const authHeaders = await montarHeadersAuth();
      return syncMutateMultipart<CertificadoLido>('/api/treinamentos/certificado/ler', formData, authHeaders);
    },
    // Endireita um certificado já anexado. Devolve os graus girados (0 = já estava em pé).
    corrigirArquivoCertificado: (id: string) =>
      request<{ rotacao: number }>(`/api/treinamentos/${id}/certificado/arquivo/corrigir`, { method: 'POST' }),
    // Certificados sem número (18/12/2026): a IA relê o arquivo e sugere; o número só grava ao confirmar.
    // Leitura sem o cache offline: depois de confirmar, a lista precisa vir atualizada na hora.
    certificadosSemNumero: (obraId?: string) =>
      requestOnline<CertificadosSemNumero>(`/api/treinamentos/certificados-sem-numero${obraId ? `?obraId=${obraId}` : ''}`),
    resumoCertificadosSemNumero: () =>
      requestOnline<ResumoCertificadosSemNumero>('/api/treinamentos/certificados-sem-numero/resumo'),
    lerNumeroCertificado: (id: string) =>
      requestOnline<LeituraNumeroCertificado | undefined>(`/api/treinamentos/${id}/certificado/numero/ler`, { method: 'POST' }),
    confirmarNumerosCertificado: (itens: { treinamentoId: string; numero: string }[]) =>
      requestOnline<{ gravados: number }>('/api/treinamentos/certificados-sem-numero/confirmar', {
        method: 'POST',
        body: JSON.stringify({ itens }),
      }),
    deixarCertificadoSemNumero: (id: string) =>
      requestOnline<void>(`/api/treinamentos/${id}/certificado/numero/deixar-sem`, { method: 'POST' }),
    definirReleituraAutomatica: (ligada: boolean) =>
      requestOnline<void>('/api/treinamentos/certificados-sem-numero/releitura-automatica', {
        method: 'PUT',
        body: JSON.stringify({ ligada }),
      }),
  },
  termosCompromissoEpi: {
    obter: (trabalhadorId: string) => request<TermoCompromissoEpi>(`/api/termoscompromissoepi/${trabalhadorId}`),
    // Registra que o funcionário já assinou o termo em papel. dataAssinaturaPapel em yyyy-MM-dd;
    // foto/PDF do papel é opcional.
    registrarManual: async (trabalhadorId: string, dataAssinaturaPapel: string, observacao: string, arquivo?: File | null) => {
      const formData = new FormData();
      formData.append('dataAssinaturaPapel', dataAssinaturaPapel);
      if (observacao.trim()) formData.append('observacao', observacao.trim());
      if (arquivo) formData.append('arquivo', arquivo);
      const authHeaders = await montarHeadersAuth();
      return syncMutateMultipart<{ id: string }>(`/api/termoscompromissoepi/${trabalhadorId}/manual`, formData, authHeaders);
    },
    baixarArquivoManual: async (trabalhadorId: string) => {
      const authHeaders = await montarHeadersAuth();
      return syncFetchBlob(`/api/termoscompromissoepi/${trabalhadorId}/manual/arquivo`, authHeaders);
    },
    removerManual: (trabalhadorId: string) =>
      request<void>(`/api/termoscompromissoepi/${trabalhadorId}/manual`, { method: 'DELETE' }),
  },
  instrutores: {
    listar: () => request<PerfilInstrutor[]>('/api/instrutores'),
    salvar: (corpo: SalvarPerfilInstrutorCorpo) =>
      request<{ id: string }>('/api/instrutores', { method: 'PUT', body: JSON.stringify(corpo) }),
  },
  sessoesTreinamento: {
    previaExclusao: (id: string) => request<PreviaExclusaoSessaoTreinamento>(`/api/sessoestreinamento/${id}/previa-exclusao`),
    // Exclusão DEFINITIVA (só Administrador): apaga a turma, as inscrições e as fotos de evidência do banco.
    excluir: (id: string) => request<void>(`/api/sessoestreinamento/${id}`, { method: 'DELETE' }),
    excluirLote: (ids: string[]) =>
      request<ResultadoExclusaoTurma[]>('/api/sessoestreinamento/excluir-lote', { method: 'POST', body: JSON.stringify({ ids }) }),
    definirInstrutor: (sessaoId: string, instrutorTrabalhadorId: string) =>
      request<void>(`/api/sessoestreinamento/${sessaoId}/instrutor`, {
        method: 'PUT',
        body: JSON.stringify({ instrutorTrabalhadorId }),
      }),
    // O instrutor lê a digital uma vez e assina todos os certificados da turma.
    assinarComoInstrutor: async (sessaoId: string, credencial: CredencialLeitura, trabalhadorId: string, score: number, imagemDigital?: string | null) => {
      const localizacao = localizacaoParaCorpo(await obterLocalizacaoAssinatura());
      return request<{ assinados: number; jaAssinados: number; falhas: number; primeiraFalha?: string | null }>(
        `/api/sessoestreinamento/${sessaoId}/instrutor/assinar/biometria-local`,
        { method: 'POST', body: JSON.stringify({ ...credencial, trabalhadorId, score, imagemDigital: imagemDigital ?? null, localizacao }) },
      );
    },
    // Turma comum (16/11/2026): o instrutor assina por digital ou facial ANTES de encerrar a turma.
    assinarInstrutorDigital: async (sessaoId: string, credencial: CredencialLeitura, corpo: CorpoDigitalInstrutor) => {
      const localizacao = localizacaoParaCorpo(await obterLocalizacaoAssinatura());
      return request<AssinaturaInstrutorTurma>(`/api/sessoestreinamento/${sessaoId}/instrutor/assinatura/digital`, {
        method: 'POST',
        body: JSON.stringify({ ...credencial, trabalhadorId: corpo.trabalhadorId, score: corpo.score, imagemDigital: corpo.imagemDigital ?? null, localizacao }),
      });
    },
    assinarInstrutorFacial: (sessaoId: string, foto: File) =>
      enviarFotoAssinaturaFacial<AssinaturaInstrutorTurma>(`/api/sessoestreinamento/${sessaoId}/instrutor/assinatura/facial`, foto),
    listar: (obraId?: string) => request<SessaoTreinamento[]>(`/api/sessoestreinamento${obraId ? `?obraId=${obraId}` : ''}`),
    obterDetalhe: (id: string) => request<SessaoTreinamentoDetalhe>(`/api/sessoestreinamento/${id}`),
    padrao: (cursoTreinamentoId: string, obraId?: string) =>
      request<PadraoTurmaTreinamento>(
        `/api/sessoestreinamento/padrao?cursoTreinamentoId=${cursoTreinamentoId}${obraId ? `&obraId=${obraId}` : ''}`,
      ),
    criar: (sessao: NovaSessaoTreinamento) =>
      request<{ id: string }>('/api/sessoestreinamento', { method: 'POST', body: JSON.stringify(sessao) }),
    // Presença exclusivamente por biometria (mesmo padrão de api.dds.registrarParticipante) —
    // dispositivoId/segredoDispositivo vêm do agente local, score é o resultado do match 1:N já
    // feito por ele (ver capturarDigitalLocal).
    // 05/11: a imagem lida e a localização do aparelho vão junto (evidência da presença, como no EPI).
    registrarPresenca: async (sessaoId: string, trabalhadorId: string, credencial: CredencialLeitura, score: number, imagemDigital?: string | null) => {
      const localizacao = localizacaoParaCorpo(await obterLocalizacaoAssinatura());
      return request<void>(`/api/sessoestreinamento/${sessaoId}/presenca`, {
        method: 'POST',
        body: JSON.stringify({ trabalhadorId, ...credencial, score, imagemDigital: imagemDigital ?? null, localizacao }),
      });
    },
    registrarPresencaFacial: async (sessaoId: string, obraId: string, foto: File) => {
      const formData = new FormData();
      formData.append('obraId', obraId);
      formData.append('foto', foto);
      anexarDadosFoto(formData, foto);
      // 05/11: localização do aparelho na presença (evidência, como na assinatura facial de EPI).
      const localizacao = await obterLocalizacaoAssinatura();
      formData.append('localizacaoStatus', String(localizacao.status));
      if (localizacao.latitude != null) formData.append('latitude', String(localizacao.latitude));
      if (localizacao.longitude != null) formData.append('longitude', String(localizacao.longitude));
      if (localizacao.precisaoMetros != null) formData.append('precisaoMetros', String(localizacao.precisaoMetros));
      const authHeaders = await montarHeadersAuth();
      return syncMutateMultipart<{ trabalhadorId: string }>(
        `/api/sessoestreinamento/${sessaoId}/presenca/facial`,
        formData,
        authHeaders,
      );
    },
    encerrar: (id: string) => request<void>(`/api/sessoestreinamento/${id}/encerrar`, { method: 'POST' }),
    // Slot fixo por ordem (04/09) — reanexar no mesmo quadro substitui a foto existente.
    // Foto de evidência da integração: token de uso único (5 min), pedido ao abrir a câmera.
    obterTokenCapturaFoto: (sessaoId: string) =>
      request<{ token: string; expiraEmUtc: string }>(`/api/sessoestreinamento/${sessaoId}/fotos-evidencia/token-captura`),
    anexarFotoEvidencia: async (sessaoId: string, ordem: number, foto: File, tokenCaptura?: string | null) => {
      const formData = new FormData();
      formData.append('foto', foto);
      if (tokenCaptura) formData.append('tokenCaptura', tokenCaptura);
      formData.set('metadados', JSON.stringify(dadosEvidencia(foto, sessaoId)));
      formData.append('ordem', String(ordem));
      const authHeaders = await montarHeadersAuth();
      return syncMutateMultipart<{ id: string }>(`/api/sessoestreinamento/${sessaoId}/fotos-evidencia`, formData, authHeaders);
    },
    baixarFotoEvidencia: async (fotoId: string) => {
      const authHeaders = await montarHeadersAuth();
      return syncFetchBlob(`/api/sessoestreinamento/fotos-evidencia/${fotoId}`, authHeaders);
    },
    removerFotoEvidencia: (fotoId: string) =>
      request<void>(`/api/sessoestreinamento/fotos-evidencia/${fotoId}`, { method: 'DELETE' }),
    baixarAta: async (id: string) => {
      const response = await fetch(`${API_BASE_URL}/api/sessoestreinamento/${id}/ata/pdf`, {
        headers: await montarHeadersAuth(),
      });
      if (!response.ok) {
        const corpo = await response.text().catch(() => '');
        throw new Error(extrairMensagemErro(corpo, response.status, response.statusText));
      }
      return response.blob();
    },
  },
  requisitosLegais: {
    listar: (categoria?: number, status?: number) => {
      const params = new URLSearchParams();
      if (categoria) params.set('categoria', String(categoria));
      if (status) params.set('status', String(status));
      const qs = params.toString();
      return request<RequisitoLegal[]>(`/api/requisitoslegais${qs ? `?${qs}` : ''}`);
    },
    obterDetalhe: (id: string) => request<RequisitoLegalDetalhe>(`/api/requisitoslegais/${id}`),
    criar: (requisito: NovoRequisitoLegal) =>
      request<{ id: string }>('/api/requisitoslegais', { method: 'POST', body: JSON.stringify(requisito) }),
    atualizar: (id: string, requisito: AtualizarRequisitoLegalPayload) =>
      request<void>(`/api/requisitoslegais/${id}`, { method: 'PUT', body: JSON.stringify({ ...requisito, id }) }),
    excluir: (id: string) => request<void>(`/api/requisitoslegais/${id}`, { method: 'DELETE' }),
    validar: (id: string) => request<void>(`/api/requisitoslegais/${id}/validar`, { method: 'POST' }),
    definirCriterios: (id: string, criterios: CriterioAplicabilidadeInput[]) =>
      request<void>(`/api/requisitoslegais/${id}/criterios`, { method: 'PUT', body: JSON.stringify({ criterios }) }),
  },
  questionarioAplicabilidade: {
    listarItens: () => request<ItemQuestionarioAplicabilidade[]>('/api/questionario-aplicabilidade/itens'),
    criarItem: (pergunta: string, textoApoio?: string | null) =>
      request<{ id: string }>('/api/questionario-aplicabilidade/itens', {
        method: 'POST',
        body: JSON.stringify({ pergunta, textoApoio }),
      }),
    atualizarItem: (id: string, pergunta: string, textoApoio?: string | null) =>
      request<void>(`/api/questionario-aplicabilidade/itens/${id}`, {
        method: 'PUT',
        body: JSON.stringify({ pergunta, textoApoio }),
      }),
    excluirItem: (id: string) => request<void>(`/api/questionario-aplicabilidade/itens/${id}`, { method: 'DELETE' }),
    obterQuestionarioObra: (obraId: string) =>
      request<RespostaQuestionarioObra[]>(`/api/questionario-aplicabilidade/obras/${obraId}`),
    responder: (obraId: string, itemId: string, resposta: boolean, observacao?: string | null) =>
      request<void>(`/api/questionario-aplicabilidade/obras/${obraId}/itens/${itemId}`, {
        method: 'PUT',
        body: JSON.stringify({ resposta, observacao }),
      }),
  },
  catalogosEpi: {
    listar: (obraId?: string) =>
      request<CatalogoEpi[]>(obraId ? `/api/catalogosepi?obraId=${encodeURIComponent(obraId)}` : '/api/catalogosepi'),
    criar: (epi: NovoCatalogoEpi) =>
      request<{ id: string }>('/api/catalogosepi', { method: 'POST', body: JSON.stringify(epi) }),
    atualizar: (epi: AtualizarCatalogoEpi) =>
      request<void>(`/api/catalogosepi/${epi.id}`, { method: 'PUT', body: JSON.stringify(epi) }),
    excluir: (id: string) => request<void>(`/api/catalogosepi/${id}`, { method: 'DELETE' }),
    anexarFoto: async (id: string, arquivo: File) => {
      const formData = new FormData();
      formData.append('Foto', arquivo);
      const response = await fetch(`${API_BASE_URL}/api/catalogosepi/${id}/foto`, {
        method: 'POST',
        headers: await montarHeadersAuth(),
        body: formData,
      });
      if (!response.ok) {
        const corpo = await response.text().catch(() => '');
        throw new Error(extrairMensagemErro(corpo, response.status, response.statusText));
      }
    },
    baixarFoto: async (id: string) => {
      const response = await fetch(`${API_BASE_URL}/api/catalogosepi/${id}/foto`, {
        headers: await montarHeadersAuth(),
      });
      if (!response.ok) {
        const corpo = await response.text().catch(() => '');
        throw new Error(extrairMensagemErro(corpo, response.status, response.statusText));
      }
      return response.blob();
    },
  },
  catalogosUniforme: {
    listar: () => request<CatalogoUniforme[]>('/api/catalogosuniforme'),
    criar: (item: NovoCatalogoUniforme) =>
      request<{ id: string }>('/api/catalogosuniforme', { method: 'POST', body: JSON.stringify(item) }),
    atualizar: (item: AtualizarCatalogoUniforme) =>
      request<void>(`/api/catalogosuniforme/${item.id}`, { method: 'PUT', body: JSON.stringify(item) }),
    excluir: (id: string) => request<void>(`/api/catalogosuniforme/${id}`, { method: 'DELETE' }),
    anexarFoto: async (id: string, arquivo: File) => {
      const formData = new FormData();
      formData.append('Foto', arquivo);
      const response = await fetch(`${API_BASE_URL}/api/catalogosuniforme/${id}/foto`, {
        method: 'POST',
        headers: await montarHeadersAuth(),
        body: formData,
      });
      if (!response.ok) {
        const corpo = await response.text().catch(() => '');
        throw new Error(extrairMensagemErro(corpo, response.status, response.statusText));
      }
    },
    baixarFoto: async (id: string) => {
      const response = await fetch(`${API_BASE_URL}/api/catalogosuniforme/${id}/foto`, {
        headers: await montarHeadersAuth(),
      });
      if (!response.ok) {
        const corpo = await response.text().catch(() => '');
        throw new Error(extrairMensagemErro(corpo, response.status, response.statusText));
      }
      return response.blob();
    },
  },
  entregasUniforme: {
    criarLote: (dados: { trabalhadorId: string; dataEntrega: string; motivoTipo: number; observacoes?: string | null; itens: { catalogoUniformeId: string; tamanho: string; quantidade: number }[] }, chave: string) =>
      request<{ ids: string[] }>('/api/entregasuniforme/lote', { method: 'POST', headers: { 'Idempotency-Key': chave }, body: JSON.stringify({ ...dados, operacaoId: chave }) }),
    listar: (trabalhadorId?: string) =>
      request<EntregaUniforme[]>(`/api/entregasuniforme${trabalhadorId ? `?trabalhadorId=${trabalhadorId}` : ''}`),
    obterPorId: (id: string) => request<EntregaUniforme>(`/api/entregasuniforme/${id}`),
    criar: (dados: NovaEntregaUniforme) =>
      request<{ id: string }>('/api/entregasuniforme', { method: 'POST', body: JSON.stringify(dados) }),
    // Só Administrador (o servidor recusa os demais). Devolve a peça ao estoque do bucket
    // peça+tamanho da obra — ver ExcluirEntregaUniformeCommand.
    excluir: (id: string) => request<void>(`/api/entregasuniforme/${id}`, { method: 'DELETE' }),
  },
  estoquesEpi: {
    listarPorObra: (obraId: string) => request<EstoqueEpiPorObra[]>(`/api/estoquesepi/obra/${obraId}`),
    listarMovimentacoes: (obraId: string, catalogoEpiId: string) =>
      request<MovimentacaoEstoqueEpi[]>(`/api/estoquesepi/obra/${obraId}/epi/${catalogoEpiId}/movimentacoes`),
    registrarEntrada: (dados: RegistrarEntradaEstoqueEpi) =>
      request<void>('/api/estoquesepi/entrada', { method: 'POST', body: JSON.stringify(dados) }),
    ajustar: (dados: AjustarEstoqueEpi) =>
      request<void>('/api/estoquesepi/ajuste', { method: 'POST', body: JSON.stringify(dados) }),
    painel: (obraId: string) => request<EstoqueEpiPainel>(`/api/estoquesepi/obra/${obraId}/painel`),
    definirMinimo: (obraId: string, catalogoEpiId: string, estoqueMinimo: number | null) =>
      request<void>(`/api/estoquesepi/obra/${obraId}/epi/${catalogoEpiId}/minimo`, {
        method: 'PUT',
        body: JSON.stringify({ estoqueMinimo }),
      }),
    aplicarSugestoes: (obraId: string) =>
      request<{ aplicados: number }>(`/api/estoquesepi/obra/${obraId}/minimos/aplicar-sugestoes`, { method: 'POST' }),
    definirPrazoReposicao: (obraId: string, dias: number) =>
      request<void>(`/api/estoquesepi/obra/${obraId}/prazo-reposicao`, { method: 'PUT', body: JSON.stringify({ dias }) }),
    transferir: (dados: { catalogoEpiId: string; obraOrigemId: string; obraDestinoId: string; quantidade: number; observacao?: string | null; correcao?: boolean }) =>
      request<void>('/api/estoquesepi/transferencia', { method: 'POST', body: JSON.stringify(dados) }),
    listarSolicitacoesReposicao: (obraId: string) =>
      request<SolicitacaoReposicaoEpiResumo[]>(`/api/estoquesepi/obra/${obraId}/solicitacoes-reposicao`),
    criarSolicitacaoReposicao: (obraId: string, observacao: string | null) =>
      request<{ id: string }>(`/api/estoquesepi/obra/${obraId}/solicitacoes-reposicao`, {
        method: 'POST',
        body: JSON.stringify({ observacao }),
      }),
    baixarSolicitacaoReposicao: (id: string) => baixarArquivoRelatorio(`/api/estoquesepi/solicitacoes-reposicao/${id}/pdf`),
  },
  estoquesUniforme: {
    listarPorObra: (obraId: string) => request<EstoqueUniformePorObra[]>(`/api/estoquesuniforme/obra/${obraId}`),
    listarMovimentacoes: (obraId: string, catalogoUniformeId: string, tamanho: string) =>
      request<MovimentacaoEstoqueUniforme[]>(
        `/api/estoquesuniforme/obra/${obraId}/peca/${catalogoUniformeId}/tamanho/${encodeURIComponent(tamanho)}/movimentacoes`,
      ),
    registrarEntrada: (dados: { catalogoUniformeId: string; obraId: string; tamanho: string; quantidade: number; observacao?: string | null }) =>
      request<void>('/api/estoquesuniforme/entrada', { method: 'POST', body: JSON.stringify(dados) }),
    ajustar: (dados: { catalogoUniformeId: string; obraId: string; tamanho: string; novoSaldo: number; observacao: string }) =>
      request<void>('/api/estoquesuniforme/ajuste', { method: 'POST', body: JSON.stringify(dados) }),
  },
  entregasEpi: {
    listar: (trabalhadorId?: string, obraId?: string) => {
      const params = new URLSearchParams();
      if (trabalhadorId) params.set('trabalhadorId', trabalhadorId);
      if (obraId) params.set('obraId', obraId);
      const query = params.toString();
      return request<EntregaEpi[]>(`/api/entregasepi${query ? `?${query}` : ''}`);
    },
    obterPorId: (id: string) => request<EntregaEpi>(`/api/entregasepi/${id}`),
    criar: (entrega: NovaEntregaEpi) =>
      request<{ id: string }>('/api/entregasepi', { method: 'POST', body: JSON.stringify(entrega) }),
    atualizar: (entrega: AtualizarEntregaEpi) =>
      request<void>(`/api/entregasepi/${entrega.id}`, { method: 'PUT', body: JSON.stringify(entrega) }),
    excluir: (id: string) => request<void>(`/api/entregasepi/${id}`, { method: 'DELETE' }),
    confirmar: (id: string) => request<void>(`/api/entregasepi/${id}/confirmar`, { method: 'PUT' }),
    baixarFichaTrabalhador: async (trabalhadorId: string) => {
      const response = await fetch(`${API_BASE_URL}/api/entregasepi/ficha-trabalhador/${trabalhadorId}/pdf`, {
        headers: await montarHeadersAuth(),
      });
      if (!response.ok) {
        const corpo = await response.text().catch(() => '');
        throw new Error(extrairMensagemErro(corpo, response.status, response.statusText));
      }
      return response.blob();
    },
  },
  catalogosEpc: {
    listar: () => request<CatalogoEpc[]>('/api/catalogosepc'),
    criar: (epc: NovoCatalogoEpc) =>
      request<{ id: string }>('/api/catalogosepc', { method: 'POST', body: JSON.stringify(epc) }),
    atualizar: (epc: AtualizarCatalogoEpc) =>
      request<void>(`/api/catalogosepc/${epc.id}`, { method: 'PUT', body: JSON.stringify(epc) }),
    excluir: (id: string) => request<void>(`/api/catalogosepc/${id}`, { method: 'DELETE' }),
    anexarFoto: async (id: string, arquivo: File) => {
      const formData = new FormData();
      formData.append('Foto', arquivo);
      const response = await fetch(`${API_BASE_URL}/api/catalogosepc/${id}/foto`, {
        method: 'POST',
        headers: await montarHeadersAuth(),
        body: formData,
      });
      if (!response.ok) {
        const corpo = await response.text().catch(() => '');
        throw new Error(extrairMensagemErro(corpo, response.status, response.statusText));
      }
    },
    baixarFoto: async (id: string) => {
      const response = await fetch(`${API_BASE_URL}/api/catalogosepc/${id}/foto`, {
        headers: await montarHeadersAuth(),
      });
      if (!response.ok) {
        const corpo = await response.text().catch(() => '');
        throw new Error(extrairMensagemErro(corpo, response.status, response.statusText));
      }
      return response.blob();
    },
  },
  estoquesEpc: {
    listarPorObra: (obraId: string) => request<EstoqueEpcPorObra[]>(`/api/estoquesepc/obra/${obraId}`),
    listarMovimentacoes: (obraId: string, catalogoEpcId: string) =>
      request<MovimentacaoEstoqueEpc[]>(`/api/estoquesepc/obra/${obraId}/epc/${catalogoEpcId}/movimentacoes`),
    registrarEntrada: (dados: RegistrarEntradaEstoqueEpc) =>
      request<void>('/api/estoquesepc/entrada', { method: 'POST', body: JSON.stringify(dados) }),
    ajustar: (dados: AjustarEstoqueEpc) =>
      request<void>('/api/estoquesepc/ajuste', { method: 'POST', body: JSON.stringify(dados) }),
  },
  instalacoesEpc: {
    listar: (obraId?: string) =>
      request<InstalacaoEpc[]>(`/api/instalacoesepc${obraId ? `?obraId=${obraId}` : ''}`),
    obterPorId: (id: string) => request<InstalacaoEpc>(`/api/instalacoesepc/${id}`),
    criar: (instalacao: NovaInstalacaoEpc) =>
      request<{ id: string }>('/api/instalacoesepc', { method: 'POST', body: JSON.stringify(instalacao) }),
    registrarInspecao: (id: string, dados: RegistrarInspecaoEpc) =>
      request<void>(`/api/instalacoesepc/${id}/inspecao`, { method: 'POST', body: JSON.stringify(dados) }),
    registrarRemocao: (id: string, dados: RegistrarRemocaoEpc) =>
      request<void>(`/api/instalacoesepc/${id}/remocao`, { method: 'POST', body: JSON.stringify(dados) }),
    excluir: (id: string) => request<void>(`/api/instalacoesepc/${id}`, { method: 'DELETE' }),
  },
  atividades: {
    listar: (obraId?: string) => request<Atividade[]>(`/api/atividades${obraId ? `?obraId=${obraId}` : ''}`),
    criar: (atividade: NovaAtividade) =>
      request<{ id: string }>('/api/atividades', { method: 'POST', body: JSON.stringify(atividade) }),
    excluir: (id: string) => request<void>(`/api/atividades/${id}`, { method: 'DELETE' }),
  },
  perigos: {
    listar: () => request<Perigo[]>('/api/perigos'),
    criar: (perigo: NovoPerigo) =>
      request<{ id: string }>('/api/perigos', { method: 'POST', body: JSON.stringify(perigo) }),
    excluir: (id: string) => request<void>(`/api/perigos/${id}`, { method: 'DELETE' }),
  },
  matrizRisco: {
    // Todas as versões, da mais nova (a vigente) para a mais antiga.
    listar: () => request<MatrizRiscoConfig[]>('/api/matrizrisco'),
    // A matriz que classifica os riscos hoje; undefined enquanto a empresa não cadastrou a primeira.
    vigente: () => request<MatrizRiscoConfig | undefined>('/api/matrizrisco/vigente'),
    // Cria a primeira matriz ou uma nova versão que substitui a vigente (técnico ou engenheiro de segurança; o servidor recusa os demais, inclusive o administrador).
    novaVersao: (matriz: NovaVersaoMatrizRisco) =>
      request<{ id: string }>('/api/matrizrisco', { method: 'POST', body: JSON.stringify(matriz) }),
  },
  riscos: {
    listar: (atividadeId?: string) => request<Risco[]>(`/api/riscos${atividadeId ? `?atividadeId=${atividadeId}` : ''}`),
    criar: (risco: NovoRisco) => request<{ id: string }>('/api/riscos', { method: 'POST', body: JSON.stringify(risco) }),
    excluir: (id: string) => request<void>(`/api/riscos/${id}`, { method: 'DELETE' }),
    confirmarAvaliacao: (riscoId: string) =>
      request<void>(`/api/riscos/${riscoId}/confirmar-avaliacao`, { method: 'POST' }),
    separarMedidasComIa: (riscoId: string) =>
      request<{ medidas: number }>(`/api/riscos/${riscoId}/medidas/separar-com-ia`, { method: 'POST' }),
    adicionarMedida: (riscoId: string, fase: 1 | 2 | 3, texto: string) =>
      request<{ id: string }>(`/api/riscos/${riscoId}/medidas`, { method: 'POST', body: JSON.stringify({ fase, texto }) }),
    obterDetalhesOs: (atividadeId: string) => request<DetalhesOsAtividade>(`/api/atividades/${atividadeId}/detalhes-os`),
    salvarDetalhesOs: (atividadeId: string, dados: { condicoes: string | null; ferramentas: string[]; epcIds: string[]; documentoIds: string[] }) =>
      request<void>(`/api/atividades/${atividadeId}/detalhes-os`, { method: 'PUT', body: JSON.stringify(dados) }),
    adicionarItemOs: (atividadeId: string, tipo: 1 | 2 | 3, texto: string, requisito?: string) =>
      request<{ id: string }>(`/api/atividades/${atividadeId}/itens-os`, { method: 'POST', body: JSON.stringify({ tipo, texto, requisito: requisito ?? null }) }),
    sugerirItensOs: (atividadeId: string) =>
      request<{ itens: number }>(`/api/atividades/${atividadeId}/itens-os/sugerir-com-ia`, { method: 'POST' }),
    decidirItemOs: (itemId: string, aceitar: boolean, textoEditado?: string, requisitoEditado?: string) =>
      request<void>(`/api/itens-os/${itemId}/decidir`, {
        method: 'POST',
        body: JSON.stringify({ aceitar, textoEditado: textoEditado ?? null, requisitoEditado: requisitoEditado ?? null }),
      }),
    decidirMedida: (medidaId: string, aceitar: boolean, textoEditado?: string) =>
      request<void>(`/api/medidas-prevencao/${medidaId}/decidir`, {
        method: 'POST',
        body: JSON.stringify({ aceitar, textoEditado: textoEditado ?? null }),
      }),
    // Resolução das pendências da OS em lote (17/11/2026).
    obterProcedimentosAtividades: (atividadeIds: string[]) =>
      request<ProcedimentosAtividade[]>(`/api/atividades/procedimentos-os?${atividadeIds.map((id) => `ids=${encodeURIComponent(id)}`).join('&')}`),
    vincularProcedimentosEmLote: (vinculos: { atividadeId: string; documentoIds: string[] }[]) =>
      request<void>('/api/atividades/procedimentos-os', { method: 'PUT', body: JSON.stringify({ vinculos }) }),
    listarSugestoesPendentes: (atividadeIds: string[]) =>
      request<SugestaoPendenteOs[]>(`/api/atividades/sugestoes-ia-pendentes?${atividadeIds.map((id) => `ids=${encodeURIComponent(id)}`).join('&')}`),
    decidirSugestoesEmLote: (medidaIds: string[], itemIds: string[], aceitar: boolean) =>
      request<{ decididas: number }>('/api/sugestoes-ia/decidir-em-lote', {
        method: 'POST',
        body: JSON.stringify({ medidaIds, itemIds, aceitar }),
      }),
    importarLote: (obraId: string, itens: RiscoLoteItem[]) =>
      request<ImportarRiscosLoteResultado>('/api/riscos/importar-lote', {
        method: 'POST',
        body: JSON.stringify({ obraId, itens }),
      }),
    limparPorObra: (obraId: string) =>
      request<{ riscosRemovidos: number }>(`/api/riscos/obra/${obraId}`, { method: 'DELETE' }),
  },
  // Tabela oficial da CBO 2002: busca por código ou por palavras do título e dos sinônimos.
  cbo: {
    buscar: (busca: string) => request<ResultadoBuscaCbo[]>(`/api/cbo?busca=${encodeURIComponent(busca)}`),
  },
  geracoesPgrEap: {
    listar: (obraId?: string) => request<ResumoGeracaoPgrEap[]>(`/api/geracoes-pgr-eap${obraId ? `?obraId=${obraId}` : ''}`),
    obter: (id: string) => request<GeracaoPgrEap>(`/api/geracoes-pgr-eap/${id}`),
    // Nova revisão a partir da última geração aprovada da obra (07/11/2026).
    criarRevisao: (dados: NovaRevisaoPgr) =>
      request<{ id: string }>('/api/geracoes-pgr-eap/revisao', { method: 'POST', body: JSON.stringify(dados) }),
    // Só Administrador e só rascunho que nunca foi para aprovação; o servidor confere.
    excluir: (id: string) => request<void>(`/api/geracoes-pgr-eap/${id}`, { method: 'DELETE' }),
    baixarPdf: async (id: string): Promise<Blob> => {
      const response = await fetch(`${API_BASE_URL}/api/geracoes-pgr-eap/${id}/pdf`, { headers: await montarHeadersAuth() });
      if (!response.ok) throw new Error('Não foi possível gerar o PDF do PGR.');
      return response.blob();
    },
    // Minuta para o engenheiro ler antes de assinar: o mesmo PGR, marcado como não assinado.
    baixarMinuta: async (id: string): Promise<Blob> => {
      const response = await fetch(`${API_BASE_URL}/api/geracoes-pgr-eap/${id}/minuta`, { headers: await montarHeadersAuth() });
      if (!response.ok) throw new Error('Não foi possível gerar a minuta do PGR.');
      return response.blob();
    },
    // Quem pode ser escolhido para assinar: técnico e engenheiro de segurança com perfil na obra.
    assinantes: (id: string) => request<AssinantesGeracaoPgr>(`/api/geracoes-pgr-eap/${id}/assinantes`),
    // Responsáveis do plano de ação (id e nome), sem exigir permissão de ver usuários.
    responsaveisPlano: (id: string) => request<{ id: string; nome: string }[]>(`/api/geracoes-pgr-eap/${id}/responsaveis-plano`),
    resumoPorFuncao: (id: string) => request<ResumoPorFuncaoGeracaoPgr>(`/api/geracoes-pgr-eap/${id}/resumo-por-funcao`),
    criar: async (dados: { obraId: string; nome: string; dataElaboracao: string; dataProximaRevisao?: string | null }, arquivo: File) => {
      const formData = new FormData();
      formData.append('obraId', dados.obraId);
      formData.append('nome', dados.nome);
      formData.append('dataElaboracao', dados.dataElaboracao);
      if (dados.dataProximaRevisao) formData.append('dataProximaRevisao', dados.dataProximaRevisao);
      formData.append('arquivo', arquivo);
      const response = await fetch(`${API_BASE_URL}/api/geracoes-pgr-eap`, { method: 'POST', headers: await montarHeadersAuth(), body: formData });
      if (!response.ok) {
        const corpo = await response.text().catch(() => '');
        throw new Error(extrairMensagemErro(corpo, response.status, response.statusText));
      }
      return response.json() as Promise<{ id: string }>;
    },
    salvar: (id: string, passo: number, estrutura: EstruturaGeracaoPgr) =>
      request<void>(`/api/geracoes-pgr-eap/${id}`, { method: 'PUT', body: JSON.stringify({ passo, estrutura }) }),
    conferirEscopo: async (id: string, arquivo: File) => {
      const formData = new FormData();
      formData.append('arquivo', arquivo);
      const response = await fetch(`${API_BASE_URL}/api/geracoes-pgr-eap/${id}/conferir-escopo`, { method: 'POST', headers: await montarHeadersAuth(), body: formData });
      if (!response.ok) {
        const corpo = await response.text().catch(() => '');
        throw new Error(extrairMensagemErro(corpo, response.status, response.statusText));
      }
      return response.json() as Promise<{ novas: number; pendentes: number }>;
    },
    sugerirGhes: (id: string) => request<void>(`/api/geracoes-pgr-eap/${id}/sugerir-ghes`, { method: 'POST' }),
    // Remove o GHE do rascunho (funções, riscos e medidas saem com ele). destinoGheNumero: para onde vão as atividades;
    // nulo descarta. Saem também as ações do plano geradas desses riscos e ainda intocadas. Salve o rascunho antes.
    removerGhe: (id: string, gheNumero: number, destinoGheNumero: number | null) =>
      request<{ funcoes: number; riscos: number; acoesRemovidas: number }>(`/api/geracoes-pgr-eap/${id}/remover-ghe`, { method: 'POST', body: JSON.stringify({ gheNumero, destinoGheNumero }) }),
    // Só preenche campo vazio das ações já salvas; devolve quantas ações receberam sugestão.
    sugerirAcoesMelhoria: (id: string, signal?: AbortSignal) =>
      request<{ acoes: number }>(`/api/geracoes-pgr-eap/${id}/sugerir-acoes-melhoria`, { method: 'POST', signal }),
    sugerirAcompanhamento: (id: string) => request<{ acoes: number }>(`/api/geracoes-pgr-eap/${id}/sugerir-acompanhamento`, { method: 'POST' }),
    // Locais, rotas e recomendação da IA a partir do endereço da obra; não grava nada.
    sugerirEmergencia: (id: string) => request<SugestaoEmergencia>(`/api/geracoes-pgr-eap/${id}/sugerir-emergencia`, { method: 'POST' }),
    // signal: a tela cancela a fila de geração quando a pessoa sai dela (30/11/2026).
    gerarRiscos: (id: string, gheNumero: number, codigoEap: string, signal?: AbortSignal) =>
      request<{ riscos: number }>(`/api/geracoes-pgr-eap/${id}/gerar-riscos`, { method: 'POST', body: JSON.stringify({ gheNumero, codigoEap }), signal }),
    cronogramaTreinamentos: (id: string) => request<CronogramaTreinamentosGeracao>(`/api/geracoes-pgr-eap/${id}/cronograma-treinamentos`),
    enviarAprovacao: (id: string) => request<void>(`/api/geracoes-pgr-eap/${id}/enviar-aprovacao`, { method: 'POST' }),
    devolver: (id: string, motivo: string) =>
      request<void>(`/api/geracoes-pgr-eap/${id}/devolver`, { method: 'POST', body: JSON.stringify({ motivo }) }),
    aprovar: (id: string) => request<{ pgrId: string }>(`/api/geracoes-pgr-eap/${id}/aprovar`, { method: 'POST' }),
  },
  pgrs: {
    listar: (obraId?: string) => request<Pgr[]>(`/api/pgrs${obraId ? `?obraId=${obraId}` : ''}`),
    obterDetalhe: (id: string) => request<PgrDetalhe>(`/api/pgrs/${id}`),
    criar: (pgr: NovoPgr) => request<{ id: string }>('/api/pgrs', { method: 'POST', body: JSON.stringify(pgr) }),
    atualizar: (id: string, pgr: Pgr) =>
      request<void>(`/api/pgrs/${id}`, { method: 'PUT', body: JSON.stringify(pgr) }),
    excluir: (id: string) => request<void>(`/api/pgrs/${id}`, { method: 'DELETE' }),
    obterDocumento: async (id: string): Promise<Blob | null> => {
      const response = await fetch(`${API_BASE_URL}/api/pgrs/${id}/documento`, {
        headers: await montarHeadersAuth(),
      });
      if (response.status === 404) return null;
      if (!response.ok) {
        const corpo = await response.text().catch(() => '');
        throw new Error(extrairMensagemErro(corpo, response.status, response.statusText));
      }
      return response.blob();
    },
    enviarDocumento: async (id: string, arquivo: File) => {
      const formData = new FormData();
      formData.append('Arquivo', arquivo);
      const response = await fetch(`${API_BASE_URL}/api/pgrs/${id}/documento`, {
        method: 'POST',
        headers: await montarHeadersAuth(),
        body: formData,
      });
      if (!response.ok) {
        const corpo = await response.text().catch(() => '');
        throw new Error(extrairMensagemErro(corpo, response.status, response.statusText));
      }
    },
  },
  planoAcao: {
    listar: (pgrId: string) => request<PlanoAcaoItem[]>(`/api/planoacao?pgrId=${pgrId}`),
    criar: (item: NovoPlanoAcaoItem) =>
      request<{ id: string }>('/api/planoacao', { method: 'POST', body: JSON.stringify(item) }),
    atualizar: (id: string, item: PlanoAcaoItem) =>
      request<void>(`/api/planoacao/${id}`, { method: 'PUT', body: JSON.stringify(item) }),
    excluir: (id: string) => request<void>(`/api/planoacao/${id}`, { method: 'DELETE' }),
  },
  leiturasIa: {
    cabecalhoPgr: (arquivo: File) => {
      const formData = new FormData();
      formData.append('Arquivo', arquivo);
      return enviarFormulario<CabecalhoCadastroPgrIa>('/api/pgrs/leituras-ia/cabecalho', formData);
    },
    cabecalhoPcmso: (arquivo: File) => {
      const formData = new FormData();
      formData.append('Arquivo', arquivo);
      return enviarFormulario<CabecalhoCadastroPcmsoIa>('/api/pcmsos/leituras-ia/cabecalho', formData);
    },
    iniciar: (doc: DocumentoLeituraIa, documentoId: string) =>
      request<{ id: string }>(`/api/${doc}s/${documentoId}/leituras-ia`, { method: 'POST' }),
    // undefined quando o documento nunca foi lido (204).
    ultima: (doc: DocumentoLeituraIa, documentoId: string) =>
      request<LeituraIa | undefined>(`/api/${doc}s/${documentoId}/leituras-ia/ultima`),
    obter: (doc: DocumentoLeituraIa, leituraId: string) => request<LeituraIa>(`/api/${doc}s/leituras-ia/${leituraId}`),
    descartar: (doc: DocumentoLeituraIa, leituraId: string) =>
      request<void>(`/api/${doc}s/leituras-ia/${leituraId}/descartar`, { method: 'POST' }),
    cadastrar: (doc: DocumentoLeituraIa, leituraId: string, funcoes: { nomeDocumento: string; funcaoId: string | null }[]) =>
      request<ResultadoCadastroEstrutura>(`/api/${doc}s/leituras-ia/${leituraId}/cadastrar`, {
        method: 'POST',
        body: JSON.stringify({ funcoes }),
      }),
  },
  pgrRevisoes: {
    listar: (pgrId: string) => request<PgrRevisao[]>(`/api/pgrrevisoes?pgrId=${pgrId}`),
    criar: (revisao: NovaPgrRevisao) =>
      request<{ id: string }>('/api/pgrrevisoes', { method: 'POST', body: JSON.stringify(revisao) }),
    nova: (pgrId: string, dados: DadosNovaRevisao) =>
      enviarFormulario<{ id: string }>('/api/pgrrevisoes/nova', formularioNovaRevisao(pgrId, dados)),
    obterDocumento: (revisaoId: string) => baixarBlobOuNulo(`/api/pgrrevisoes/${revisaoId}/documento`),
  },
  areasSst: {
    listar: (obraId?: string) => request<AreaSst[]>(`/api/areassst${obraId ? `?obraId=${obraId}` : ''}`),
    criar: (area: NovaAreaSst) => request<{ id: string }>('/api/areassst', { method: 'POST', body: JSON.stringify(area) }),
    atualizar: (id: string, area: AreaSst) =>
      request<void>(`/api/areassst/${id}`, { method: 'PUT', body: JSON.stringify(area) }),
    excluir: (id: string) => request<void>(`/api/areassst/${id}`, { method: 'DELETE' }),
  },
  tagsIdentificacao: {
    listar: (status?: number, tipo?: number) => {
      const params = new URLSearchParams();
      if (status) params.set('status', String(status));
      if (tipo) params.set('tipo', String(tipo));
      const query = params.toString();
      return request<TagIdentificacao[]>(`/api/tagsidentificacao${query ? `?${query}` : ''}`);
    },
    criar: (tag: NovaTagIdentificacao) =>
      request<{ id: string }>('/api/tagsidentificacao', { method: 'POST', body: JSON.stringify(tag) }),
    gerarQrCodesTrabalhadores: (obraId?: string) =>
      request<QrCodeTrabalhador[]>('/api/tagsidentificacao/trabalhadores/qr-codes', {
        method: 'POST',
        body: JSON.stringify({ obraId: obraId || null }),
      }),
    baixarQrCodeTrabalhador: async (uid: string) => {
      const response = await fetch(
        `${API_BASE_URL}/api/tagsidentificacao/trabalhadores/qr-codes/${encodeURIComponent(uid)}/png`,
        { headers: await montarHeadersAuth() },
      );
      if (!response.ok) {
        const corpo = await response.text().catch(() => '');
        throw new Error(extrairMensagemErro(corpo, response.status, response.statusText));
      }
      return response.blob();
    },
    vincular: (id: string, entidadeVinculadaTipo: number, entidadeVinculadaId: string) =>
      request<void>(`/api/tagsidentificacao/${id}/vincular`, {
        method: 'POST',
        body: JSON.stringify({ entidadeVinculadaTipo, entidadeVinculadaId }),
      }),
    desvincular: (id: string) => request<void>(`/api/tagsidentificacao/${id}/desvincular`, { method: 'POST' }),
    atualizarStatus: (id: string, status: number) =>
      request<void>(`/api/tagsidentificacao/${id}/status`, { method: 'PUT', body: JSON.stringify({ status }) }),
    resolverPorUid: (uid: string) => request<ResolverTagDto>(`/api/tagsidentificacao/resolver/${encodeURIComponent(uid)}`),
    vincularPorUid: (uid: string, entidadeVinculadaTipo: number, entidadeVinculadaId: string) =>
      request<void>('/api/tagsidentificacao/vincular-por-uid', {
        method: 'POST',
        body: JSON.stringify({ uid, entidadeVinculadaTipo, entidadeVinculadaId }),
      }),
    excluir: (id: string) => request<void>(`/api/tagsidentificacao/${id}`, { method: 'DELETE' }),
  },
  identificacaoPublica: {
    // `protocoloAdesivo` é o ?i= do QR do adesivo: vai para o servidor, que é quem confere se é mesmo uma inspeção
    // Concluída deste objeto. A tela nunca exibe o valor da URL, só o `protocolo` que a API devolve.
    resolver: (codigoOuUid: string, protocoloAdesivo?: string | null) => {
      const consulta = protocoloAdesivo ? `?i=${encodeURIComponent(protocoloAdesivo)}` : '';
      return headersAuthSemLogin().then((headers) =>
        requestPublico<RecursoPublico>(`/sst/p/${encodeURIComponent(codigoOuUid)}${consulta}`, { headers: headers ?? {} }));
    },
    // Quem está lendo o QR do item: sem sessão, técnico da obra ou outro usuário. Nunca leva ao login.
    quemInspeciona: async (uid: string): Promise<'anonimo' | 'tecnico' | 'outro'> => {
      const headers = await headersAuthSemLogin();
      if (!headers) return 'anonimo';
      const r = await fetch(`${API_BASE_URL}/api/inspecao-pelo-qr/${encodeURIComponent(uid)}`, { headers });
      if (r.status === 401) return 'anonimo';
      return r.ok && ((await r.json()) as { pode: boolean }).pode ? 'tecnico' : 'outro';
    },
    iniciarInspecao: (uid: string) => request<InspecaoAtual>(`/api/inspecao-pelo-qr/${encodeURIComponent(uid)}`, { method: 'POST' }),
    // PDF assinado da inspeção do adesivo lido. Sem token: a rota é pública e decide o acesso pelo UID da tag.
    baixarDocumentoEquipamento: async (uid: string, protocoloAdesivo?: string | null) => {
      const consulta = protocoloAdesivo ? `?i=${encodeURIComponent(protocoloAdesivo)}` : '';
      const response = await fetch(`${API_BASE_URL}/sst/p/${encodeURIComponent(uid)}/documento${consulta}`);
      if (!response.ok) {
        const corpo = await response.text().catch(() => '');
        throw new Error(extrairMensagemErro(corpo, response.status, response.statusText));
      }
      return response.blob();
    },
    baixarFotoTrabalhador: async (uid: string) => {
      const response = await fetch(`${API_BASE_URL}/sst/p/${encodeURIComponent(uid)}/foto`, {
        headers: (await headersAuthSemLogin()) ?? {},
      });
      if (!response.ok) {
        const corpo = await response.text().catch(() => '');
        throw new Error(extrairMensagemErro(corpo, response.status, response.statusText));
      }
      return response.blob();
    },
  },
  validacaoPublica: {
    resolver: (token: string) => requestPublico<DocumentoPublico>(`/sst/validar/${encodeURIComponent(token)}`),
  },
  aprs: {
    listar: (atividadeId?: string) => request<Apr[]>(`/api/aprs${atividadeId ? `?atividadeId=${atividadeId}` : ''}`),
    obterDetalhe: (id: string) => request<AprDetalhe>(`/api/aprs/${id}`),
    // 05/11: quem elabora e quem supervisiona a APR (assinam por biometria).
    definirResponsaveisAssinatura: (id: string, elaboradorTrabalhadorId: string | null, supervisorTrabalhadorId: string | null) =>
      request<void>(`/api/aprs/${id}/responsaveis-assinatura`, {
        method: 'PUT',
        body: JSON.stringify({ elaboradorTrabalhadorId, supervisorTrabalhadorId }),
      }),
    criar: (apr: NovaApr) => request<{ id: string }>('/api/aprs', { method: 'POST', body: JSON.stringify(apr) }),
    atualizar: (id: string, apr: AtualizarAprPayload) =>
      request<void>(`/api/aprs/${id}`, { method: 'PUT', body: JSON.stringify(apr) }),
    excluir: (id: string) => request<void>(`/api/aprs/${id}`, { method: 'DELETE' }),
    // Quem aprova é o usuário logado: o servidor resolve pelo token, nunca pelo corpo.
    aprovar: (id: string) => request<void>(`/api/aprs/${id}/aprovar`, { method: 'POST' }),
    reprovar: (id: string, motivo: string) =>
      request<void>(`/api/aprs/${id}/reprovar`, { method: 'POST', body: JSON.stringify({ motivo }) }),
    // 05/11: Certificado de Assinaturas Eletrônicas da APR, em PDF à parte.
    certificadoAssinaturasPdf: async (id: string) => {
      const response = await fetch(`${API_BASE_URL}/api/aprs/${id}/certificado-assinaturas-pdf`, {
        headers: await montarHeadersAuth(),
      });
      if (!response.ok) {
        const corpo = await response.text().catch(() => '');
        throw new Error(extrairMensagemErro(corpo, response.status, response.statusText));
      }
      return response.blob();
    },
    exportarPdf: async (id: string) => {
      const response = await fetch(`${API_BASE_URL}/api/aprs/${id}/pdf`, {
        headers: await montarHeadersAuth(),
      });
      if (!response.ok) {
        const corpo = await response.text().catch(() => '');
        throw new Error(extrairMensagemErro(corpo, response.status, response.statusText));
      }
      return response.blob();
    },
  },
  aprEtapas: {
    listar: (aprId: string) => request<AprEtapa[]>(`/api/aprEtapas?aprId=${aprId}`),
    criar: (etapa: NovaAprEtapa) =>
      request<{ id: string }>('/api/aprEtapas', { method: 'POST', body: JSON.stringify(etapa) }),
    excluir: (id: string) => request<void>(`/api/aprEtapas/${id}`, { method: 'DELETE' }),
    criarRisco: (risco: NovoAprEtapaRisco) =>
      request<{ id: string }>('/api/aprEtapas/riscos', { method: 'POST', body: JSON.stringify(risco) }),
    atualizarRisco: (id: string, risco: Omit<NovoAprEtapaRisco, 'aprEtapaId'>) =>
      request<void>(`/api/aprEtapas/riscos/${id}`, { method: 'PUT', body: JSON.stringify(risco) }),
    excluirRisco: (id: string) => request<void>(`/api/aprEtapas/riscos/${id}`, { method: 'DELETE' }),
  },
  aprAssinaturas: {
    listar: (aprId: string) => request<AprAssinatura[]>(`/api/aprAssinaturas?aprId=${aprId}`),
    criar: (assinatura: NovaAprAssinatura) =>
      request<{ id: string }>('/api/aprAssinaturas', { method: 'POST', body: JSON.stringify(assinatura) }),
  },
  calendario: {
    obter: (inicio: Date, fim: Date) =>
      request<Calendario>(
        `/api/calendario?inicio=${encodeURIComponent(inicio.toISOString())}&fim=${encodeURIComponent(fim.toISOString())}`,
      ),
    convidaveis: () => request<ConvidavelReuniao[]>('/api/calendario/convidaveis'),
    criarReuniao: (reuniao: NovaReuniaoCalendario) =>
      request<ReuniaoCalendarioCriada>('/api/calendario/reunioes', { method: 'POST', body: JSON.stringify(reuniao) }),
  },
  permissoesTrabalho: {
    listar: (atividadeId?: string) =>
      request<PermissaoTrabalho[]>(`/api/permissoesTrabalho${atividadeId ? `?atividadeId=${atividadeId}` : ''}`),
    obterDetalhe: (id: string) => request<PermissaoTrabalhoDetalhe>(`/api/permissoesTrabalho/${id}`),
    criar: (pt: NovaPermissaoTrabalho) =>
      request<{ id: string }>('/api/permissoesTrabalho', { method: 'POST', body: JSON.stringify(pt) }),
    atualizar: (id: string, pt: AtualizarPermissaoTrabalhoPayload) =>
      request<void>(`/api/permissoesTrabalho/${id}`, { method: 'PUT', body: JSON.stringify(pt) }),
    excluir: (id: string) => request<void>(`/api/permissoesTrabalho/${id}`, { method: 'DELETE' }),
    // Quem libera/suspende/revalida/encerra é o usuário logado: o servidor resolve pelo token.
    autorizar: (id: string) =>
      request<void>(`/api/permissoesTrabalho/${id}/autorizar`, { method: 'POST', body: JSON.stringify({}) }),
    suspender: (id: string, motivo: string) =>
      request<void>(`/api/permissoesTrabalho/${id}/suspender`, { method: 'POST', body: JSON.stringify({ motivo }) }),
    revalidar: (id: string, novaValidade: string, novoHorarioFim: string | null) =>
      request<void>(`/api/permissoesTrabalho/${id}/revalidar`, {
        method: 'POST',
        body: JSON.stringify({ novaValidade, novoHorarioFim }),
      }),
    encerrar: (id: string, observacoes?: string | null) =>
      request<void>(`/api/permissoesTrabalho/${id}/encerrar`, { method: 'POST', body: JSON.stringify({ observacoes }) }),
    marcarPreRequisito: (id: string, itemId: string, atendido: boolean) =>
      request<void>(`/api/permissoesTrabalho/${id}/pre-requisitos/${itemId}/marcar`, {
        method: 'POST',
        body: JSON.stringify({ atendido }),
      }),
    responderVerificacao: (id: string, itemId: string, resposta: number) =>
      request<void>(`/api/permissoesTrabalho/${id}/verificacoes/${itemId}/responder`, {
        method: 'POST',
        body: JSON.stringify({ resposta }),
      }),
    definirTiposTrabalho: (id: string, tipos: TipoTrabalhoPtInput[]) =>
      request<void>(`/api/permissoesTrabalho/${id}/tipos-trabalho`, {
        method: 'PUT',
        body: JSON.stringify({ tipos }),
      }),
    definirEpis: (id: string, itens: EpiPtInput[], outrosEpis?: string | null) =>
      request<void>(`/api/permissoesTrabalho/${id}/epis`, {
        method: 'PUT',
        body: JSON.stringify({ itens, outrosEpis }),
      }),
    definirEpcs: (id: string, itens: number[], outrosEpcs?: string | null) =>
      request<void>(`/api/permissoesTrabalho/${id}/epcs`, {
        method: 'PUT',
        body: JSON.stringify({ itens, outrosEpcs }),
      }),
    criarRiscoCritico: (risco: NovaPermissaoTrabalhoRiscoCritico) =>
      request<{ id: string }>('/api/permissoesTrabalho/riscos-criticos', {
        method: 'POST',
        body: JSON.stringify(risco),
      }),
    atualizarRiscoCritico: (
      riscoId: string,
      payload: { riscoCondicao: string; controleComplementar?: string | null; responsavelEvidencia?: string | null },
    ) =>
      request<void>(`/api/permissoesTrabalho/riscos-criticos/${riscoId}`, {
        method: 'PUT',
        body: JSON.stringify(payload),
      }),
    excluirRiscoCritico: (riscoId: string) =>
      request<void>(`/api/permissoesTrabalho/riscos-criticos/${riscoId}`, { method: 'DELETE' }),
    // 05/11: Certificado de Assinaturas Eletrônicas da PT, em PDF à parte.
    certificadoAssinaturasPdf: async (id: string) => {
      const response = await fetch(`${API_BASE_URL}/api/permissoesTrabalho/${id}/certificado-assinaturas-pdf`, {
        headers: await montarHeadersAuth(),
      });
      if (!response.ok) {
        const corpo = await response.text().catch(() => '');
        throw new Error(extrairMensagemErro(corpo, response.status, response.statusText));
      }
      return response.blob();
    },
    exportarPdf: async (id: string) => {
      const response = await fetch(`${API_BASE_URL}/api/permissoesTrabalho/${id}/pdf`, {
        headers: await montarHeadersAuth(),
      });
      if (!response.ok) {
        const corpo = await response.text().catch(() => '');
        throw new Error(extrairMensagemErro(corpo, response.status, response.statusText));
      }
      return response.blob();
    },
  },
  relatorios: {
    listar: (tipo?: number, obraId?: string) => {
      const q = new URLSearchParams();
      if (tipo) q.set('tipo', String(tipo));
      if (obraId) q.set('obraId', obraId);
      const sufixo = q.toString();
      return request<RelatorioLista[]>(`/api/relatorios${sufixo ? `?${sufixo}` : ''}`);
    },
    // Imagem e PDF exigem o cabeçalho de autenticação, então não dá para usar <img src> direto: baixa como blob.
    baixarImagem: async (id: string): Promise<Blob> => baixarArquivoRelatorio(`/api/relatorios/${id}/imagem`),
    baixarPdf: async (id: string): Promise<Blob> => baixarArquivoRelatorio(`/api/relatorios/${id}/pdf`),
  },
  destinatariosRelatorio: {
    listar: () => request<DestinatarioRelatorio[]>('/api/destinatarios-relatorio'),
    salvar: (d: SalvarDestinatarioRelatorio) =>
      request<{ id: string }>('/api/destinatarios-relatorio', { method: 'POST', body: JSON.stringify(d) }),
    remover: (id: string) => request<void>(`/api/destinatarios-relatorio/${id}`, { method: 'DELETE' }),
    // Pré-preenche pelos perfis (Técnico e Engenheiro de Segurança de cada obra). Não mexe em quem já está na lista.
    sugerirPorPerfil: () => request<{ criados: number }>('/api/destinatarios-relatorio/sugerir-por-perfil', { method: 'POST' }),
  },
  usuarios: {
    eu: () => request<UsuarioLogado>('/api/usuarios/eu'),
    listar: (status?: number) => request<Usuario[]>(`/api/usuarios${status ? `?status=${status}` : ''}`),
    obterPorId: (id: string) => request<Usuario>(`/api/usuarios/${id}`),
    // Id + nome dos ativos, sem exigir "usuario:ver" (seletores de responsável).
    opcoes: () => request<UsuarioOpcao[]>('/api/usuarios/opcoes'),
    criar: (usuario: NovoUsuario) =>
      request<{ id: string }>('/api/usuarios', { method: 'POST', body: JSON.stringify(usuario) }),
    atualizar: (id: string, usuario: AtualizarUsuarioPayload) =>
      request<void>(`/api/usuarios/${id}`, { method: 'PUT', body: JSON.stringify(usuario) }),
    excluir: (id: string) => request<void>(`/api/usuarios/${id}`, { method: 'DELETE' }),
    // Usuário que não é funcionário: cria o cadastro de prestador (PJ), fora do efetivo, e já vincula.
    criarPrestador: (id: string, corpo: { cpf: string; obraId: string; funcaoId: string }) =>
      request<{ trabalhadorId: string }>(`/api/usuarios/${id}/prestador`, { method: 'POST', body: JSON.stringify(corpo) }),
    atribuirPerfilObra: (usuarioId: string, perfilAcessoId: string, obraId?: string | null) =>
      request<{ id: string }>('/api/usuarios/perfis-obra', {
        method: 'POST',
        body: JSON.stringify({ usuarioId, perfilAcessoId, obraId }),
      }),
    removerPerfilObra: (id: string) => request<void>(`/api/usuarios/perfis-obra/${id}`, { method: 'DELETE' }),
  },
  perfisAcesso: {
    listar: () => request<PerfilAcesso[]>('/api/perfisacesso'),
    obterPorId: (id: string) => request<PerfilAcesso>(`/api/perfisacesso/${id}`),
    criar: (perfil: NovoPerfilAcesso) =>
      request<{ id: string }>('/api/perfisacesso', { method: 'POST', body: JSON.stringify(perfil) }),
    atualizar: (id: string, perfil: NovoPerfilAcesso) =>
      request<void>(`/api/perfisacesso/${id}`, { method: 'PUT', body: JSON.stringify({ id, ...perfil }) }),
    excluir: (id: string) => request<void>(`/api/perfisacesso/${id}`, { method: 'DELETE' }),
    listarPermissoes: (id: string) =>
      request<PerfilAcessoPermissao[]>(`/api/perfisacesso/${id}/permissoes`),
    definirPermissoes: (id: string, itens: ItemPermissaoPerfil[]) =>
      request<void>(`/api/perfisacesso/${id}/permissoes`, { method: 'PUT', body: JSON.stringify(itens) }),
  },
  permissoes: {
    listar: (modulo?: string) =>
      request<Permissao[]>(`/api/permissoes${modulo ? `?modulo=${encodeURIComponent(modulo)}` : ''}`),
  },
  checklistModelos: {
    listar: (tipoInspecao?: number) =>
      request<ChecklistModelo[]>(`/api/checklistmodelos${tipoInspecao ? `?tipoInspecao=${tipoInspecao}` : ''}`),
    obterDetalhe: (id: string) => request<ChecklistModeloDetalhe>(`/api/checklistmodelos/${id}`),
    criar: (checklist: NovoChecklistModelo) =>
      request<{ id: string }>('/api/checklistmodelos', { method: 'POST', body: JSON.stringify(checklist) }),
    excluir: (id: string) => request<void>(`/api/checklistmodelos/${id}`, { method: 'DELETE' }),
    aprovar: (id: string) => request<void>(`/api/checklistmodelos/${id}/aprovar`, { method: 'POST' }),
    novaVersao: (id: string, itens: NovoChecklistModeloItem[]) =>
      request<{ id: string }>(`/api/checklistmodelos/${id}/novaVersao`, {
        method: 'POST',
        body: JSON.stringify({ itens }),
      }),
  },
  inspecoes: {
    listar: (obraId?: string) => request<Inspecao[]>(`/api/inspecoes${obraId ? `?obraId=${obraId}` : ''}`),
    obterDetalhe: (id: string) => request<InspecaoDetalhe>(`/api/inspecoes/${id}`),
    alterarResponsavel: (id: string, responsavelUsuarioId: string) =>
      request<void>(`/api/inspecoes/${id}/responsavel`, { method: 'PUT', body: JSON.stringify({ responsavelUsuarioId }) }),
    criar: (inspecao: NovaInspecao) =>
      request<{ id: string }>('/api/inspecoes', { method: 'POST', body: JSON.stringify(inspecao) }),
    // Só Administrador. Recusada quando a inspeção já gerou não conformidade — a mensagem do
    // servidor explica quantas e o que fazer (ver ExcluirInspecaoCommand).
    excluir: (id: string) => request<void>(`/api/inspecoes/${id}`, { method: 'DELETE' }),
    responderItem: (
      respostaId: string,
      statusItem: number,
      observacao?: string | null,
      responsavelUsuarioId?: string | null,
      prazo?: string | null,
      descricaoPersonalizada?: string | null,
      local?: string | null,
      planoDeAcao?: string | null,
    ) =>
      request<void>(`/api/inspecoes/respostas/${respostaId}`, {
        method: 'POST',
        body: JSON.stringify({
          statusItem,
          observacao,
          responsavelUsuarioId,
          prazo,
          descricaoPersonalizada,
          local,
          planoDeAcao,
        }),
      }),
    anexarFoto: async (respostaId: string, foto: File) => {
      const formData = new FormData();
      formData.append('foto', foto);
      formData.set('metadados', JSON.stringify(dadosEvidencia(foto, respostaId, { permitirArquivo: true })));
      const response = await fetch(`${API_BASE_URL}/api/inspecoes/respostas/${respostaId}/foto`, {
        method: 'POST',
        headers: await montarHeadersAuth(),
        body: formData,
      });
      if (!response.ok) {
        const corpo = await response.text().catch(() => '');
        throw new Error(extrairMensagemErro(corpo, response.status, response.statusText));
      }
    },
    baixarFoto: async (respostaId: string) => {
      const response = await fetch(`${API_BASE_URL}/api/inspecoes/respostas/${respostaId}/foto`, {
        headers: await montarHeadersAuth(),
      });
      if (!response.ok) {
        const corpo = await response.text().catch(() => '');
        throw new Error(extrairMensagemErro(corpo, response.status, response.statusText));
      }
      return response.blob();
    },
    // Evidência posterior (depois de resolvido o achado) — par dos dois métodos acima, pedido
    // "Patrulha de Segurança do Trabalho" (planilha do usuário, 31/08).
    anexarFotoDepois: async (respostaId: string, foto: File) => {
      const formData = new FormData();
      formData.append('foto', foto);
      formData.set('metadados', JSON.stringify(dadosEvidencia(foto, respostaId, { permitirArquivo: true })));
      const response = await fetch(`${API_BASE_URL}/api/inspecoes/respostas/${respostaId}/foto-depois`, {
        method: 'POST',
        headers: await montarHeadersAuth(),
        body: formData,
      });
      if (!response.ok) {
        const corpo = await response.text().catch(() => '');
        throw new Error(extrairMensagemErro(corpo, response.status, response.statusText));
      }
    },
    baixarFotoDepois: async (respostaId: string) => {
      const response = await fetch(`${API_BASE_URL}/api/inspecoes/respostas/${respostaId}/foto-depois`, {
        headers: await montarHeadersAuth(),
      });
      if (!response.ok) {
        const corpo = await response.text().catch(() => '');
        throw new Error(extrairMensagemErro(corpo, response.status, response.statusText));
      }
      return response.blob();
    },
    // 2ª foto do item (30/10/2026) — só online.
    anexarFotoAdicional: async (respostaId: string, foto: File) => {
      const formData = new FormData();
      formData.append('foto', foto);
      formData.set('metadados', JSON.stringify(dadosEvidencia(foto, respostaId, { permitirArquivo: true })));
      const response = await fetch(`${API_BASE_URL}/api/inspecoes/respostas/${respostaId}/fotos-adicionais/2`, {
        method: 'POST',
        headers: await montarHeadersAuth(),
        body: formData,
      });
      if (!response.ok) {
        const corpo = await response.text().catch(() => '');
        throw new Error(extrairMensagemErro(corpo, response.status, response.statusText));
      }
    },
    baixarFotoAdicional: async (fotoId: string) => {
      const response = await fetch(`${API_BASE_URL}/api/inspecoes/fotos-adicionais/${fotoId}`, {
        headers: await montarHeadersAuth(),
      });
      if (!response.ok) {
        const corpo = await response.text().catch(() => '');
        throw new Error(extrairMensagemErro(corpo, response.status, response.statusText));
      }
      return response.blob();
    },
    removerFotoAdicional: (fotoId: string) => request<void>(`/api/inspecoes/fotos-adicionais/${fotoId}`, { method: 'DELETE' }),
    encerrar: (id: string) => request<void>(`/api/inspecoes/${id}/encerrar`, { method: 'POST' }),
    // Envio do relatório por e-mail: sempre online (fetch direto), nunca entra na fila offline das inspeções.
    envioEmail: (id: string) => requestOnline<EnvioEmailInspecaoPainel>(`/api/inspecoes/${id}/envio-email`),
    enviarEmail: (id: string, corpo: EnviarEmailInspecaoRequest) =>
      requestOnline<EnvioEmailInspecao>(`/api/inspecoes/${id}/enviar-email`, { method: 'POST', body: JSON.stringify(corpo) }),
    removerContatoEmail: (contatoId: string) =>
      requestOnline<void>(`/api/inspecoes/contatos-email/${contatoId}`, { method: 'DELETE' }),
    // Aguardando assinatura (sem nenhuma assinatura ainda) → Em andamento, para corrigir um erro.
    reabrir: (id: string) => request<void>(`/api/inspecoes/${id}/reabrir`, { method: 'POST' }),
    // Adesivo de inspeção: sempre online (o PDF é gerado no servidor), nunca entra na fila offline.
    obterAdesivo: (id: string) => requestOnline<AdesivoInspecaoInfo>(`/api/inspecoes/${id}/adesivo`),
    gerarAdesivo: async (id: string, corpo: GerarAdesivoRequest): Promise<Blob> => {
      const response = await fetch(`${API_BASE_URL}/api/inspecoes/${id}/adesivo`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json', ...(await montarHeadersAuth()) },
        body: JSON.stringify(corpo),
      });
      if (!response.ok) {
        const texto = await response.text().catch(() => '');
        throw new Error(extrairMensagemErro(texto, response.status, response.statusText));
      }
      return response.blob();
    },
    baixarPdf: async (id: string) => {
      const response = await fetch(`${API_BASE_URL}/api/inspecoes/${id}/pdf`, { headers: await montarHeadersAuth() });
      if (!response.ok) {
        const corpo = await response.text().catch(() => '');
        throw new Error(extrairMensagemErro(corpo, response.status, response.statusText));
      }
      return response.blob();
    },
    gerarOcorrencia: (respostaId: string, body: {
      requisitoRelacionado?: string | null;
      local?: string | null;
      riscoId?: string | null;
      responsavelUsuarioId?: string | null;
      prazo?: string | null;
    }) =>
      request<{ id: string }>(`/api/inspecoes/respostas/${respostaId}/gerar-ocorrencia`, {
        method: 'POST',
        body: JSON.stringify(body),
      }),
  },
  // Alojamento em Inspeções (Tasks 2-5, 2026-09-15). adicionarMorador envia só o Guid cru como
  // corpo (o endpoint recebe `[FromBody] Guid trabalhadorId`, não um objeto envolvendo o campo).
  alojamentos: {
    listar: (obraId?: string) => request<AlojamentoResumo[]>(`/api/alojamentos${obraId ? `?obraId=${obraId}` : ''}`),
    criar: (nome: string, endereco: string | null, obraId: string) =>
      request<{ id: string }>('/api/alojamentos', {
        method: 'POST',
        body: JSON.stringify({ nome, endereco, obraId }),
      }),
    adicionarMorador: (alojamentoId: string, trabalhadorId: string) =>
      request<{ id: string }>(`/api/alojamentos/${alojamentoId}/moradores`, {
        method: 'POST',
        body: JSON.stringify(trabalhadorId),
      }),
    removerMorador: (alojamentoMoradorId: string) =>
      request<void>(`/api/alojamentos/moradores/${alojamentoMoradorId}`, { method: 'DELETE' }),
    obterConfiguracao: () => request<{ diasParaInspecaoAtrasada: number }>('/api/alojamentos/configuracao'),
    atualizarConfiguracao: (diasParaInspecaoAtrasada: number) =>
      request<void>('/api/alojamentos/configuracao', {
        method: 'PUT',
        body: JSON.stringify({ diasParaInspecaoAtrasada }),
      }),
    obterOuCriarInspecaoAtual: (alojamentoId: string) =>
      request<InspecaoAtual>(`/api/alojamentos/${alojamentoId}/inspecao-atual`, { method: 'POST' }),
    importarGrh: () =>
      request<ImportarAlojamentosGrhResultado>('/api/alojamentos/importar-grh', { method: 'POST' }),
  },
  veiculos: {
    listar: (obraId?: string, tipo?: number) => {
      const params = new URLSearchParams();
      if (obraId) params.set('obraId', obraId);
      if (tipo) params.set('tipo', String(tipo));
      const qs = params.toString();
      return request<VeiculoResumo[]>(`/api/veiculos${qs ? `?${qs}` : ''}`);
    },
    criar: (dados: DadosVeiculo) =>
      request<{ id: string }>('/api/veiculos', { method: 'POST', body: JSON.stringify(dados) }),
    atualizar: (id: string, dados: DadosVeiculo) =>
      request<void>(`/api/veiculos/${id}`, { method: 'PUT', body: JSON.stringify({ id, ...dados }) }),
    // Só Administrador (exclusão lógica; o histórico de inspeções é preservado).
    excluir: (id: string) => request<void>(`/api/veiculos/${id}`, { method: 'DELETE' }),
    obterOuCriarInspecaoAtual: (veiculoId: string) =>
      request<InspecaoAtual>(`/api/veiculos/${veiculoId}/inspecao-atual`, { method: 'POST' }),
  },
  cameras: {
    acesso: () => request<{ permitido: boolean }>('/api/cameras/acesso'),
    listar: (obraId?: string) => request<CameraResumo[]>(`/api/cameras${obraId ? `?obraId=${obraId}` : ''}`),
    criar: (dados: DadosCamera) =>
      request<{ id: string }>('/api/cameras', { method: 'POST', body: JSON.stringify(dados) }),
    atualizar: (id: string, dados: Omit<DadosCamera, 'obraId'>) =>
      request<void>(`/api/cameras/${id}`, { method: 'PUT', body: JSON.stringify({ id, ...dados }) }),
    excluir: (id: string) => request<void>(`/api/cameras/${id}`, { method: 'DELETE' }),

    // Agentes do PC da obra. O segredo sai uma vez, na resposta de criarAgente.
    listarAgentes: (obraId?: string) =>
      request<AgenteCamera[]>(`/api/cameras/agentes${obraId ? `?obraId=${obraId}` : ''}`),
    criarAgente: (obraId: string, nome: string) =>
      request<RegistroAgenteCamera>('/api/cameras/agentes', { method: 'POST', body: JSON.stringify({ obraId, nome }) }),
    revogarAgente: (id: string) => request<void>(`/api/cameras/agentes/${id}`, { method: 'DELETE' }),

    // Equipamentos (câmera física). A senha só entra por criar ou definirSenhaEquipamento e nunca volta.
    listarEquipamentos: (obraId?: string) =>
      request<EquipamentoCamera[]>(`/api/cameras/equipamentos${obraId ? `?obraId=${obraId}` : ''}`),
    criarEquipamento: (dados: DadosEquipamentoCamera & { obraId: string; senha?: string | null }) =>
      request<{ id: string }>('/api/cameras/equipamentos', { method: 'POST', body: JSON.stringify(dados) }),
    // Trocando o endereço (host) a senha precisa ir junto; sem trocar o endereço ela é opcional e só grava, nunca volta.
    atualizarEquipamento: (id: string, dados: DadosEquipamentoCamera & { senha?: string | null }) =>
      request<void>(`/api/cameras/equipamentos/${id}`, { method: 'PUT', body: JSON.stringify({ id, ...dados }) }),
    definirSenhaEquipamento: (id: string, senha: string) =>
      request<void>(`/api/cameras/equipamentos/${id}/senha`, { method: 'PUT', body: JSON.stringify({ senha }) }),

    // "Testar conexão": só cria o pedido (202 com o id); o agente executa e a tela consulta o resultado.
    testarConexaoDaCamera: (cameraId: string) =>
      request<{ id: string }>(`/api/cameras/${cameraId}/teste-conexao`, { method: 'POST' }),
    // parteImagem vai junto para a miniatura do teste sair recortada mesmo antes de salvar.
    testarConexaoDoEquipamento: (equipamentoId: string, canal: number, stream: number, parteImagem = 0) =>
      request<{ id: string }>(`/api/cameras/equipamentos/${equipamentoId}/teste-conexao`, {
        method: 'POST',
        body: JSON.stringify({ canal, stream, parteImagem }),
      }),

    // "Ver ao vivo": fetch direto (e não request) porque o quadro é imagem e os códigos de recusa precisam chegar à tela.
    // Nenhuma URL carrega token; a autenticação vai só no cabeçalho.
    aoVivo: {
      iniciar: async (
        cameraId: string,
        signal?: AbortSignal,
        aoAutenticar?: (headers: Record<string, string>) => void,
      ): Promise<ResultadoIniciarAoVivo> => {
        const headers = await montarHeadersAuth();
        aoAutenticar?.(headers);
        const response = await fetch(`${API_BASE_URL}/api/cameras/${cameraId}/ao-vivo`, {
          method: 'POST',
          headers,
          signal,
        });
        if (response.ok) return { ok: true, sessao: (await response.json()) as SessaoAoVivoCamera };
        if (response.status === 404 || response.status === 409 || response.status === 429) {
          return { ok: false, status: response.status, codigo: await lerCampoJson(response, 'codigo') };
        }
        const corpo = await response.text().catch(() => '');
        throw new Error(extrairMensagemErro(corpo, response.status, response.statusText));
      },
      quadro: async (
        sessaoId: string,
        apos: number | null,
        signal?: AbortSignal,
        aoAutenticar?: (headers: Record<string, string>) => void,
      ): Promise<ResultadoQuadroAoVivo> => {
        const qs = apos === null ? '' : `?apos=${apos}`;
        let response: Response;
        try {
          const headers = await montarHeadersAuth();
          aoAutenticar?.(headers);
          response = await fetch(`${API_BASE_URL}/api/cameras/ao-vivo/${sessaoId}/quadro${qs}`, {
            headers,
            cache: 'no-store',
            signal,
          });
        } catch (e) {
          if (e instanceof DOMException && e.name === 'AbortError') throw e;
          return { tipo: 'erro', status: 0 };
        }
        if (response.status === 200) {
          const cabecalho = response.headers.get('X-Quadro-Sequencia');
          const sequencia = cabecalho === null ? NaN : Number(cabecalho);
          return {
            tipo: 'quadro',
            imagem: await response.blob(),
            sequencia: Number.isFinite(sequencia) ? sequencia : null,
            capturadoEm: response.headers.get('X-Capturado-Em'),
          };
        }
        if (response.status === 204) return { tipo: 'semNovo' };
        if (response.status === 202) return { tipo: 'aguardando' };
        if (response.status === 410) return { tipo: 'encerrada', motivo: await lerCampoJson(response, 'motivo') };
        // 404 (a sessão não existe mais) conta como encerrada; o resto é falha passageira (rede, 5xx, 429).
        if (response.status === 404) return { tipo: 'encerrada', motivo: 'encerrada' };
        return { tipo: 'erro', status: response.status };
      },
      // keepalive: a requisição termina mesmo se a página estiver fechando. Falha aqui é ignorada (o servidor encerra sozinho).
      // Com cabecalhos (os do último pedido, guardados em memória) o fetch sai na hora, sem await antes: é o que funciona
      // no pagehide. Sem eles, busca o token (pode não dar tempo se a página já estiver fechando).
      encerrar: async (sessaoId: string, cabecalhos?: Record<string, string>): Promise<void> => {
        try {
          await fetch(`${API_BASE_URL}/api/cameras/ao-vivo/${sessaoId}/encerrar`, marcarSilenciosa({
            method: 'POST',
            headers: cabecalhos ?? (await montarHeadersAuth()),
            keepalive: true,
          }));
        } catch {
          // Sem rede ou página fechando: o servidor encerra por inatividade em 60 s.
        }
      },
    },
    // A miniatura vem só na primeira consulta depois da resposta do agente: quem chama guarda na memória.
    obterTesteConexao: (id: string) => request<TesteConexaoCamera>(`/api/cameras/testes-conexao/${id}`),

    // multipart: campos "Foto" (JPEG) e "CapturadaEm" (ISO 8601). Sem Content-Type manual:
    // o navegador define o boundary.
    analisarQuadro: (id: string, foto: Blob, capturadaEm: Date, signal?: AbortSignal) => {
      const formData = new FormData();
      formData.append('Foto', foto, 'quadro.jpg');
      formData.append('CapturadaEm', capturadaEm.toISOString());
      return enviarFormulario<ResultadoQuadro>(`/api/cameras/${id}/quadros`, formData, signal);
    },

    listarOcorrencias: (filtro: FiltroOcorrenciasEpi) => {
      const qs = new URLSearchParams();
      if (filtro.obraId) qs.set('obraId', filtro.obraId);
      if (filtro.cameraId) qs.set('cameraId', filtro.cameraId);
      if (filtro.de) qs.set('de', filtro.de);
      if (filtro.ate) qs.set('ate', filtro.ate);
      if (filtro.situacao) qs.set('situacao', String(filtro.situacao));
      if (filtro.tipo) qs.set('tipo', filtro.tipo);
      if (filtro.registro) qs.set('registro', filtro.registro);
      const s = qs.toString();
      return request<OcorrenciaEpi[]>(`/api/cameras/ocorrencias${s ? `?${s}` : ''}`);
    },

    baixarFotoOcorrencia: (id: string) => baixarArquivoRelatorio(`/api/cameras/ocorrencias/${id}/foto`),

    vincularTrabalhador: (id: string, trabalhadorId: string | null) =>
      request<void>(`/api/cameras/ocorrencias/${id}/trabalhador`, {
        method: 'PUT',
        body: JSON.stringify({ trabalhadorId }),
      }),
    definirSituacao: (id: string, situacao: number) =>
      request<void>(`/api/cameras/ocorrencias/${id}/situacao`, {
        method: 'PUT',
        body: JSON.stringify({ situacao }),
      }),
  },
  // Temas de inspeção criados pelo usuário (card "+" da aba Inspeções).
  temasInspecao: {
    listar: (obraId?: string) => request<TemaInspecaoResumo[]>(`/api/temas-inspecao${obraId ? `?obraId=${obraId}` : ''}`),
    criar: (nome: string, itens: NovoTemaInspecaoItem[], periodicidadeDiasPadrao?: number | null) =>
      request<{ id: string }>('/api/temas-inspecao', { method: 'POST', body: JSON.stringify({ nome, itens, periodicidadeDiasPadrao: periodicidadeDiasPadrao ?? null }) }),
    listarItens: (temaId: string, obraId?: string) =>
      request<ItemInspecionavelResumo[]>(`/api/temas-inspecao/${temaId}/itens${obraId ? `?obraId=${obraId}` : ''}`),
    criarItem: (
      temaId: string,
      dados: {
        obraId: string;
        identificacao: string;
        descricao?: string | null;
        periodicidadeInspecaoDias?: number | null;
        responsavelInspecaoUsuarioId?: string | null;
        dados?: DadosItemInspecionavel | null;
      },
    ) => request<{ id: string }>(`/api/temas-inspecao/${temaId}/itens`, { method: 'POST', body: JSON.stringify(dados) }),
    atualizarItem: (
      itemId: string,
      dados: { descricao?: string | null; periodicidadeInspecaoDias: number | null; responsavelInspecaoUsuarioId: string | null; dados?: DadosItemInspecionavel | null },
    ) => request<void>(`/api/temas-inspecao/itens/${itemId}`, { method: 'PUT', body: JSON.stringify(dados) }),
    baixarEtiquetas: async (temaId: string, filtro: { obraId?: string; setor?: string; itemId?: string }) => {
      const q = new URLSearchParams(Object.entries(filtro).filter(([, v]) => v) as [string, string][]);
      const blob = await baixarBlobOuNulo(`/api/temas-inspecao/${temaId}/etiquetas?${q}`);
      if (!blob) throw new Error('Não foi possível gerar as etiquetas.');
      return blob;
    },
    // Só Administrador (exclusão lógica; o histórico de inspeções é preservado).
    excluirItem: (itemId: string) => request<void>(`/api/temas-inspecao/itens/${itemId}`, { method: 'DELETE' }),
    obterOuCriarInspecaoAtual: (itemId: string) =>
      request<InspecaoAtual>(`/api/temas-inspecao/itens/${itemId}/inspecao-atual`, { method: 'POST' }),
  },
  ordensServico: {
    obterMinuta: (trabalhadorId: string) => request<MinutaOrdemServico>(`/api/trabalhadores/${trabalhadorId}/ordem-servico/minuta`),
    listar: (trabalhadorId: string) => request<OrdemServicoEmitida[]>(`/api/trabalhadores/${trabalhadorId}/ordem-servico`),
    emitir: (trabalhadorId: string) =>
      request<OrdemServicoEmitida>(`/api/trabalhadores/${trabalhadorId}/ordem-servico`, { method: 'POST' }),
    baixarPdf: async (trabalhadorId: string, ordemServicoId: string) => {
      const response = await fetch(`${API_BASE_URL}/api/trabalhadores/${trabalhadorId}/ordem-servico/${ordemServicoId}/pdf`, { headers: await montarHeadersAuth() });
      if (!response.ok) {
        const corpo = await response.text().catch(() => '');
        throw new Error(extrairMensagemErro(corpo, response.status, response.statusText));
      }
      return response.blob();
    },
  },
  materiaisApoio: {
    listar: (categoria?: string) =>
      request<MaterialApoio[]>(`/api/materiaisapoio${categoria ? `?categoria=${encodeURIComponent(categoria)}` : ''}`),
    // Retorna o Blob (não uma URL direta): o endpoint exige autenticação, então uma tag <img src>
    // apontando pra API não carregaria os headers — a página busca o blob via fetch autenticado e
    // monta um object URL local pra pré-visualização/download (mesmo padrão de baixarFoto acima).
    baixarConteudo: async (id: string) => {
      const response = await fetch(`${API_BASE_URL}/api/materiaisapoio/${id}/conteudo`, {
        headers: await montarHeadersAuth(),
      });
      if (!response.ok) {
        const corpo = await response.text().catch(() => '');
        throw new Error(extrairMensagemErro(corpo, response.status, response.statusText));
      }
      return response.blob();
    },
    criar: async (nome: string, categoria: string | null, arquivo: File, dados?: DadosDocumentoSst) => {
      const formData = new FormData();
      formData.append('nome', nome);
      if (categoria) formData.append('categoria', categoria);
      if (dados) {
        formData.append('tipo', String(dados.tipo));
        if (dados.codigo) formData.append('codigo', dados.codigo);
        if (dados.revisao) formData.append('revisao', dados.revisao);
        if (dados.situacao) formData.append('situacao', String(dados.situacao));
        if (dados.formaConsulta) formData.append('formaConsulta', dados.formaConsulta);
        formData.append('incluirEmTodasOs', String(dados.incluirEmTodasOs));
      }
      formData.append('arquivo', arquivo);
      const response = await fetch(`${API_BASE_URL}/api/materiaisapoio`, {
        method: 'POST',
        headers: await montarHeadersAuth(),
        body: formData,
      });
      if (!response.ok) {
        const corpo = await response.text().catch(() => '');
        throw new Error(extrairMensagemErro(corpo, response.status, response.statusText));
      }
      return response.json() as Promise<{ id: string }>;
    },
    excluir: (id: string) => request<void>(`/api/materiaisapoio/${id}`, { method: 'DELETE' }),
    atualizar: (id: string, nome: string, dados: Omit<DadosDocumentoSst, 'tipo'>) =>
      request<void>(`/api/materiaisapoio/${id}`, { method: 'PUT', body: JSON.stringify({ id, nome, ...dados }) }),
  },
  dds: {
    temasAgendados: (obraId: string, data: string) =>
      request<TemaDdsAgendado[]>(`/api/dds/temas-agendados?obraId=${obraId}&data=${encodeURIComponent(data.slice(0, 10))}`),
    listar: (obraId?: string) => request<Dds[]>(`/api/dds${obraId ? `?obraId=${obraId}` : ''}`),
    obterDetalhe: (id: string) => request<DdsDetalhe>(`/api/dds/${id}`),
    listarFuncionarios: (id: string) => request<DdsFuncionario[]>(`/api/dds/${id}/funcionarios-disponiveis`),
    atualizarFuncionarios: (id: string, trabalhadoresIds: string[]) =>
      request<DdsDetalhe>(`/api/dds/${id}/funcionarios-selecionados`, { method: 'PUT', body: JSON.stringify({ trabalhadoresIds }) }),
    criar: (dds: NovaDds) => request<{ id: string }>('/api/dds', { method: 'POST', body: JSON.stringify(dds) }),
    // Dia sem expediente — feriado, folga, obra parada (pedido do usuário, 03/09): registra o dia
    // com a justificativa do responsável em vez de forçar um DDS ou deixar o dia em branco.
    registrarSemExpediente: (ddsSemanalId: string, data: string, motivo: string) =>
      request<{ id: string }>('/api/dds/sem-expediente', {
        method: 'POST',
        body: JSON.stringify({ ddsSemanalId, data, motivo }),
      }),
    marcarItem: (itemId: string, verificado: boolean) =>
      request<void>(`/api/dds/itens/${itemId}/marcar`, { method: 'POST', body: JSON.stringify({ verificado }) }),
    // Presença exclusivamente por biometria (2026-08-31, pedido do usuário) — dispositivoId/
    // segredoDispositivo vêm do agente local (fetch a /api/dispositivo), nunca de localStorage;
    // score é o resultado do match 1:N já feito pelo agente (ver capturarDigitalLocal).
    // 05/11: a localização do aparelho vai junto (evidência da assinatura, como no EPI).
    registrarParticipante: async (ddsId: string, trabalhadorId: string, credencial: CredencialLeitura, score: number, imagemDigital?: string | null) => {
      const localizacao = localizacaoParaCorpo(await obterLocalizacaoAssinatura());
      return request<{ id: string }>(`/api/dds/${ddsId}/participantes`, {
        method: 'POST',
        body: JSON.stringify({ trabalhadorId, ...credencial, score, imagemDigital: imagemDigital ?? null, localizacao }),
      });
    },
    // Presença por reconhecimento facial: a foto é identificada no servidor (grupo da obra do DDS) e o
    // rosto precisa ser do funcionário informado. Erros de rejeição vêm como { erro, motivo } no corpo.
    registrarParticipanteFacial: async (ddsId: string, trabalhadorId: string, foto: File) => {
      const formData = new FormData();
      formData.append('TrabalhadorId', trabalhadorId);
      formData.append('Foto', foto);
      await anexarLocalizacaoPresenca(formData);
      const response = await fetch(`${API_BASE_URL}/api/dds/${ddsId}/participantes/facial`, {
        method: 'POST',
        headers: await montarHeadersAuth(),
        body: formData,
      });
      if (!response.ok) {
        const corpo = await response.text().catch(() => '');
        throw new Error(`${response.status} ${response.statusText}: ${corpo}`);
      }
      return (await response.json()) as { id: string };
    },
    // Fila facial: só a foto vai; o servidor descobre quem é (1:N, dentro da obra do DDS) e recusa
    // leituras ambíguas. Devolve jaConfirmado quando a presença já tinha sido registrada.
    registrarParticipanteFacialFila: async (ddsId: string, foto: File) => {
      const formData = new FormData();
      formData.append('Foto', foto);
      await anexarLocalizacaoPresenca(formData);
      const response = await fetch(`${API_BASE_URL}/api/dds/${ddsId}/participantes/facial-fila`, {
        method: 'POST',
        headers: await montarHeadersAuth(),
        body: formData,
      });
      if (!response.ok) {
        const corpo = await response.text().catch(() => '');
        throw new Error(`${response.status} ${response.statusText}: ${corpo}`);
      }
      return (await response.json()) as ResultadoPresencaFacialFila;
    },
    encerrar: (id: string) => request<void>(`/api/dds/${id}/encerrar`, { method: 'POST' }),
    // PDF gerado sob demanda no servidor a partir do estado atual — não faz sentido cachear para
    // uso offline (ficaria sempre desatualizado assim que o DDS mudasse). Segue fetch direto.
    baixarPdf: async (id: string) => {
      const response = await fetch(`${API_BASE_URL}/api/dds/${id}/pdf`, { headers: await montarHeadersAuth() });
      if (!response.ok) {
        const corpo = await response.text().catch(() => '');
        throw new Error(extrairMensagemErro(corpo, response.status, response.statusText));
      }
      return response.blob();
    },
    baixarFotoParticipante: async (participanteId: string) => {
      const authHeaders = await montarHeadersAuth();
      return syncFetchBlob(`/api/dds/participantes/${participanteId}/foto`, authHeaders);
    },
    // Evidências fotográficas do registro diário (3 obrigatórias para encerrar, ver EncerrarDdsCommand).
    // Slot fixo por ordem (04/09) — reanexar no mesmo quadro substitui a foto existente.
    anexarFotoEvidencia: async (ddsId: string, ordem: number, foto: File) => {
      const formData = new FormData();
      formData.append('foto', foto);
      formData.set('metadados', JSON.stringify(dadosEvidencia(foto, ddsId)));
      formData.append('ordem', String(ordem));
      const authHeaders = await montarHeadersAuth();
      return syncMutateMultipart<{ id: string }>(`/api/dds/${ddsId}/fotos-evidencia`, formData, authHeaders);
    },
    baixarFotoEvidencia: async (fotoId: string) => {
      const authHeaders = await montarHeadersAuth();
      return syncFetchBlob(`/api/dds/fotos-evidencia/${fotoId}`, authHeaders);
    },
    removerFotoEvidencia: (fotoId: string) => request<void>(`/api/dds/fotos-evidencia/${fotoId}`, { method: 'DELETE' }),
  },
  ddsSemanal: {
    listar: (obraId?: string) => request<DdsSemanal[]>(`/api/ddssemanal${obraId ? `?obraId=${obraId}` : ''}`),
    obterDetalhe: (id: string) => request<DdsSemanalDetalhe>(`/api/ddssemanal/${id}`),
    criar: (semanal: NovaDdsSemanal) =>
      request<{ id: string }>('/api/ddssemanal', { method: 'POST', body: JSON.stringify(semanal) }),
    encerrar: (id: string, body?: { responsavelEmpresaTerceirizadaNome?: string | null; responsavelEmpresaTerceirizadaFuncao?: string | null }) =>
      request<void>(`/api/ddssemanal/${id}/encerrar`, { method: 'POST', body: JSON.stringify(body ?? {}) }),
    // Assinatura com um clique do usuário logado em um dos dois campos do documento semanal.
    assinar: (id: string, campo: 'responsavel-dds' | 'responsavel-obra-sst') =>
      request<void>(`/api/ddssemanal/${id}/assinar/${campo}`, { method: 'POST' }),
    baixarPdf: async (id: string) => {
      const response = await fetch(`${API_BASE_URL}/api/ddssemanal/${id}/pdf`, { headers: await montarHeadersAuth() });
      if (!response.ok) {
        const corpo = await response.text().catch(() => '');
        throw new Error(extrairMensagemErro(corpo, response.status, response.statusText));
      }
      return response.blob();
    },
    // "Baixar semana": DDS semanal + os diários com lista de presença, num PDF só.
    baixarSemanaCompleta: async (id: string) => {
      const response = await fetch(`${API_BASE_URL}/api/ddssemanal/${id}/pdf-completo`, { headers: await montarHeadersAuth() });
      if (!response.ok) {
        const corpo = await response.text().catch(() => '');
        throw new Error(extrairMensagemErro(corpo, response.status, response.statusText));
      }
      return response.blob();
    },
  },
  catalogoTemasDds: {
    listar: () => request<CatalogoTemaDds[]>('/api/catalogotemasdds'),
    criar: (nome: string, descricao?: string | null) =>
      request<{ id: string }>('/api/catalogotemasdds', { method: 'POST', body: JSON.stringify({ nome, descricao }) }),
    atualizar: (id: string, nome: string, descricao?: string | null) =>
      request<void>(`/api/catalogotemasdds/${id}`, { method: 'PUT', body: JSON.stringify({ nome, descricao }) }),
    excluir: (id: string) => request<void>(`/api/catalogotemasdds/${id}`, { method: 'DELETE' }),
  },
  cronogramasMensaisDds: {
    obter: (obraId: string, ano: number, mes: number) =>
      request<CronogramaMensalDds>(`/api/cronogramasmensaisdds/${obraId}/${ano}/${mes}`),
    salvar: (obraId: string, ano: number, mes: number, versao: number, dias: DiaCronogramaDds[]) =>
      request<CronogramaMensalDds>(`/api/cronogramasmensaisdds/${obraId}/${ano}/${mes}`, {
        method: 'PUT', body: JSON.stringify({ versao, dias: dias.map(d => ({ data: d.data, temasIds: d.temas.map(t => t.catalogoTemaDdsId) })) }),
      }),
    pdf: async (id: string, versao: number, semanaCompleta: boolean, emitir: boolean) => {
      const response = await fetch(`${API_BASE_URL}/api/cronogramasmensaisdds/${id}/pdf`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json', ...await montarHeadersAuth() },
        body: JSON.stringify({ versao, semanaCompleta, emitir }),
      });
      if (!response.ok) throw new Error(extrairMensagemErro(await response.text(), response.status, response.statusText));
      return response.blob();
    },
    revisaoPdf: async (id: string, revisaoId: string) => {
      const response = await fetch(`${API_BASE_URL}/api/cronogramasmensaisdds/${id}/revisoes/${revisaoId}/pdf`, { headers: await montarHeadersAuth() });
      if (!response.ok) throw new Error(extrairMensagemErro(await response.text(), response.status, response.statusText));
      return response.blob();
    },
  },
  assinatura: {
    // Dos ids da lista, quais já estão travados pela assinatura (editar/excluir somem da tela). Mesma regra
    // do servidor (ProtecaoDocumentoAssinado): EPI/uniforme/inspeção na 1ª assinatura; APR/PT/treinamento/DDS
    // ao finalizar.
    listarRegistrosTravados: (entidadeTipo: TipoRegistroTravavel, ids: string[]) =>
      ids.length === 0
        ? Promise.resolve<string[]>([])
        : request<string[]>('/api/documentos/registros-travados', { method: 'POST', body: JSON.stringify({ entidadeTipo, ids }) }),
    // Entregas de EPI: quem já assinou como técnico (entregador) e como funcionário (recebedor), por entrega.
    listarSituacaoEntregasEpi: (ids: string[]) =>
      ids.length === 0
        ? Promise.resolve<SituacaoAssinaturaEntregaEpi[]>([])
        : request<SituacaoAssinaturaEntregaEpi[]>('/api/documentos/situacao-entregas-epi', { method: 'POST', body: JSON.stringify({ ids }) }),
    // Fecha o documento para novas assinaturas e gera o comprovante com o hash (permissão assinatura:finalizar).
    finalizar: (documentoId: string) =>
      request<DocumentoAssinatura>(`/api/documentos/${documentoId}/finalizar`, { method: 'POST' }),
    obter: async (entidadeTipo: string, entidadeId: string) => {
      const query = new URLSearchParams({ entidadeTipo, entidadeId });
      const response = await fetch(`${API_BASE_URL}/api/documentos?${query.toString()}`, {
        headers: await montarHeadersAuth(),
      });
      if (response.status === 404) return null;
      if (!response.ok) {
        const corpo = await response.text().catch(() => '');
        throw new Error(extrairMensagemErro(corpo, response.status, response.statusText));
      }
      return (await response.json()) as DocumentoAssinatura;
    },
    criar: (entidadeTipo: string, entidadeId: string) =>
      request<{ id: string }>('/api/documentos', {
        method: 'POST',
        body: JSON.stringify({ entidadeTipo, entidadeId }),
      }),
    // Assinatura em um clique do usuário logado (entregador) — sem uid/pin, o backend resolve o
    // trabalhador a partir da sessão autenticada (claim "oid" do Entra ID).
    // A geolocalização do aparelho vai junto (log de assinaturas); nunca bloqueia a assinatura.
    assinarComSessao: async (documentoId: string) => {
      const localizacao = localizacaoParaCorpo(await obterLocalizacaoAssinatura());
      return request<DocumentoSignatario>(`/api/documentos/${documentoId}/assinar/sessao`, {
        method: 'POST',
        body: JSON.stringify({ localizacao }),
      });
    },
    // Autenticação via biometria digital local (Futronic FS80H) — dispositivoId/segredoDispositivo
    // vêm do agente local (fetch a /api/dispositivo), nunca de localStorage.
    autenticarBiometriaLocal: async (documentoId: string, credencial: CredencialLeitura, trabalhadorId: string, score: number, imagemDigital?: string | null) => {
      const localizacao = localizacaoParaCorpo(await obterLocalizacaoAssinatura());
      return request<DocumentoSignatario>(`/api/documentos/${documentoId}/autenticacao/biometria-local`, {
        method: 'POST',
        body: JSON.stringify({ ...credencial, trabalhadorId, score, imagemDigital: imagemDigital ?? null, localizacao }),
      });
    },
    // Técnico da Ordem de Serviço (16/11/2026): só digital ou facial, em rotas próprias (a assinatura pelo login saiu).
    // Dentro de uma integração quem assina é o instrutor; fora, o técnico/engenheiro de segurança da obra da OS.
    assinarTecnicoOsDigital: async (documentoId: string, credencial: CredencialLeitura, trabalhadorId: string, score: number, imagemDigital?: string | null) => {
      const localizacao = localizacaoParaCorpo(await obterLocalizacaoAssinatura());
      return request<DocumentoSignatario>(`/api/documentos/${documentoId}/tecnico-os/biometria-local`, {
        method: 'POST',
        body: JSON.stringify({ ...credencial, trabalhadorId, score, imagemDigital: imagemDigital ?? null, localizacao }),
      });
    },
    // Fim do login (10/12/2026): técnico/engenheiro de segurança por facial (EPI, devolução, uniforme, DDS semanal,
    // inspeção, ocorrência). No DDS semanal, papelDdsSemanal diz qual campo (1 ou 2).
    // Offline-aware como a facial do funcionário: sem sinal, entra na fila e lança MutacaoEnfileiradaOfflineError.
    assinarResponsavelFacial: async (documentoId: string, foto: File, papelDdsSemanal?: 1 | 2) => {
      const formData = new FormData();
      formData.append('foto', foto);
      anexarDadosFoto(formData, foto);
      formData.append('capturadaEm', new Date().toISOString());
      if (papelDdsSemanal) formData.append('papelDdsSemanal', String(papelDdsSemanal));
      const localizacao = await obterLocalizacaoAssinatura();
      formData.append('localizacaoStatus', String(localizacao.status));
      if (localizacao.latitude != null) formData.append('latitude', String(localizacao.latitude));
      if (localizacao.longitude != null) formData.append('longitude', String(localizacao.longitude));
      if (localizacao.precisaoMetros != null) formData.append('precisaoMetros', String(localizacao.precisaoMetros));
      return syncMutateMultipart<DocumentoSignatario>(
        `/api/documentos/${documentoId}/responsavel/facial`, formData, await montarHeadersAuth(),
      );
    },
    assinarTecnicoOsFacial: (documentoId: string, foto: File) =>
      enviarFotoAssinaturaFacial<DocumentoSignatario>(`/api/documentos/${documentoId}/tecnico-os/facial`, foto, true),
    // Assinatura via reconhecimento facial (Azure Face API) — multipart e offline-aware, mesmo
    // padrão de anexarFotoEvidencia (DDS): syncMutateMultipart enfileira sozinho se faltar conexão.
    autenticarFacial: async (documentoAssinaturaId: string, obraId: string, foto: File) => {
      const formData = new FormData();
      formData.append('obraId', obraId);
      formData.append('foto', foto);
      anexarDadosFoto(formData, foto);
      // Hora da foto, declarada pelo aparelho: se ela ficar na fila offline, o registro mostra quando foi
      // tirada, e não só quando chegou ao servidor.
      formData.append('capturadaEm', new Date().toISOString());
      // Geolocalização no momento da assinatura (log de assinaturas), como campos do formulário.
      const localizacao = await obterLocalizacaoAssinatura();
      formData.append('localizacaoStatus', String(localizacao.status));
      if (localizacao.latitude != null) formData.append('latitude', String(localizacao.latitude));
      if (localizacao.longitude != null) formData.append('longitude', String(localizacao.longitude));
      if (localizacao.precisaoMetros != null) formData.append('precisaoMetros', String(localizacao.precisaoMetros));
      const authHeaders = await montarHeadersAuth();
      return syncMutateMultipart<DocumentoSignatario>(
        `/api/documentos/${documentoAssinaturaId}/autenticacao/facial`, formData, authHeaders,
      );
    },
    listar: (filtros?: { entidadeTipo?: string; status?: number; dataInicio?: string; dataFim?: string }) => {
      const query = new URLSearchParams();
      if (filtros?.entidadeTipo) query.set('entidadeTipo', filtros.entidadeTipo);
      if (filtros?.status) query.set('status', String(filtros.status));
      if (filtros?.dataInicio) query.set('dataInicio', filtros.dataInicio);
      if (filtros?.dataFim) query.set('dataFim', filtros.dataFim);
      const suffix = query.toString();
      return request<DocumentoAssinaturaResumo[]>(`/api/documentos/listar${suffix ? `?${suffix}` : ''}`);
    },
    baixarPdf: async (id: string) => {
      const response = await fetch(`${API_BASE_URL}/api/documentos/${id}/pdf`, { headers: await montarHeadersAuth() });
      if (!response.ok) {
        const corpo = await response.text().catch(() => '');
        throw new Error(extrairMensagemErro(corpo, response.status, response.statusText));
      }
      return response.blob();
    },
    baixarFotoEvidencia: async (signatarioId: string) => {
      const response = await fetch(`${API_BASE_URL}/api/documentos/signatarios/${signatarioId}/foto`, { headers: await montarHeadersAuth() });
      if (!response.ok) {
        const corpo = await response.text().catch(() => '');
        throw new Error(extrairMensagemErro(corpo, response.status, response.statusText));
      }
      return response.blob();
    },
  },
  ativos: {
    listar: (obraId?: string, tipoAtivo?: number) => {
      const params = new URLSearchParams();
      if (obraId) params.set('obraId', obraId);
      if (tipoAtivo) params.set('tipoAtivo', String(tipoAtivo));
      const query = params.toString();
      return request<AtivoSst[]>(`/api/ativos${query ? `?${query}` : ''}`);
    },
    obterDetalhe: (id: string) => request<AtivoSst>(`/api/ativos/${id}`),
    criar: (ativo: NovoAtivoSst) =>
      request<{ id: string }>('/api/ativos', { method: 'POST', body: JSON.stringify(ativo) }),
    atualizar: (id: string, ativo: AtivoSst) =>
      request<void>(`/api/ativos/${id}`, { method: 'PUT', body: JSON.stringify(ativo) }),
    excluir: (id: string) => request<void>(`/api/ativos/${id}`, { method: 'DELETE' }),
  },
  naoConformidades: {
    listar: (status?: number, obraId?: string) => {
      const params = new URLSearchParams();
      if (status) params.set('status', String(status));
      if (obraId) params.set('obraId', obraId);
      const query = params.toString();
      return request<NaoConformidade[]>(`/api/naoconformidades${query ? `?${query}` : ''}`);
    },
    obterDetalhe: (id: string) => request<NaoConformidadeDetalhe>(`/api/naoconformidades/${id}`),
    criar: (nc: NovaNaoConformidade) =>
      request<{ id: string }>('/api/naoconformidades', { method: 'POST', body: JSON.stringify(nc) }),
    atualizar: (id: string, nc: AtualizarNaoConformidadePayload) =>
      request<void>(`/api/naoconformidades/${id}`, { method: 'PUT', body: JSON.stringify(nc) }),
    excluir: (id: string) => request<void>(`/api/naoconformidades/${id}`, { method: 'DELETE' }),
    enviar: (id: string) =>
      request<void>(`/api/naoconformidades/${id}/enviar`, { method: 'POST' }),
    responder: (id: string, body: {
      descricaoAcao: string;
      responsavelExecucaoId?: string | null;
      prioridade: number;
      prazo?: string | null;
      justificativaPrazo?: string | null;
    }) =>
      request<{ acaoId: string }>(`/api/naoconformidades/${id}/responder`, {
        method: 'POST',
        body: JSON.stringify(body),
      }),
    registrarConclusao: (id: string, descricaoConclusao?: string | null) =>
      request<void>(`/api/naoconformidades/${id}/registrar-conclusao`, {
        method: 'POST',
        body: JSON.stringify({ descricaoConclusao }),
      }),
    devolver: (id: string, motivo: string) =>
      request<void>(`/api/naoconformidades/${id}/devolver`, {
        method: 'POST',
        body: JSON.stringify({ motivo }),
      }),
    encerrar: (id: string, validadoPorUsuarioId: string, observacoesEncerramento?: string | null) =>
      request<void>(`/api/naoconformidades/${id}/encerrar`, {
        method: 'POST',
        body: JSON.stringify({ validadoPorUsuarioId, observacoesEncerramento }),
      }),
  },
  acoesPlano: {
    listar: (origemTipo: string, origemId: string) =>
      request<AcaoPlano[]>(`/api/acoesplano?origemTipo=${origemTipo}&origemId=${origemId}`),
    criar: (acao: NovaAcaoPlano) =>
      request<{ id: string }>('/api/acoesplano', { method: 'POST', body: JSON.stringify(acao) }),
    atualizar: (id: string, acao: AtualizarAcaoPlanoPayload) =>
      request<void>(`/api/acoesplano/${id}`, { method: 'PUT', body: JSON.stringify(acao) }),
    excluir: (id: string) => request<void>(`/api/acoesplano/${id}`, { method: 'DELETE' }),
    validar: (id: string, validadoPorUsuarioId: string) =>
      request<void>(`/api/acoesplano/${id}/validar`, {
        method: 'POST',
        body: JSON.stringify({ validadoPorUsuarioId }),
      }),
  },
  acidentes: {
    planoSugerido: (dados: PlanoSugeridoOcorrenciaRequisicao) =>
      request<PlanoAcaoSugerido>('/api/acidentes/plano-sugerido', { method: 'POST', body: JSON.stringify(dados) }),
    relatoTexto: (obraId: string, relato: string, complementos: RespostaPerguntaRelato[] = []) =>
      request<RelatoOcorrenciaResposta>('/api/acidentes/relato-texto', {
        method: 'POST',
        body: JSON.stringify({ obraId, relato, complementos }),
      }),
    // Multipart, fora de request<T> (que força JSON) e do motor offline (depende do Azure OpenAI).
    relatoVoz: (obraId: string) => (audio: Blob, nomeArquivo: string) =>
      enviarAudioAcidente<RelatoOcorrenciaResposta>('/api/acidentes/relato-voz', audio, nomeArquivo, obraId),
    transcrever: (audio: Blob, nomeArquivo: string) =>
      enviarAudioAcidente<{ transcricao: string }>('/api/acidentes/transcrever', audio, nomeArquivo),
    anexarFoto: async (id: string, ordem: number, foto: File) => {
      const form = new FormData();
      form.append('foto', foto);
      form.append('ordem', String(ordem));
      form.set('metadados', JSON.stringify(dadosEvidencia(foto, id, { permitirArquivo: true })));
      return syncMutateMultipart<{ id: string }>('/api/acidentes/' + id + '/fotos', form, await montarHeadersAuth());
    },
    baixarFoto: async (id: string) => syncFetchBlob('/api/acidentes/fotos/' + id, await montarHeadersAuth()),
    removerFoto: (id: string) => request<void>('/api/acidentes/fotos/' + id, { method: 'DELETE' }),
    listar: (filtros?: { tipo?: number; status?: number; obraId?: string }) => {
      const params = new URLSearchParams();
      if (filtros?.tipo) params.set('tipo', String(filtros.tipo));
      if (filtros?.status) params.set('status', String(filtros.status));
      if (filtros?.obraId) params.set('obraId', filtros.obraId);
      const query = params.toString();
      return request<Acidente[]>(`/api/acidentes${query ? `?${query}` : ''}`);
    },
    obterDetalhe: (id: string) => request<AcidenteDetalhe>(`/api/acidentes/${id}`),
    criar: (acidente: NovoAcidente) =>
      request<{ id: string }>('/api/acidentes', { method: 'POST', body: JSON.stringify(acidente) }),
    atualizar: (id: string, acidente: AtualizarAcidentePayload) =>
      request<void>(`/api/acidentes/${id}`, { method: 'PUT', body: JSON.stringify(acidente) }),
    excluir: (id: string) => request<void>(`/api/acidentes/${id}`, { method: 'DELETE' }),
    // "Revisar registro" (09/12/2026): só administrador e só antes da assinatura.
    revisarRegistro: (id: string, dados: { descricao: string; conclusaoInvestigacao: string | null; motivo: string }) =>
      request<void>(`/api/acidentes/${id}/revisar-registro`, { method: 'POST', body: JSON.stringify(dados) }),
    historicoRegistro: (id: string) => request<RevisaoRegistroAcidente[]>(`/api/acidentes/${id}/historico-registro`),
    // conclusaoInvestigacao: obrigatória ao concluir uma ocorrência sem ação do plano (o servidor decide).
    avancarStatus: (id: string, conclusaoInvestigacao?: string | null) =>
      request<void>(`/api/acidentes/${id}/avancar-status`, {
        method: 'POST',
        body: JSON.stringify({ conclusaoInvestigacao: conclusaoInvestigacao?.trim() || null }),
      }),
    aguardarLaudo: (id: string, observacao?: string | null) =>
      request<void>(`/api/acidentes/${id}/aguardar-laudo`, {
        method: 'POST',
        body: JSON.stringify({ observacao: observacao?.trim() || null }),
      }),
    retomarInvestigacao: (id: string) => request<void>(`/api/acidentes/${id}/retomar-investigacao`, { method: 'POST' }),
    // Prazo da CAT (09/12/2026): registra a CAT emitida no INSS. dataEmissao em Brasília, sem fuso.
    // Comprovante PDF obrigatório no primeiro registro; ao corrigir dados pode ficar o já anexado.
    registrarCat: async (
      id: string,
      dados: { numeroCat: string; dataEmissao: string; tipo: TipoCat; motivoAtraso?: string | null; comprovante?: File | null },
    ) => {
      const form = new FormData();
      form.append('numeroCat', dados.numeroCat.trim());
      form.append('dataEmissao', dados.dataEmissao);
      form.append('tipo', String(dados.tipo));
      if (dados.motivoAtraso?.trim()) form.append('motivoAtraso', dados.motivoAtraso.trim());
      if (dados.comprovante) form.append('comprovante', dados.comprovante);
      const response = await fetch(`${API_BASE_URL}/api/acidentes/${id}/cat`, { method: 'POST', headers: await montarHeadersAuth(), body: form });
      if (!response.ok) {
        const corpo = await response.text().catch(() => '');
        throw new Error(extrairMensagemErro(corpo, response.status, response.statusText));
      }
    },
    documentos: (id: string) => request<DocumentosAcidente>(`/api/acidentes/${id}/documentos`),
    anexarDocumento: async (id: string, dados: { arquivo: File; tipo: number; descricao?: string | null; motivo?: string | null }) => {
      const form = new FormData();
      form.append('arquivo', dados.arquivo);
      form.append('tipo', String(dados.tipo));
      if (dados.descricao?.trim()) form.append('descricao', dados.descricao.trim());
      if (dados.motivo?.trim()) form.append('motivo', dados.motivo.trim());
      const response = await fetch(`${API_BASE_URL}/api/acidentes/${id}/documentos`, { method: 'POST', headers: await montarHeadersAuth(), body: form });
      if (!response.ok) {
        const corpo = await response.text().catch(() => '');
        throw new Error(extrairMensagemErro(corpo, response.status, response.statusText));
      }
      return (await response.json()) as { id: string };
    },
    baixarDocumento: (documentoId: string) => baixarBlobOuNulo(`/api/acidentes/documentos/${documentoId}`),
    removerDocumento: (documentoId: string) => request<void>(`/api/acidentes/documentos/${documentoId}`, { method: 'DELETE' }),
    baixarComprovanteCat: (id: string) => baixarBlobOuNulo(`/api/acidentes/${id}/cat/comprovante`),
    atualizarProvidenciasObito: (id: string, itens: { codigo: string; concluida: boolean; observacao?: string | null }[]) =>
      request<void>(`/api/acidentes/${id}/providencias-obito`, { method: 'PUT', body: JSON.stringify({ itens }) }),
    // CPF/telefone em claro: exige acidente:ver_dados_pessoais e cada consulta fica auditada no servidor.
    obterDadosPessoaisPessoaExterna: (id: string, pessoaId: string) =>
      request<DadosPessoaisPessoaExterna>(`/api/acidentes/${id}/pessoas-externas/${pessoaId}/dados-pessoais`),
    // Ações do plano da ocorrência: concluir com descrição (quem conclui vem do login) e reabrir.
    concluirAcao: (acaoId: string, descricaoConclusao: string) =>
      request<void>(`/api/acidentes/acoes-plano/${acaoId}/concluir`, { method: 'POST', body: JSON.stringify({ descricaoConclusao }) }),
    reabrirAcao: (acaoId: string) => request<void>(`/api/acidentes/acoes-plano/${acaoId}/reabrir`, { method: 'POST' }),
    evidenciasDisponiveis: (acaoId: string, tipo: 'Inspecao' | 'Dds') =>
      request<EvidenciaDisponivel[]>(`/api/acidentes/acoes-plano/${acaoId}/evidencias-disponiveis?tipo=${tipo}`),
    vincularEvidencia: (acaoId: string, alvo: { inspecaoId?: string; ddsId?: string }) =>
      request<void>(`/api/acidentes/acoes-plano/${acaoId}/evidencia`, { method: 'POST', body: JSON.stringify(alvo) }),
    // Reabre as ações concluídas sem o fato que as resolve (ex.: concluídas à mão). Devolve quantas reabriu.
    reabrirAcoesSemExecucao: (id: string) =>
      request<{ reabertas: number }>(`/api/acidentes/${id}/acoes-plano/reabrir-sem-execucao`, { method: 'POST' }),
    definirResolucaoAcao: (
      acaoId: string,
      dados: { tipoResolucao: number | null; cursoTreinamentoId: string | null; tipoInspecao: number | null; temaInspecaoId: string | null; catalogoEpiId: string | null },
    ) => request<void>(`/api/acidentes/acoes-plano/${acaoId}/resolucao`, { method: 'PUT', body: JSON.stringify(dados) }),
    // Reunião de análise pela tela da ocorrência. Horários em Brasília, sem fuso ("2026-10-24T14:00:00").
    agendarReuniao: (id: string, dados: { inicio: string; duracaoMinutos: number; participantesUsuarioIds: string[] }) =>
      request<void>(`/api/acidentes/${id}/reuniao-analise`, { method: 'POST', body: JSON.stringify(dados) }),
    remarcarReuniao: (id: string, dados: { inicio: string; duracaoMinutos: number }) =>
      request<void>(`/api/acidentes/${id}/reuniao-analise/horario`, { method: 'PUT', body: JSON.stringify(dados) }),
    tentarReuniaoNoTeams: (id: string) => request<void>(`/api/acidentes/${id}/reuniao-analise/teams`, { method: 'POST' }),
    registrarReuniaoRealizada: (id: string, dados: { realizadaEm: string; presentes: string[]; ata: string }) =>
      request<void>(`/api/acidentes/${id}/reuniao-analise/realizada`, { method: 'PUT', body: JSON.stringify(dados) }),
    // Relatório de Investigação de Ocorrência (PDF), mesmo padrão de inspecoes.baixarPdf.
    baixarPdf: async (id: string) => {
      const response = await fetch(`${API_BASE_URL}/api/acidentes/${id}/pdf`, { headers: await montarHeadersAuth() });
      if (!response.ok) {
        const corpo = await response.text().catch(() => '');
        throw new Error(extrairMensagemErro(corpo, response.status, response.statusText));
      }
      return response.blob();
    },
  },
  registrosHht: {
    listar: (filtros?: { obraId?: string; ano?: number }) => {
      const params = new URLSearchParams();
      if (filtros?.obraId) params.set('obraId', filtros.obraId);
      if (filtros?.ano) params.set('ano', String(filtros.ano));
      const query = params.toString();
      return request<RegistroHhtMensal[]>(`/api/registroshhtmensais${query ? `?${query}` : ''}`);
    },
    criar: (registro: NovoRegistroHhtMensal) =>
      request<{ id: string }>('/api/registroshhtmensais', { method: 'POST', body: JSON.stringify(registro) }),
    atualizar: (id: string, registro: AtualizarRegistroHhtMensalPayload) =>
      request<void>(`/api/registroshhtmensais/${id}`, { method: 'PUT', body: JSON.stringify(registro) }),
    excluir: (id: string) => request<void>(`/api/registroshhtmensais/${id}`, { method: 'DELETE' }),
  },
  alertas: {
    listar: (filtros?: { status?: number; severidade?: number; obraId?: string; trabalhadorId?: string }) => {
      const params = new URLSearchParams();
      if (filtros?.status) params.set('status', String(filtros.status));
      if (filtros?.severidade) params.set('severidade', String(filtros.severidade));
      if (filtros?.obraId) params.set('obraId', filtros.obraId);
      if (filtros?.trabalhadorId) params.set('trabalhadorId', filtros.trabalhadorId);
      const query = params.toString();
      return request<Alerta[]>(`/api/alertas${query ? `?${query}` : ''}`);
    },
    obterPorId: (id: string) => request<Alerta>(`/api/alertas/${id}`),
    saudeEnvioTeams: () => request<SaudeEnvioTeams>('/api/alertas/saude-envio-teams'),
    previaAvisoDocumentosVencidos: () =>
      request<PreviaAvisoDocumentosVencidos>('/api/alertas/aviso-documentos-vencidos/previa'),
    criar: (alerta: NovoAlerta) =>
      request<{ id: string }>('/api/alertas', { method: 'POST', body: JSON.stringify(alerta) }),
    atualizar: (id: string, alerta: AtualizarAlertaPayload) =>
      request<void>(`/api/alertas/${id}`, { method: 'PUT', body: JSON.stringify(alerta) }),
    excluir: (id: string) => request<void>(`/api/alertas/${id}`, { method: 'DELETE' }),
    iniciarTratamento: (id: string) => request<void>(`/api/alertas/${id}/iniciar-tratamento`, { method: 'POST' }),
    escalonar: (id: string, escalonadoParaUsuarioId: string) =>
      request<void>(`/api/alertas/${id}/escalonar`, {
        method: 'POST',
        body: JSON.stringify({ escalonadoParaUsuarioId }),
      }),
    resolver: (id: string) => request<void>(`/api/alertas/${id}/resolver`, { method: 'POST' }),
    ignorar: (id: string) => request<void>(`/api/alertas/${id}/ignorar`, { method: 'POST' }),
  },
  suporteIa: {
    listar: (status?: number) => {
      const params = new URLSearchParams();
      if (status !== undefined) params.set('status', String(status));
      const query = params.toString();
      return request<SuporteIaSolicitacao[]>(`/api/suporte-ia${query ? `?${query}` : ''}`);
    },
    listarTodos: (status?: number) => {
      const params = new URLSearchParams();
      if (status !== undefined) params.set('status', String(status));
      const query = params.toString();
      return request<SuporteIaSolicitacao[]>(`/api/suporte-ia/admin${query ? `?${query}` : ''}`);
    },
    obterDetalhe: (id: string) => request<SuporteIaSolicitacao>(`/api/suporte-ia/${id}`),
    // "Relatar por voz" — multipart, fora de request<T> (que força Content-Type: application/json)
    // e do motor offline (transcrição e classificação dependem do Azure OpenAI, sempre online).
    // Texto ditado no navegador (Web Speech API) → a IA classifica. Substitui o envio de áudio.
    relatoTexto: (relato: string) =>
      request<RelatoVozSuporteIa>('/api/suporte-ia/relato-texto', { method: 'POST', body: JSON.stringify({ relato }) }),
    relatoVoz: async (audio: Blob, nomeArquivo: string): Promise<RelatoVozSuporteIa> => {
      const formData = new FormData();
      formData.append('audio', audio, nomeArquivo);
      const response = await fetch(`${API_BASE_URL}/api/suporte-ia/relato-voz`, {
        method: 'POST',
        headers: await montarHeadersAuth(),
        body: formData,
      });
      if (!response.ok) {
        const corpo = await response.text().catch(() => '');
        throw new Error(extrairMensagemErro(corpo, response.status, response.statusText));
      }
      return (await response.json()) as RelatoVozSuporteIa;
    },
    criar: (solicitacao: NovaSolicitacaoSuporteIa) =>
      request<SuporteIaSolicitacao>('/api/suporte-ia', {
        method: 'POST',
        body: JSON.stringify(solicitacao),
      }),
    aprovar: (id: string) =>
      request<SuporteIaSolicitacao>(`/api/suporte-ia/${id}/aprovar`, { method: 'POST' }),
    concluir: (id: string, notaFechamento: string | null) =>
      request<SuporteIaSolicitacao>(`/api/suporte-ia/${id}/concluir`, {
        method: 'POST',
        body: JSON.stringify({ notaFechamento }),
      }),
    recusar: (id: string, notaFechamento: string) =>
      request<SuporteIaSolicitacao>(`/api/suporte-ia/${id}/recusar`, {
        method: 'POST',
        body: JSON.stringify({ notaFechamento }),
      }),
    validar: (id: string, confirmado: boolean, comentario: string | null) =>
      request<SuporteIaSolicitacao>(`/api/suporte-ia/${id}/validar`, {
        method: 'POST',
        body: JSON.stringify({ confirmado, comentario }),
      }),
  },
  // SST IA (botão flutuante, 18/11/2026): conversa com o agente de suporte (Claude Managed Agents).
  // Sempre online: a resposta chega aos pedaços (text/event-stream), fora do motor offline.
  agenteIa: {
    // fetch direto (fora de request/requestOnline): a falha aparece dentro do painel do SST IA, sem o
    // aviso global "Não foi possível salvar", que esconderia o próprio painel.
    criarSessao: async (): Promise<{ sessaoId: string }> => {
      const response = await fetch(`${API_BASE_URL}/api/agente-ia/sessoes`, {
        method: 'POST',
        headers: await montarHeadersAuth(),
      });
      if (!response.ok) {
        const corpo = await response.text().catch(() => '');
        throw new ErroAgenteIa(extrairMensagemErro(corpo, response.status, response.statusText), response.status);
      }
      return (await response.json()) as { sessaoId: string };
    },
    enviar: async function* (
      sessaoId: string,
      texto: string,
      tela: string,
      signal?: AbortSignal,
    ): AsyncGenerator<EventoAgenteIa> {
      const response = await fetch(`${API_BASE_URL}/api/agente-ia/sessoes/${encodeURIComponent(sessaoId)}/mensagens`, {
        method: 'POST',
        headers: { ...(await montarHeadersAuth()), 'Content-Type': 'application/json', Accept: 'text/event-stream' },
        body: JSON.stringify({ texto, tela }),
        signal,
      });
      if (!response.ok || !response.body) {
        const corpo = await response.text().catch(() => '');
        throw new ErroAgenteIa(extrairMensagemErro(corpo, response.status, response.statusText), response.status);
      }
      const leitor = response.body.getReader();
      const decodificador = new TextDecoder();
      let pendente = '';
      for (;;) {
        const { value, done } = await leitor.read();
        if (done) break;
        pendente += decodificador.decode(value, { stream: true });
        let fim = pendente.indexOf('\n\n');
        while (fim >= 0) {
          const bloco = pendente.slice(0, fim);
          pendente = pendente.slice(fim + 2);
          const dados = bloco
            .split('\n')
            .filter((l) => l.startsWith('data:'))
            .map((l) => l.slice(5).trimStart())
            .join('\n');
          if (dados) yield JSON.parse(dados) as EventoAgenteIa;
          fim = pendente.indexOf('\n\n');
        }
      }
    },
    // Pergunta falada: só transcreve (sem classificar como chamado).
    transcrever: async (audio: Blob, nomeArquivo: string): Promise<{ transcricao: string }> => {
      const formData = new FormData();
      formData.append('audio', audio, nomeArquivo);
      const response = await fetch(`${API_BASE_URL}/api/agente-ia/transcrever`, {
        method: 'POST',
        headers: await montarHeadersAuth(),
        body: formData,
      });
      if (!response.ok) {
        const corpo = await response.text().catch(() => '');
        throw new Error(extrairMensagemErro(corpo, response.status, response.statusText));
      }
      return (await response.json()) as { transcricao: string };
    },
    /** Resposta lida com voz neural (MP3). Lança ErroAgenteIa (503 = sem voz neural: usar a do aparelho). */
    falar: async (texto: string, signal?: AbortSignal): Promise<Blob> => {
      const response = await fetch(`${API_BASE_URL}/api/agente-ia/falar`, {
        method: 'POST',
        headers: { ...(await montarHeadersAuth()), 'Content-Type': 'application/json' },
        body: JSON.stringify({ texto }),
        signal,
      });
      if (!response.ok) throw new ErroAgenteIa('', response.status);
      return response.blob();
    },
  },
  enviosAgendados: {
    listar: () => request<EnvioAutomatico[]>('/api/envios-agendados'),
    // Mande sempre o estado completo do envio, alterando só o campo mexido.
    salvar: (tipo: number, corpo: SalvarEnvioAutomatico) =>
      request<void>(`/api/envios-agendados/${tipo}`, { method: 'PUT', body: JSON.stringify(corpo) }),
    pausarTodos: (de: string, ate: string) =>
      request<void>('/api/envios-agendados/pausar-todos', { method: 'POST', body: JSON.stringify({ de, ate }) }),
    adicionarDestinatario: (tipo: number, usuarioId: string, obraId: string | null) =>
      request<void>(`/api/envios-agendados/${tipo}/destinatarios`, {
        method: 'POST',
        body: JSON.stringify({ usuarioId, obraId }),
      }),
    removerDestinatario: (tipo: number, usuarioId: string, obraId: string | null) => {
      const q = new URLSearchParams({ usuarioId });
      if (obraId) q.set('obraId', obraId);
      return request<void>(`/api/envios-agendados/${tipo}/destinatarios?${q.toString()}`, { method: 'DELETE' });
    },
    sugerir: (tipo: number) =>
      request<{ criados: number }>(`/api/envios-agendados/${tipo}/sugerir`, { method: 'POST' }),
    copiar: (tipo: number, deTipo: number) =>
      request<{ criados: number }>(`/api/envios-agendados/${tipo}/copiar`, {
        method: 'POST',
        body: JSON.stringify({ deTipo }),
      }),
    pausarObra: (tipo: number, obraId: string, ate: string, todosEnvios: boolean) =>
      request<void>(`/api/envios-agendados/${tipo}/obras/${obraId}/pausa`, {
        method: 'PUT',
        body: JSON.stringify({ ate, todosEnvios }),
      }),
    tirarPausaObra: (tipo: number, obraId: string, todosEnvios = false) =>
      request<void>(`/api/envios-agendados/${tipo}/obras/${obraId}/pausa?todosEnvios=${todosEnvios}`, {
        method: 'DELETE',
      }),
    previa: (tipo: number) => request<PreviaEnvioAutomatico>(`/api/envios-agendados/${tipo}/previa`),
    enviarTeste: (tipo: number, usuarioId: string) =>
      request<{ mensagem: string }>(`/api/envios-agendados/${tipo}/teste`, {
        method: 'POST',
        body: JSON.stringify({ usuarioId }),
      }),
  },
  pendenciasAutomaticas: {
    listar: () => request<PendenciaAutomatica[]>('/api/pendencias-automaticas'),
    configuracao: () => request<ConfiguracaoPendenciaComTotal[]>('/api/pendencias-automaticas/configuracao'),
    salvarConfiguracao: (config: ConfiguracaoPendenciaAutomatica) =>
      request<void>(`/api/pendencias-automaticas/configuracao/${config.tipo}`, {
        method: 'PUT',
        body: JSON.stringify({ ligada: config.ligada, frequencia: config.frequencia, podeFechar: config.podeFechar }),
      }),
  },
  planosIntegracao: {
    pendentes: () => request<PlanoIntegracao[]>('/api/planos-integracao/pendentes'),
    obter: (id: string) => request<PlanoIntegracao>(`/api/planos-integracao/${id}`),
    assumir: (id: string) => request<void>(`/api/planos-integracao/${id}/assumir`, { method: 'POST' }),
    alterarDataTurma: (sessaoTreinamentoId: string, dataRealizacao: string) =>
      request<void>(`/api/sessoestreinamento/${sessaoTreinamentoId}/data`, {
        method: 'PUT',
        body: JSON.stringify({ dataRealizacao }),
      }),
  },
  integracoesAtendimento: {
    listar: (filtros?: { obraId?: string; status?: StatusIntegracaoAtendimento }) => {
      const params = new URLSearchParams();
      if (filtros?.obraId) params.set('obraId', filtros.obraId);
      if (filtros?.status) params.set('status', filtros.status);
      const qs = params.toString();
      return request<ResumoIntegracaoAtendimento[]>(`/api/integracoes-atendimento${qs ? `?${qs}` : ''}`);
    },
    // "Não assinou": a pessoa fica fora do certificado e da lista de presença da etapa; dá para desfazer antes de avançar.
    marcarNaoAssinou: (id: string, etapaId: string, trabalhadorId: string, motivo: string) =>
      request<IntegracaoAtendimentoDetalhe>(`/api/integracoes-atendimento/${id}/etapas/${etapaId}/participantes/${trabalhadorId}/nao-assinou`, {
        method: 'POST',
        body: JSON.stringify({ motivo }),
      }),
    desfazerNaoAssinou: (id: string, etapaId: string, trabalhadorId: string) =>
      request<IntegracaoAtendimentoDetalhe>(`/api/integracoes-atendimento/${id}/etapas/${etapaId}/participantes/${trabalhadorId}/nao-assinou`, {
        method: 'DELETE',
      }),
    entrada: (obraId: string) =>
      request<EntradaIntegracao>(`/api/integracoes-atendimento/entrada?obraId=${encodeURIComponent(obraId)}`),
    iniciar: (obraId: string, trabalhadoresIds: string[], instrutorTrabalhadorId: string) =>
      request<IntegracaoAtendimentoDetalhe>('/api/integracoes-atendimento', {
        method: 'POST',
        body: JSON.stringify({ obraId, trabalhadoresIds, instrutorTrabalhadorId }),
      }),
    obter: (id: string) => request<IntegracaoAtendimentoDetalhe>(`/api/integracoes-atendimento/${id}`),
    incluirParticipantes: (id: string, trabalhadoresIds: string[]) =>
      request<IntegracaoAtendimentoDetalhe>(`/api/integracoes-atendimento/${id}/participantes`, {
        method: 'POST',
        body: JSON.stringify({ trabalhadoresIds }),
      }),
    retirarParticipante: (id: string, trabalhadorId: string) =>
      request<IntegracaoAtendimentoDetalhe>(`/api/integracoes-atendimento/${id}/participantes/${trabalhadorId}`, { method: 'DELETE' }),
    // 409 devolve { erro, faltas[] } (instrutor, carga, fotos, assinaturas). etapaOrdem torna o reenvio idempotente.
    avancar: (id: string, etapaOrdem: number) =>
      request<IntegracaoAtendimentoDetalhe>(`/api/integracoes-atendimento/${id}/etapa-atual/avancar`, {
        method: 'POST',
        body: JSON.stringify({ etapaOrdem }),
      }),
    ordensServico: (id: string) => request<OsIntegracao>(`/api/integracoes-atendimento/${id}/ordens-servico`),
    // Intervalos das fotos automáticas e chave da integração em etapas (16/11/2026).
    configuracao: () => request<ConfiguracaoIntegracao>('/api/integracoes-atendimento/configuracao'),
    // O instrutor assina a etapa por digital (corpo da biometria local) ou facial (multipart). Respondem o atendimento atualizado.
    // 400: pessoa lida não é o instrutor / rosto rejeitado ({erro, motivo}); 409: já assinou; 404: sem acesso.
    assinarInstrutorDigital: async (id: string, etapaId: string, credencial: CredencialLeitura, corpo: CorpoDigitalInstrutor) => {
      const localizacao = localizacaoParaCorpo(await obterLocalizacaoAssinatura());
      return request<IntegracaoAtendimentoDetalhe>(`/api/integracoes-atendimento/${id}/etapas/${etapaId}/instrutor/assinar/digital`, {
        method: 'POST',
        body: JSON.stringify({ ...credencial, trabalhadorId: corpo.trabalhadorId, score: corpo.score, imagemDigital: corpo.imagemDigital ?? null, localizacao }),
      });
    },
    assinarInstrutorFacial: (id: string, etapaId: string, foto: File) =>
      enviarFotoAssinaturaFacial<IntegracaoAtendimentoDetalhe>(`/api/integracoes-atendimento/${id}/etapas/${etapaId}/instrutor/assinar/facial`, foto),
    concluir: (id: string) =>
      request<IntegracaoAtendimentoDetalhe>(`/api/integracoes-atendimento/${id}/concluir`, { method: 'POST' }),
    // Registro "Integração realizada" do perfil (sem certificado). Falhou (ex.: 404 fora da obra): o bloco some.
    registrosDoTrabalhador: (trabalhadorId: string) =>
      request<RegistroIntegracaoRealizada[]>(`/api/integracoes-atendimento/registros?trabalhadorId=${encodeURIComponent(trabalhadorId)}`),
  },
  novidades: {
    listar: () => request<NovidadeVersao[]>('/api/novidades'),
    criar: (novidade: NovaNovidadeVersao) =>
      request<NovidadeVersao>('/api/novidades', { method: 'POST', body: JSON.stringify(novidade) }),
    atualizar: (id: string, novidade: NovaNovidadeVersao) =>
      request<NovidadeVersao>(`/api/novidades/${id}`, { method: 'PUT', body: JSON.stringify(novidade) }),
    excluir: (id: string) => request<void>(`/api/novidades/${id}`, { method: 'DELETE' }),
    obterPendente: () => request<NovidadeVersao | undefined>('/api/novidades/pendente'),
    marcarVisto: (id: string) => request<void>(`/api/novidades/${id}/marcar-visto`, { method: 'POST' }),
  },
  regrasAlerta: {
    listar: () => request<RegraAlerta[]>('/api/regrasalerta'),
    criar: (regra: NovaRegraAlerta) =>
      request<{ id: string }>('/api/regrasalerta', { method: 'POST', body: JSON.stringify(regra) }),
    atualizar: (id: string, regra: RegraAlerta) =>
      request<void>(`/api/regrasalerta/${id}`, { method: 'PUT', body: JSON.stringify(regra) }),
    excluir: (id: string) => request<void>(`/api/regrasalerta/${id}`, { method: 'DELETE' }),
  },
  elegibilidade: {
    avaliar: (query: AvaliarElegibilidadeQuery) =>
      request<EligibilityResult>('/api/elegibilidade/avaliar', { method: 'POST', body: JSON.stringify(query) }),
  },
  trilhaAuditoria: {
    listar: (filtros?: {
      entidadeTipo?: string;
      entidadeId?: string;
      usuarioId?: string;
      dataInicio?: string;
      dataFim?: string;
    }) => {
      const params = new URLSearchParams();
      if (filtros?.entidadeTipo) params.set('entidadeTipo', filtros.entidadeTipo);
      if (filtros?.entidadeId) params.set('entidadeId', filtros.entidadeId);
      if (filtros?.usuarioId) params.set('usuarioId', filtros.usuarioId);
      if (filtros?.dataInicio) params.set('dataInicio', filtros.dataInicio);
      if (filtros?.dataFim) params.set('dataFim', filtros.dataFim);
      const query = params.toString();
      return request<TrilhaAuditoria[]>(`/api/trilhaauditoria${query ? `?${query}` : ''}`);
    },
  },
  cipa: {
    dimensionamento: {
      listar: (obraId?: string) =>
        request<DimensionamentoCipa[]>(`/api/dimensionamentocipa${obraId ? `?obraId=${obraId}` : ''}`),
      situacaoObras: () => request<SituacaoCipaObra[]>('/api/dimensionamentocipa/situacao-obras'),
      criar: (dados: NovoDimensionamentoCipa) =>
        request<{ id: string }>('/api/dimensionamentocipa', { method: 'POST', body: JSON.stringify(dados) }),
      excluir: (id: string) => request<void>(`/api/dimensionamentocipa/${id}`, { method: 'DELETE' }),
    },
    urna: {
      obter: (id: string) => requestOnline<UrnaCipa>(`/api/processoseleitoraiscipa/${id}/urna`),
      foto: (id: string, candidatoId: string) => baixarBlobOuNulo(`/api/processoseleitoraiscipa/${id}/urna/candidatos/${candidatoId}/foto`),
      abrir: (id: string) =>
        requestOnline<{ totalEleitoresAptos: number }>(`/api/processoseleitoraiscipa/${id}/urna/abrir`, { method: 'POST' }),
      encerrar: (id: string) =>
        requestOnline<ResultadoEncerramentoCipa>(`/api/processoseleitoraiscipa/${id}/urna/encerrar`, { method: 'POST' }),
      identificarDigital: (id: string, trabalhadorId: string, credencial: CredencialLeitura, score: number) =>
        requestOnline<CedulaCipa>(`/api/processoseleitoraiscipa/${id}/urna/identificar/digital`, {
          method: 'POST',
          body: JSON.stringify({ trabalhadorId, ...credencial, score }),
        }),
      identificarFacial: (id: string, foto: File) => {
        const formData = new FormData();
        formData.append('foto', foto);
        return enviarFormulario<CedulaCipa>(`/api/processoseleitoraiscipa/${id}/urna/identificar/facial`, formData);
      },
      liberarMesario: (id: string, trabalhadorId: string) =>
        requestOnline<CedulaCipa>(`/api/processoseleitoraiscipa/${id}/urna/identificar/mesario`, {
          method: 'POST',
          body: JSON.stringify({ trabalhadorId }),
        }),
      votar: (id: string, cedulaId: string, candidatoId: string) =>
        requestOnline<{ totalVotantes: number }>(`/api/processoseleitoraiscipa/${id}/urna/votar`, {
          method: 'POST',
          body: JSON.stringify({ cedulaId, candidatoId }),
        }),
    },
    processosEleitorais: {
      listar: (obraId?: string) =>
        request<ProcessoEleitoralCipa[]>(`/api/processoseleitoraiscipa${obraId ? `?obraId=${obraId}` : ''}`),
      obterDetalhe: (id: string) => request<ProcessoEleitoralCipaDetalhe>(`/api/processoseleitoraiscipa/${id}`),
      criar: (dados: NovoProcessoEleitoralCipa) =>
        request<{ id: string }>('/api/processoseleitoraiscipa', { method: 'POST', body: JSON.stringify(dados) }),
      excluir: (id: string) => request<void>(`/api/processoseleitoraiscipa/${id}`, { method: 'DELETE' }),
      inscreverCandidato: (id: string, trabalhadorId: string) =>
        request<{ id: string }>(`/api/processoseleitoraiscipa/${id}/candidatos`, {
          method: 'POST',
          body: JSON.stringify({ trabalhadorId }),
        }),
      avaliarInscricao: (candidatoId: string, deferido: boolean, motivoIndeferimento?: string | null) =>
        request<void>(`/api/processoseleitoraiscipa/candidatos/${candidatoId}/avaliar`, {
          method: 'POST',
          body: JSON.stringify({ deferido, motivoIndeferimento }),
        }),
      apurar: (id: string, votos: VotoApuradoCipa[], dataInicioMandato: string, dataFimMandato: string) =>
        request<{ membrosIds: string[] }>(`/api/processoseleitoraiscipa/${id}/apuracao`, {
          method: 'POST',
          body: JSON.stringify({ votos, dataInicioMandato, dataFimMandato }),
        }),
      baixarAtaPdf: async (id: string) => {
        const response = await fetch(`${API_BASE_URL}/api/processoseleitoraiscipa/${id}/ata-pdf`, {
          headers: await montarHeadersAuth(),
        });
        if (!response.ok) {
          const corpo = await response.text().catch(() => '');
          throw new Error(extrairMensagemErro(corpo, response.status, response.statusText));
        }
        return response.blob();
      },
    },
    membros: {
      listar: (obraId?: string, somenteMandatoAtivo?: boolean) => {
        const params = new URLSearchParams();
        if (obraId) params.set('obraId', obraId);
        if (somenteMandatoAtivo) params.set('somenteMandatoAtivo', 'true');
        const qs = params.toString();
        return request<MembroCipa[]>(`/api/membroscipa${qs ? `?${qs}` : ''}`);
      },
      obterDetalhe: (id: string) => request<MembroCipaDetalhe>(`/api/membroscipa/${id}`),
      criar: (dados: NovoMembroCipa) =>
        request<{ id: string }>('/api/membroscipa', { method: 'POST', body: JSON.stringify(dados) }),
      definirCargo: (id: string, cargo: number) =>
        request<void>(`/api/membroscipa/${id}/cargo`, { method: 'PUT', body: JSON.stringify({ cargo }) }),
      encerrarMandato: (id: string) => request<void>(`/api/membroscipa/${id}`, { method: 'DELETE' }),
      criarTreinamento: (
        membroId: string,
        cargaHoraria: number,
        conteudoProgramatico: string | null,
        dataRealizacao: string,
        dataValidade: string | null,
        instituicaoInstrutor: string | null,
      ) =>
        request<{ id: string }>(`/api/membroscipa/${membroId}/treinamentos`, {
          method: 'POST',
          body: JSON.stringify({ cargaHoraria, conteudoProgramatico, dataRealizacao, dataValidade, instituicaoInstrutor }),
        }),
      anexarCertificado: async (treinamentoId: string, arquivo: File) => {
        const formData = new FormData();
        formData.append('Arquivo', arquivo);
        const response = await fetch(`${API_BASE_URL}/api/membroscipa/treinamentos/${treinamentoId}/certificado`, {
          method: 'POST',
          headers: await montarHeadersAuth(),
          body: formData,
        });
        if (!response.ok) {
          const corpo = await response.text().catch(() => '');
          throw new Error(extrairMensagemErro(corpo, response.status, response.statusText));
        }
      },
      baixarCertificado: async (treinamentoId: string) => {
        const response = await fetch(`${API_BASE_URL}/api/membroscipa/treinamentos/${treinamentoId}/certificado`, {
          headers: await montarHeadersAuth(),
        });
        if (!response.ok) {
          const corpo = await response.text().catch(() => '');
          throw new Error(extrairMensagemErro(corpo, response.status, response.statusText));
        }
        return response.blob();
      },
      anexarListaPresenca: async (treinamentoId: string, arquivo: File) => {
        const formData = new FormData();
        formData.append('Arquivo', arquivo);
        const response = await fetch(`${API_BASE_URL}/api/membroscipa/treinamentos/${treinamentoId}/lista-presenca`, {
          method: 'POST',
          headers: await montarHeadersAuth(),
          body: formData,
        });
        if (!response.ok) {
          const corpo = await response.text().catch(() => '');
          throw new Error(extrairMensagemErro(corpo, response.status, response.statusText));
        }
      },
      baixarListaPresenca: async (treinamentoId: string) => {
        const response = await fetch(`${API_BASE_URL}/api/membroscipa/treinamentos/${treinamentoId}/lista-presenca`, {
          headers: await montarHeadersAuth(),
        });
        if (!response.ok) {
          const corpo = await response.text().catch(() => '');
          throw new Error(extrairMensagemErro(corpo, response.status, response.statusText));
        }
        return response.blob();
      },
    },
    reunioes: {
      listar: (obraId?: string) => request<ReuniaoCipa[]>(`/api/reunioescipa${obraId ? `?obraId=${obraId}` : ''}`),
      obterDetalhe: (id: string) => request<ReuniaoCipaDetalhe>(`/api/reunioescipa/${id}`),
      criar: (dados: NovaReuniaoCipa) =>
        request<{ id: string }>('/api/reunioescipa', { method: 'POST', body: JSON.stringify(dados) }),
      excluir: (id: string) => request<void>(`/api/reunioescipa/${id}`, { method: 'DELETE' }),
      registrarParticipantes: (id: string, participantes: { trabalhadorId: string; presente: boolean }[]) =>
        request<void>(`/api/reunioescipa/${id}/participantes`, { method: 'PUT', body: JSON.stringify(participantes) }),
      encerrar: (id: string, deliberacoes: string) =>
        request<void>(`/api/reunioescipa/${id}/encerrar`, { method: 'POST', body: JSON.stringify({ deliberacoes }) }),
      baixarAtaPdf: async (id: string) => {
        const response = await fetch(`${API_BASE_URL}/api/reunioescipa/${id}/ata-pdf`, {
          headers: await montarHeadersAuth(),
        });
        if (!response.ok) {
          const corpo = await response.text().catch(() => '');
          throw new Error(extrairMensagemErro(corpo, response.status, response.statusText));
        }
        return response.blob();
      },
    },
    inspecoes: {
      listar: (obraId?: string) => request<InspecaoCipa[]>(`/api/inspecoescipa${obraId ? `?obraId=${obraId}` : ''}`),
      criar: (dados: NovaInspecaoCipa) =>
        request<{ id: string }>('/api/inspecoescipa', { method: 'POST', body: JSON.stringify(dados) }),
      excluir: (id: string) => request<void>(`/api/inspecoescipa/${id}`, { method: 'DELETE' }),
      gerarNaoConformidade: (id: string, responsavelUsuarioId?: string | null, prazo?: string | null) =>
        request<{ id: string }>(`/api/inspecoescipa/${id}/gerar-nao-conformidade`, {
          method: 'POST',
          body: JSON.stringify({ responsavelUsuarioId, prazo }),
        }),
    },
    eventosSipat: {
      listar: (obraId?: string) => request<EventoSipat[]>(`/api/eventossipat${obraId ? `?obraId=${obraId}` : ''}`),
      obterDetalhe: (id: string) => request<EventoSipatDetalhe>(`/api/eventossipat/${id}`),
      criar: (dados: NovoEventoSipat) =>
        request<{ id: string }>('/api/eventossipat', { method: 'POST', body: JSON.stringify(dados) }),
      excluir: (id: string) => request<void>(`/api/eventossipat/${id}`, { method: 'DELETE' }),
      criarAtividade: (id: string, data: string, horario: string | null, temaPalestra: string, palestrante: string | null) =>
        request<{ id: string }>(`/api/eventossipat/${id}/atividades`, {
          method: 'POST',
          body: JSON.stringify({ data, horario, temaPalestra, palestrante }),
        }),
    },
  },
  terceirizados: {
    empresas: {
      listar: () => request<Empresa[]>('/api/empresas'),
      obterPorId: (id: string) => request<Empresa>(`/api/empresas/${id}`),
      criar: (empresa: NovaEmpresa) =>
        request<{ id: string }>('/api/empresas', { method: 'POST', body: JSON.stringify(empresa) }),
      atualizar: (empresa: AtualizarEmpresa) =>
        request<void>(`/api/empresas/${empresa.id}`, { method: 'PUT', body: JSON.stringify(empresa) }),
      excluir: (id: string) => request<void>(`/api/empresas/${id}`, { method: 'DELETE' }),
      listarConformidade: () => request<ResumoConformidadeEmpresa[]>('/api/empresas/conformidade'),
      obterConformidade: (id: string) => request<ConformidadeEmpresa>(`/api/empresas/${id}/conformidade`),
      obterParecer: (id: string) => request<ParecerEmpresa>(`/api/empresas/${id}/parecer`),
      analisar: (id: string) => request<ParecerEmpresa>(`/api/empresas/${id}/analisar`, { method: 'POST' }),
      liberarPorExcecao: (id: string, motivo: string, ate: string | null) =>
        request<ParecerEmpresa>(`/api/empresas/${id}/liberar-excecao`, { method: 'POST', body: JSON.stringify({ motivo, ate }) }),
      cancelarLiberacaoExcecao: (id: string) =>
        request<ParecerEmpresa>(`/api/empresas/${id}/liberar-excecao`, { method: 'DELETE' }),
      // Envia (ou substitui) o documento da empresa para um item exigido; validade em yyyy-MM-dd.
      enviarDocumento: (empresaId: string, documentoExigidoId: string, dataValidade: string | null, arquivo: File) => {
        const formData = new FormData();
        formData.append('DocumentoExigidoId', documentoExigidoId);
        if (dataValidade) formData.append('DataValidade', dataValidade);
        formData.append('Arquivo', arquivo);
        return enviarFormulario<{ id: string }>(`/api/empresas/${empresaId}/documentos`, formData);
      },
      baixarDocumento: (empresaId: string, documentoId: string) =>
        baixarBlobOuNulo(`/api/empresas/${empresaId}/documentos/${documentoId}/arquivo`),
      removerDocumento: (empresaId: string, documentoId: string) =>
        request<void>(`/api/empresas/${empresaId}/documentos/${documentoId}`, { method: 'DELETE' }),
    },
    documentosExigidos: {
      listar: () => request<DocumentoExigidoEmpresa[]>('/api/empresas/documentos-exigidos'),
      criar: (dados: DadosDocumentoExigidoEmpresa) =>
        request<{ id: string }>('/api/empresas/documentos-exigidos', { method: 'POST', body: JSON.stringify(dados) }),
      atualizar: (id: string, dados: DadosDocumentoExigidoEmpresa) =>
        request<void>(`/api/empresas/documentos-exigidos/${id}`, { method: 'PUT', body: JSON.stringify(dados) }),
    },
    contratos: {
      listarPorEmpresa: (empresaId: string) => request<Contrato[]>(`/api/contratos?empresaId=${empresaId}`),
      obterDetalhe: (id: string) => request<ContratoDetalhe>(`/api/contratos/${id}`),
      criar: (dados: DadosContrato & { empresaId: string; obraId: string }) =>
        request<{ id: string }>('/api/contratos', { method: 'POST', body: JSON.stringify(dados) }),
      lerComIa: (arquivo: File) => {
        const formData = new FormData();
        formData.append('Arquivo', arquivo);
        return enviarFormulario<ContratoTerceirizadoLidoIa>('/api/contratos/leitura-ia', formData);
      },
      // Guarda o PDF do contrato (substitui o anterior, se houver).
      anexarArquivo: async (id: string, arquivo: File) => {
        const formData = new FormData();
        formData.append('Arquivo', arquivo);
        const response = await fetch(`${API_BASE_URL}/api/contratos/${id}/arquivo`, {
          method: 'POST',
          headers: await montarHeadersAuth(),
          body: formData,
        });
        if (!response.ok) {
          const corpo = await response.text().catch(() => '');
          throw new Error(extrairMensagemErro(corpo, response.status, response.statusText));
        }
      },
      baixarArquivo: (id: string) => baixarBlobOuNulo(`/api/contratos/${id}/arquivo`),
      atualizar: (id: string, dados: DadosContrato) =>
        request<void>(`/api/contratos/${id}`, { method: 'PUT', body: JSON.stringify({ id, ...dados }) }),
      encerrar: (id: string, dataEncerramento: string) =>
        request<{ pessoasAtivas: number }>(`/api/contratos/${id}/encerrar`, {
          method: 'POST',
          body: JSON.stringify({ dataEncerramento }),
        }),
      cadastrarPessoaNaVaga: (
        contratoId: string,
        funcaoId: string,
        dados: { nome: string; matricula: string; cpf: string; dataAdmissao: string },
      ) =>
        request<{ trabalhadorId: string }>(`/api/contratos/${contratoId}/vagas/${funcaoId}/pessoas`, {
          method: 'POST',
          body: JSON.stringify(dados),
        }),
    },
    pessoas: {
      listar: (filtro: { empresaId?: string; contratoId?: string } = {}) => {
        const params = new URLSearchParams();
        if (filtro.empresaId) params.set('empresaId', filtro.empresaId);
        if (filtro.contratoId) params.set('contratoId', filtro.contratoId);
        const query = params.toString();
        return request<PessoaTerceirizada[]>(`/api/terceirizados/pessoas${query ? `?${query}` : ''}`);
      },
      obterStatus: (trabalhadorId: string) =>
        request<StatusLiberacaoTrabalhador>(`/api/terceirizados/pessoas/${trabalhadorId}/status`),
    },
    pendencias: {
      listar: () => request<PainelPendenciasTerceirizado>('/api/terceirizados/pendencias'),
    },
    importacao: {
      classificar: (arquivo: File) => {
        const formData = new FormData();
        formData.append('Arquivo', arquivo);
        return enviarFormulario<ArquivoTerceirizadoClassificado>('/api/terceirizados/importacao/classificar', formData);
      },
    },
  },
  trilhaAssinatura: {
    obter: (entidadeTipo: string, entidadeId: string) =>
      requestOnline<TrilhaAssinatura>(`/api/assinaturas/trilha/${entidadeTipo}/${entidadeId}`),
    reenviar: (rastreioId: string) =>
      requestOnline<{ enviados: number }>(`/api/assinaturas/trilha/envios/${rastreioId}/reenviar`, { method: 'POST' }),
    contatosWhatsApp: (entidadeTipo: string, entidadeId: string) =>
      requestOnline<ContatosAssinaturaWhatsApp>(`/api/assinaturas/whatsapp/${entidadeTipo}/${entidadeId}/contatos`),
    enviarWhatsApp: (entidadeTipo: string, entidadeId: string, contatoIds: string[]) =>
      requestOnline<{ enviados: number }>(`/api/assinaturas/whatsapp/${entidadeTipo}/${entidadeId}/enviar`, {
        method: 'POST',
        body: JSON.stringify({ contatoIds }),
      }),
  },
  enviosOcorrencia: {
    obter: (acidenteId: string) => request<EnvioOcorrenciaPainel>(`/api/acidentes/${acidenteId}/envios`),
    enviar: (acidenteId: string, contatoIds: string[], mensagem: string | null) =>
      request<EnvioDocumento[]>(`/api/acidentes/${acidenteId}/envios`, {
        method: 'POST',
        body: JSON.stringify({ contatoIds, mensagem }),
      }),
  },
};
