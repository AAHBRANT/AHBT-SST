import { pendenciasGrade } from '../../lib/dadosFoto';
import { GradeFotosEvidencia } from '../../components/GradeFotosEvidencia';
import { useEffect, useState } from 'react';
import { useNavigate, useParams } from 'react-router-dom';
import {
  BotaoAcao,
  FaixaAssinatura,
  Dialog,
  DialogActions,
  DialogBody,
  DialogContent,
  DialogSurface,
  DialogTitle,
  useConfirmar,
  Button,
  Tooltip,
  Campo,
  Card,
  CampoData,
  DataTable,
  DetailPageLayout,
  Field,
  FeedbackInline,
  FormGrid,
  FormRodape,
  FormSection,
  Input,
  Select,
  StatusChip,
  Text,
  Textarea,
  WorkflowActions,
  type AcaoWorkflow,
  type Coluna,
  type Tom,
  Legenda,
} from '@ui';
import { ArrowSwap20Regular, ArrowUndo20Regular, Eye24Regular, Link20Regular, Save24Regular, Signature24Regular } from '@fluentui/react-icons';
import { MapaCorporal } from '../../components/mapaCorporal/MapaCorporal';
import { CartaoReuniaoAnalise } from './CartaoReuniaoAnalise';
import { BotaoEnviarOcorrencia } from './BotaoEnviarOcorrencia';
import { BlocoCat } from './BlocoCat';
import { SeletorEvidenciaAcao } from './SeletorEvidenciaAcao';
import { LembreteProvidenciasObito } from './BlocoPessoasExternas';
import { formatarCpf } from '../../lib/cpf';
import { formatarTelefone } from './pessoaExterna';
import { podeNaObra, useUsuarioLogado } from '../../lib/UsuarioLogadoContext';
import { CampoComoSeResolve, payloadResolucao, pendenciaResolucao, resolucaoVazia, type ResolucaoEmEdicao } from './CampoComoSeResolve';
import { prazoSugerido, rotuloComoComprovar, sugerirComoComprovar, type ComoComprovar } from './comoComprovar';
import { useVisualizadorPdf } from '../../components/useVisualizadorPdf';
import { useSucessoToast } from '../../hooks/useSucessoToast';
import { dataBr } from '../../lib/datas';
import {
  api,
  metodologiaInvestigacaoLabel,
  prioridadeAcaoLabel,
  statusAcaoPlanoLabel,
  statusAcidenteLabel,
  GravidadeAcidente,
  resultadoPessoaExternaLabel,
  ResultadoPessoaExterna,
  vinculoPessoaExternaLabel,
  VinculoPessoaExterna,
  tipoAcaoPlanoLabel,
  tipoOcorrenciaLabel,
  TipoAcaoPlano,
  TipoResolucaoAcaoPlano,
  StatusAcaoPlano,
  StatusAcidente,
  StatusDocumentoAssinatura,
  type DocumentoAssinatura,
  TipoOcorrencia,
  type AcaoPlano,
  type Acidente,
  type AcidenteDetalhe,
  type AtualizarAcidentePayload,
  type NovaAcaoPlano,
  type Usuario,
} from '../../lib/api';

function novaAcaoInicial(): Omit<NovaAcaoPlano, 'origemTipo' | 'origemId'> {
  return { tipo: 1, descricao: '', responsavelUsuarioId: '', prioridade: 3, prazo: '' };
}

// Registrado/EmInvestigacao/Concluido — mesmo padrão de progressão neutro→atencao→ok já usado em
// StatusPcmsoDocumento (Task 12) e replicado em AcidentesPage.tsx (mesmo enum, mesma leitura).
const tomPorStatusAcidente: Record<number, Tom> = {
  [StatusAcidente.Registrado]: 'neutro',
  [StatusAcidente.EmInvestigacao]: 'atencao',
  [StatusAcidente.Concluido]: 'ok',
  [StatusAcidente.AguardandoLaudo]: 'info',
};

const tomPorResultadoPessoaExterna: Record<number, Tom> = {
  [ResultadoPessoaExterna.SemLesao]: 'neutro',
  [ResultadoPessoaExterna.Lesao]: 'atencao',
  [ResultadoPessoaExterna.Obito]: 'alerta',
};

// AcaoPlano reaproveita o enum de StatusControleRisco (Pendente/EmAndamento/Concluido/Vencido, ver
// disclosure em AcaoPlano.cs) — mesma leitura de severidade já usada nos painéis de vencido de
// PGR/Riscos: pendente é neutro (ainda não começou), em andamento chama atenção, concluído é ok,
// vencido é alerta (mesma família "vermelho" de prazo estourado usada em toda a frente).
const tomPorStatusAcaoPlano: Record<number, Tom> = {
  [StatusAcaoPlano.Pendente]: 'neutro',
  [StatusAcaoPlano.EmAndamento]: 'atencao',
  [StatusAcaoPlano.Concluido]: 'ok',
  [StatusAcaoPlano.Vencido]: 'alerta',
};

// Onda 2 Task 20 (camada ui/): detalhe de um acidente/incidente/quase-acidente. DetailPageLayout com
// resumo na lateral e a única ação de fluxo (avançar status) em WorkflowActions — mesmo critério já
// usado em InspecaoDetalhePage.tsx (uma ação só, sem aprovar/reprovar). Retorno antecipado com OU erro
// OU skeleton na carga inicial, nunca cabeçalho+skeleton+erro empilhados (padrão já revisado em
// AprDetalhePage.tsx/PgrDetalhePage.tsx/InspecaoDetalhePage.tsx).
export function AcidenteDetalhePage() {
  const { id } = useParams<{ id: string }>();
  const navigate = useNavigate();
  const [documentoAssinatura, setDocumentoAssinatura] = useState<DocumentoAssinatura | null>(null);
  const [fotoUrls, setFotoUrls] = useState<Record<string, string>>({});
  const [detalhe, setDetalhe] = useState<AcidenteDetalhe | null>(null);
  const [usuarios, setUsuarios] = useState<Usuario[]>([]);
  const [metodologia, setMetodologia] = useState<string>('');
  const [causas, setCausas] = useState<string>('');
  // Justificativa para concluir sem ação do plano: o servidor decide se é obrigatória e devolve a mensagem.
  const [conclusao, setConclusao] = useState<string>('');
  const [observacaoLaudo, setObservacaoLaudo] = useState('');
  // CPF/telefone em claro, só em memória (nunca em localStorage) e só depois de "Mostrar".
  const [dadosClaros, setDadosClaros] = useState<Record<string, { cpf?: string | null; telefone?: string | null }>>({});
  const { usuario } = useUsuarioLogado();
  const [regioesCorpo, setRegioesCorpo] = useState<string[]>([]);
  const [novaAcao, setNovaAcao] = useState(novaAcaoInicial());
  // Reabrir desfaz uma conclusão feita por engano. Não existe mais conclusão manual (24/10/2026): a ação
  // conclui quando o fato vinculado acontece (treinamento, inspeção pelo responsável designado, EPI, DDS, reunião).
  const { confirmar, dialogElement: dialogoConfirmacao } = useConfirmar();
  const sucessoToast = useSucessoToast();
  // "Como se resolve": na nova ação e no Alterar de uma ação existente.
  // "Como comprovar" da nova ação: null = segue a sugestão pelo texto da descrição.
  const [comoEscolhido, setComoEscolhido] = useState<ComoComprovar | null>(null);
  // Prazo: segue o sugerido pelo tipo até o usuário editar.
  const [prazoEditado, setPrazoEditado] = useState(false);
  const [pedidoAgendarReuniao, setPedidoAgendarReuniao] = useState(0);
  const [acaoAlterando, setAcaoAlterando] = useState<AcaoPlano | null>(null);
  const [resolucaoAlterando, setResolucaoAlterando] = useState<ResolucaoEmEdicao>(resolucaoVazia());
  // "Resolvido": qualquer ação pode ser marcada como resolvida à mão, descrevendo como foi resolvida.
  const [acaoResolvendo, setAcaoResolvendo] = useState<AcaoPlano | null>(null);
  const [comoResolvido, setComoResolvido] = useState('');
  // Vincular inspeção/DDS que prova a conclusão (08/12/2026).
  const [acaoEvidencia, setAcaoEvidencia] = useState<{ acao: AcaoPlano; tipo: 'Inspecao' | 'Dds' } | null>(null);
  const [erro, setErro] = useState<string | null>(null);
  const [processando, setProcessando] = useState(false);
  const { visualizar, dialogoVisualizador } = useVisualizadorPdf();

  useEffect(() => {
    let ativo = true;
    const urls: string[] = [];
    void Promise.all((detalhe?.fotos ?? []).map(async f => {
      try {
        const blob = await api.acidentes.baixarFoto(f.id);
        if (!ativo) return null;
        const url = URL.createObjectURL(blob); urls.push(url);
        return [f.id, url] as const;
      } catch { return null; }
    })).then(entries => { if (ativo) setFotoUrls(Object.fromEntries(entries.filter(e => e !== null))); });
    return () => { ativo = false; urls.forEach(url => URL.revokeObjectURL(url)); };
  }, [detalhe]);

  async function carregar() {
    if (!id) return;
    try {
      setErro(null);
      const [det, listaUsuarios] = await Promise.all([api.acidentes.obterDetalhe(id), api.usuarios.listar().catch(() => [] as Usuario[])]);
      setDetalhe(det);
      setUsuarios(listaUsuarios);
      setMetodologia(det.acidente.metodologiaInvestigacao ? String(det.acidente.metodologiaInvestigacao) : '');
      setCausas(det.acidente.causas ?? '');
      setConclusao(det.acidente.conclusaoInvestigacao ?? '');
      setDadosClaros({});
      setRegioesCorpo(det.acidente.regioesCorpo ?? []);
      // Só ocorrência concluída pode ser assinada. Sem documento ainda também conta como "falta assinar":
      // a tela de assinatura cria o documento ao abrir.
      if (det.acidente.status === StatusAcidente.Concluido) {
        setDocumentoAssinatura(await api.assinatura.obter('Acidente', id).catch(() => null));
      } else {
        setDocumentoAssinatura(null);
      }
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Falha ao carregar acidente.');
    }
  }

  useEffect(() => {
    carregar();
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [id]);

  // O PUT regrava a ocorrência inteira: parte do que está gravado e troca só o que a tela editou.
  // Sem regioesCorpo no corpo, a API mantém o mapa corporal gravado.
  function dadosGravados(a: Acidente): AtualizarAcidentePayload {
    return {
      tipo: a.tipo,
      obraId: a.obraId,
      trabalhadorId: a.trabalhadorId,
      trabalhadoresIds: a.envolvidos.map((e) => e.trabalhadorId),
      atividadeId: a.atividadeId,
      local: a.local,
      data: a.data,
      hora: a.hora,
      descricao: a.descricao,
      lesao: a.lesao,
      consequencia: a.consequencia,
      atendimento: a.atendimento,
      houveAfastamento: a.houveAfastamento,
      diasAfastamento: a.diasAfastamento,
      numeroCat: a.numeroCat,
      gravidade: a.gravidade,
      // Exigido na incapacidade permanente parcial; nos demais casos a API recalcula pela tabela.
      diasDebitadosInformados: a.diasDebitados || null,
      metodologiaInvestigacao: a.metodologiaInvestigacao,
      causas: a.causas,
    };
  }

  async function salvarInvestigacao() {
    if (!id || !detalhe) return;
    try {
      setProcessando(true);
      setErro(null);
      await api.acidentes.atualizar(id, {
        ...dadosGravados(detalhe.acidente),
        metodologiaInvestigacao: metodologia ? Number(metodologia) : null,
        causas: causas || null,
      });
      await carregar();
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Falha ao salvar dados da investigação.');
    } finally {
      setProcessando(false);
    }
  }

  async function salvarRegioesCorpo() {
    if (!id || !detalhe) return;
    try {
      setProcessando(true);
      setErro(null);
      await api.acidentes.atualizar(id, { ...dadosGravados(detalhe.acidente), regioesCorpo });
      await carregar();
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Falha ao salvar as partes do corpo atingidas.');
    } finally {
      setProcessando(false);
    }
  }

  // Entra em WorkflowActions: retornar `false` mantém o formulário aberto (aqui não há formulário —
  // a ação executa direto — mas o contrato pede erro tratado sem lançar, mesmo padrão de
  // InspecaoDetalhePage.tsx/AprDetalhePage.tsx).
  async function avancarStatus() {
    if (!id) return false;
    try {
      setProcessando(true);
      setErro(null);
      await api.acidentes.avancarStatus(id, conclusao);
      await carregar();
    } catch (e) {
      setErro(
        e instanceof Error
          ? e.message
          : 'Falha ao avançar status. Confira se todas as ações do plano já foram concluídas.',
      );
      return false;
    } finally {
      setProcessando(false);
    }
  }

  async function aguardarLaudo() {
    if (!id) return false;
    try {
      setProcessando(true);
      setErro(null);
      await api.acidentes.aguardarLaudo(id, observacaoLaudo);
      setObservacaoLaudo('');
      await carregar();
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Falha ao deixar a investigação aguardando o laudo.');
      return false;
    } finally {
      setProcessando(false);
    }
  }

  async function retomarInvestigacao() {
    if (!id) return false;
    try {
      setProcessando(true);
      setErro(null);
      await api.acidentes.retomarInvestigacao(id);
      await carregar();
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Falha ao retomar a investigação.');
      return false;
    } finally {
      setProcessando(false);
    }
  }

  async function alternarProvidencia(codigo: string, concluida: boolean) {
    if (!id) return;
    try {
      setProcessando(true);
      setErro(null);
      await api.acidentes.atualizarProvidenciasObito(id, [{ codigo, concluida }]);
      await carregar();
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Falha ao atualizar as providências do óbito.');
    } finally {
      setProcessando(false);
    }
  }

  // "Mostrar" só existe para quem tem acidente:ver_dados_pessoais; cada consulta fica auditada no servidor.
  async function mostrarDadosPessoais(pessoaId: string) {
    if (!id) return;
    try {
      setErro(null);
      const dados = await api.acidentes.obterDadosPessoaisPessoaExterna(id, pessoaId);
      setDadosClaros((atual) => ({ ...atual, [pessoaId]: { cpf: dados.cpf, telefone: dados.telefone } }));
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Não foi possível mostrar os dados pessoais.');
    }
  }

  function ocultarDadosPessoais(pessoaId: string) {
    setDadosClaros((atual) => Object.fromEntries(Object.entries(atual).filter(([chave]) => chave !== pessoaId)));
  }

  async function criarAcao() {
    if (!id) return;
    if (!novaAcao.descricao.trim()) {
      setErro('Informe a descrição da ação do plano.');
      return;
    }
    if (!novaAcao.responsavelUsuarioId) {
      setErro('Designe quem vai resolver a ação.');
      return;
    }
    const como = comoEscolhido ?? sugerirComoComprovar(novaAcao.descricao);
    // Reunião: a ocorrência tem uma reunião de análise só, que já é ação do plano (ReuniaoAnaliseOcorrenciaServico).
    // Sem reunião, abre o agendamento existente; com reunião, ela já comprova — não duplica a ação.
    if (como === 'Reuniao') {
      if (!detalhe?.reuniao) {
        setPedidoAgendarReuniao((n) => n + 1);
        document.getElementById('cartao-reuniao-analise')?.scrollIntoView({ behavior: 'smooth', block: 'start' });
        sucessoToast('Agende a reunião de análise: ela entra no plano como ação e conclui quando for realizada.');
      } else {
        setErro('A reunião de análise desta ocorrência já está no plano e conclui quando for registrada como realizada. Para outra ação, escolha Inspeção ou DDS.');
      }
      return;
    }
    const prazo = prazoEditado ? novaAcao.prazo : prazoSugerido(como, new Date());
    try {
      setProcessando(true);
      setErro(null);
      await api.acoesPlano.criar({
        origemTipo: 'Acidente',
        origemId: id,
        ...novaAcao,
        responsavelUsuarioId: novaAcao.responsavelUsuarioId || null,
        prazo: prazo || null,
        // Inspeção sem tipo: a inspeção específica é escolhida depois pelo botão da linha.
        tipoResolucao: como === 'Dds' ? TipoResolucaoAcaoPlano.Dds : TipoResolucaoAcaoPlano.Inspecao,
        resolucaoCursoTreinamentoId: null,
        resolucaoTipoInspecao: null,
        resolucaoTemaInspecaoId: null,
        resolucaoCatalogoEpiId: null,
      });
      setNovaAcao(novaAcaoInicial());
      setComoEscolhido(null);
      setPrazoEditado(false);
      if (como === 'Dds') sucessoToast('Ação criada e tema agendado no DDS de amanhã.');
      await carregar();
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Falha ao criar ação do plano.');
    } finally {
      setProcessando(false);
    }
  }

  async function salvarResolucao() {
    if (!acaoAlterando) return;
    const pendencia = pendenciaResolucao(resolucaoAlterando);
    if (pendencia) {
      setErro(pendencia);
      return;
    }
    try {
      setProcessando(true);
      setErro(null);
      await api.acidentes.definirResolucaoAcao(acaoAlterando.id, payloadResolucao(resolucaoAlterando));
      setAcaoAlterando(null);
      await carregar();
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Falha ao alterar como a ação se resolve.');
    } finally {
      setProcessando(false);
    }
  }

  async function salvarResolvido() {
    if (!acaoResolvendo) return;
    const texto = comoResolvido.trim();
    if (!texto) {
      setErro('Descreva como a ação foi resolvida.');
      return;
    }
    try {
      setProcessando(true);
      setErro(null);
      await api.acidentes.concluirAcao(acaoResolvendo.id, texto);
      setAcaoResolvendo(null);
      await carregar();
      sucessoToast('Ação marcada como resolvida.');
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Falha ao marcar a ação como resolvida.');
    } finally {
      setProcessando(false);
    }
  }

  async function reabrirAcao(acao: AcaoPlano) {
    const ok = await confirmar({
      titulo: 'Reabrir ação?',
      mensagem: `"${acao.descricao}" volta para Pendente e o registro de conclusão é apagado. Use quando ela foi concluída por engano.`,
      rotuloConfirmar: 'Reabrir ação',
      tom: 'neutro',
    });
    if (!ok) return;
    try {
      setProcessando(true);
      setErro(null);
      await api.acidentes.reabrirAcao(acao.id);
      await carregar();
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Falha ao reabrir a ação do plano.');
    } finally {
      setProcessando(false);
    }
  }

  async function reabrirSemExecucao() {
    if (!id) return;
    const ok = await confirmar({
      titulo: 'Reabrir ações concluídas sem execução?',
      mensagem:
        'Reabre todas as ações do plano que foram concluídas sem o fato que as resolve: concluídas à mão, treinamento ou inspeção que não aconteceu, DDS ou reunião ainda não realizados. As que foram concluídas pelo fato real ficam como estão. Atenção: isso também reabre as que foram marcadas como resolvidas à mão.',
      rotuloConfirmar: 'Reabrir ações',
      tom: 'neutro',
    });
    if (!ok) return;
    try {
      setProcessando(true);
      setErro(null);
      const { reabertas } = await api.acidentes.reabrirAcoesSemExecucao(id);
      await carregar();
      sucessoToast(reabertas === 0 ? 'Nenhuma ação estava concluída sem execução.' : `${reabertas} ${reabertas === 1 ? 'ação reaberta' : 'ações reabertas'}.`);
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Falha ao reabrir as ações do plano.');
    } finally {
      setProcessando(false);
    }
  }

  function nomeArquivoPdf(det: AcidenteDetalhe) {
    return `investigacao-${tipoOcorrenciaLabel[det.acidente.tipo].toLowerCase().replace(/\s+/g, '-')}-${det.acidente.data?.slice(0, 10)}.pdf`;
  }

  function visualizarPdf() {
    if (!id || !detalhe) return;
    void visualizar({ titulo: 'Relatório de investigação', nomeArquivo: nomeArquivoPdf(detalhe), obter: () => api.acidentes.baixarPdf(id) });
  }

  if (!id) return <FeedbackInline tom="erro">Acidente não encontrado.</FeedbackInline>;

  // Erro na carga inicial precisa aparecer aqui: sem isso o skeleton ficaria para sempre e a falha
  // (API fora, id inexistente) não teria onde ser lida.
  if (!detalhe) {
    return erro ? (
      <FeedbackInline tom="erro" acao={{ rotulo: 'Tentar de novo', aoClicar: () => void carregar() }}>
        {erro}
      </FeedbackInline>
    ) : (
      <Text>Carregando...</Text>
    );
  }

  const a = detalhe.acidente;
  // Registro de ocorrência (fora da obra, 08/12/2026): aba própria, reunião opcional, sem análise de causas.
  const registro = a.tipo === TipoOcorrencia.RegistroOcorrencia;
  const secaoOcorrencia = registro ? 'registro-ocorrencia' : 'acidentes';

  const fotosObrigatorias = a.exigeTresFotos === true;
  const pessoasExternas = a.pessoasExternas ?? [];
  const testemunhas = a.testemunhas ?? [];
  const temObito = a.gravidade === GravidadeAcidente.Obito || pessoasExternas.some((p) => p.resultado === ResultadoPessoaExterna.Obito);
  const podeEditarProvidencias = a.status !== StatusAcidente.Concluido && podeNaObra(usuario, 'acidente:editar', a.obraId);
  const podeVerDadosPessoais = podeNaObra(usuario, 'acidente:ver_dados_pessoais', a.obraId);

  const acoes: AcaoWorkflow[] = [];
  if (a.status === StatusAcidente.AguardandoLaudo) {
    acoes.push({
      chave: 'retomar-investigacao',
      rotulo: 'Retomar investigação',
      descricao: 'O laudo chegou ou a investigação pode seguir: a ocorrência volta para Em investigação.',
      tom: 'primario',
      habilitada: true,
      aoExecutar: retomarInvestigacao,
    });
  } else if (registro && a.status !== StatusAcidente.Concluido) {
    // Registro de ocorrência: sem investigação; finaliza direto quando as ações têm evidência.
    acoes.push({
      chave: 'avancar-status',
      rotulo: 'Finalizar registro',
      finalizacao: true,
      pendencias: [
        ...(fotosObrigatorias ? pendenciasGrade(detalhe.fotos ?? []) : []),
        ...(detalhe.acoesPlano.some((acao) => acao.status !== StatusAcaoPlano.Concluido) ? ['Vincule a inspeção ou o DDS de cada ação do plano.'] : []),
      ],
      descricao: 'Finaliza o registro. Depois disso o plano de ação não muda mais.',
      tom: 'primario',
      habilitada: true,
      aoExecutar: avancarStatus,
    });
  } else if (a.status !== StatusAcidente.Concluido) {
    acoes.push({
      chave: 'avancar-status',
      rotulo: a.status === StatusAcidente.EmInvestigacao ? 'Finalizar investigação do acidente' : 'Iniciar investigação',
      finalizacao: a.status === StatusAcidente.EmInvestigacao,
      pendencias: a.status === StatusAcidente.EmInvestigacao ? [
        ...(fotosObrigatorias ? pendenciasGrade(detalhe.fotos ?? []) : []),
        ...(detalhe.reuniao?.realizadaEm || detalhe.acidente.tipo === TipoOcorrencia.RegistroOcorrencia ? [] : ['Registre a reunião de análise como realizada.']),
        ...(detalhe.acoesPlano.some(acao => acao.status !== StatusAcaoPlano.Concluido) ? ['Conclua as ações do plano que estão pendentes.'] : []),
      ] : [],
      descricao: 'Confira se as ações do plano em aberto já foram concluídas antes de avançar.',
      tom: 'primario',
      habilitada: true,
      aoExecutar: avancarStatus,
    });
    if (a.status === StatusAcidente.EmInvestigacao) {
      acoes.push({
        chave: 'aguardar-laudo',
        rotulo: 'Aguardar laudo',
        descricao: 'Pausa a investigação à espera do laudo oficial (por exemplo, em caso de óbito).',
        tom: 'neutro',
        habilitada: true,
        rotuloExecutar: 'Aguardar laudo',
        formulario: (
          <Field label="Observação (opcional)">
            <Textarea
              value={observacaoLaudo}
              maxLength={500}
              rows={3}
              placeholder="Ex.: laudo solicitado ao órgão competente."
              onChange={(_, d) => setObservacaoLaudo(d.value)}
            />
          </Field>
        ),
        aoExecutar: aguardarLaudo,
      });
    }
  }

  const sugestaoComo = sugerirComoComprovar(novaAcao.descricao);
  const comoNovaAcao = comoEscolhido ?? sugestaoComo;
  const prazoNovaAcao = prazoEditado ? (novaAcao.prazo ?? '') : prazoSugerido(comoNovaAcao, new Date(), detalhe.reuniao?.inicio);
  const agora = new Date();
  const hojeIso = `${agora.getFullYear()}-${String(agora.getMonth() + 1).padStart(2, '0')}-${String(agora.getDate()).padStart(2, '0')}`;
  // Aberta, prazo estourado e sem documento que a comprove.
  const acaoVencida = (acao: AcaoPlano) =>
    acao.status !== StatusAcaoPlano.Concluido && !acao.dataValidacao && !acao.evidenciaInspecaoId && !acao.evidenciaDdsId
    && !!acao.prazo && acao.prazo.slice(0, 10) < hojeIso;

  const colunasAcoes: Coluna<AcaoPlano>[] = [
    { chave: 'tipo', rotulo: 'Tipo', render: (acao) => tipoAcaoPlanoLabel[acao.tipo] },
    {
      chave: 'descricao',
      rotulo: 'Descrição',
      render: (acao) => (
        <div style={{ display: 'grid', gap: 2 }}>
          <span>{acao.descricao}</span>
          {acao.fundamentacao && <Legenda>{acao.fundamentacao}</Legenda>}
        </div>
      ),
    },
    {
      chave: 'resolucao',
      rotulo: 'Como se resolve',
      render: (acao) => (
        <div style={{ display: 'grid', gap: 2 }}>
          <span>
            <StatusChip tom={acao.tipoResolucaoAutomatica || acao.tipoResolucao === TipoResolucaoAcaoPlano.Dds ? 'info' : 'atencao'}>
              {acao.tipoResolucaoAutomatica ? 'Automática' : acao.tipoResolucao === TipoResolucaoAcaoPlano.Dds ? 'Vincular DDS' : 'Sem vínculo'}
            </StatusChip>
          </span>
          {acao.status === StatusAcaoPlano.Concluido && (acao.evidenciaInspecaoId || acao.evidenciaDdsId) ? (
            <div style={{ display: 'grid', gap: 2, justifyItems: 'start' }}>
              <Tooltip content={acao.evidenciaResumo ? `Abrir: ${acao.evidenciaResumo}` : 'Abrir o documento que comprova a ação'} relationship="description">
                <Button
                  appearance="transparent"
                  size="small"
                  style={{ padding: 0, minWidth: 0 }}
                  onClick={() =>
                    navigate(acao.evidenciaInspecaoId ? `/prevencao/inspecoes/${acao.evidenciaInspecaoId}` : `/prevencao/dds/dia/${acao.evidenciaDdsId}`)
                  }
                >
                  <StatusChip tom="ok">
                    {`✓ ${acao.evidenciaInspecaoId ? 'Inspeção' : 'DDS'}${acao.dataConclusao ? ` ${acao.dataConclusao.slice(8, 10)}/${acao.dataConclusao.slice(5, 7)}` : ''}`}
                  </StatusChip>
                </Button>
              </Tooltip>
              {acao.evidenciaResumo && <Legenda>{acao.evidenciaResumo}</Legenda>}
            </div>
          ) : acao.evidenciaResumo ? (
            <Legenda>Evidência: {acao.evidenciaResumo}</Legenda>
          ) : acao.status === StatusAcaoPlano.Concluido && acao.descricaoConclusao ? (
            <Legenda>Como foi resolvido: "{acao.descricaoConclusao}"</Legenda>
          ) : acao.tipoResolucaoAutomatica ? (
            <Legenda>{acao.resolucaoAutomatica}</Legenda>
          ) : acao.status === StatusAcaoPlano.Concluido ? null : acao.tipoResolucao === TipoResolucaoAcaoPlano.Dds ? (
            <Legenda>Conclui ao vincular o DDS realizado (encerrado e assinado).</Legenda>
          ) : (
            <Legenda>Conclui ao vincular a inspeção finalizada e assinada pelo botão Inspeção.</Legenda>
          )}
        </div>
      ),
    },
    { chave: 'responsavel', rotulo: 'Responsável', render: (acao) => acao.responsavelUsuarioNome ?? '—' },
    { chave: 'prioridade', rotulo: 'Prioridade', render: (acao) => prioridadeAcaoLabel[acao.prioridade] },
    {
      chave: 'prazo',
      rotulo: 'Prazo',
      render: (acao) =>
        acaoVencida(acao) ? (
          <div style={{ display: 'grid', gap: 2, justifyItems: 'start' }}>
            <span>{dataBr(acao.prazo)}</span>
            <StatusChip tom="alerta">Vencida</StatusChip>
          </div>
        ) : (
          dataBr(acao.prazo)
        ),
    },
    {
      chave: 'status',
      rotulo: 'Status',
      render: (acao) => {
        const concluida = acao.status === StatusAcaoPlano.Concluido;
        const quem = acao.concluidoPorUsuarioNome ?? acao.validadoPorUsuarioNome;
        if (!concluida && acao.tipoResolucaoAutomatica)
          return (
            <div style={{ display: 'grid', gap: 2 }}>
              <span>
                <StatusChip tom="atencao">{acao.rotuloAguardando ?? 'Aguardando'}</StatusChip>
              </span>
              {acao.progressoResolucao && <Legenda>{acao.progressoResolucao}</Legenda>}
            </div>
          );
        return (
          <div style={{ display: 'grid', gap: 2 }}>
            <span>
              <StatusChip tom={tomPorStatusAcaoPlano[acao.status] ?? 'neutro'}>
                {concluida && acao.dataConclusao
                  ? `Concluída ${acao.dataConclusao.slice(8, 10)}/${acao.dataConclusao.slice(5, 7)}`
                  : statusAcaoPlanoLabel[acao.status]}
              </StatusChip>
            </span>
            {concluida && quem && <Legenda>por {quem}</Legenda>}
          </div>
        );
      },
    },
  ];

  const faltaAssinar =
    a.status === StatusAcidente.Concluido &&
    (documentoAssinatura === null || documentoAssinatura.status === StatusDocumentoAssinatura.EmAndamento);
  // Duas assinaturas (23/11/2026): técnico de segurança por digital/facial e engenheiro de segurança pelo login.
  const faltaTecnico = !detalhe.assinaturaTecnicoFeita;
  const faltaEngenheiro = !detalhe.assinaturaEngenheiroFeita;
  const mensagemAssinatura = faltaTecnico && faltaEngenheiro
    ? 'Faltam as assinaturas do técnico e do engenheiro de segurança.'
    : faltaTecnico
      ? 'Falta a assinatura do técnico de segurança.'
      : 'Falta a assinatura do engenheiro de segurança.';

  async function assinarComoEngenheiro() {
    if (!id) return;
    setProcessando(true);
    setErro(null);
    try {
      const documentoId = documentoAssinatura?.id ?? (await api.assinatura.criar('Acidente', id)).id;
      await api.assinatura.assinarComSessao(documentoId);
      await carregar();
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Não foi possível registrar a assinatura do engenheiro.');
    } finally {
      setProcessando(false);
    }
  }

  return (
    <DetailPageLayout
      cabecalho={{
        titulo: `${tipoOcorrenciaLabel[a.tipo]} — ${a.local}`,
        status: (
          <StatusChip tom={tomPorStatusAcidente[a.status] ?? 'neutro'}>
            {registro ? (a.status === StatusAcidente.Concluido ? 'Finalizado' : 'Registrado') : statusAcidenteLabel[a.status]}
          </StatusChip>
        ),
        voltarPara: `/ocorrencias?secao=${secaoOcorrencia}`,
        rotuloVoltar: 'Voltar para Ocorrências',
        acoes: (
          <>
            <BotaoAcao tom="ver" icon={<Eye24Regular />} onClick={visualizarPdf} aria-label="Ver e baixar o relatório de investigação">
              PDF
            </BotaoAcao>
            <BotaoEnviarOcorrencia acidenteId={a.id} concluida={a.status === StatusAcidente.Concluido} aoVerPdf={visualizarPdf} />
            {dialogoVisualizador}
          </>
        ),
      }}
      lateral={
        <>
          <Card densidade="compacta" titulo="Resumo">
            <FormGrid>
              <Campo span={12}>
                <Field label="Obra">
                  <Input value={a.obraNome ?? '—'} readOnly />
                </Field>
              </Campo>
              {a.envolvidos.length > 0 && (
                <Campo span={12}>
                  <Field label={a.envolvidos.length > 1 ? `Funcionários envolvidos (${a.envolvidos.length})` : 'Funcionário'}>
                    <Textarea value={a.envolvidos.map((e) => e.nome).join('\n')} readOnly rows={Math.min(a.envolvidos.length, 6)} />
                  </Field>
                </Campo>
              )}
              {testemunhas.length > 0 && (
                <Campo span={12}>
                  <Field label={`Testemunhas (${testemunhas.length})`}>
                    <Textarea value={testemunhas.map((t) => t.nome).join('\n')} readOnly rows={Math.min(testemunhas.length, 6)} />
                  </Field>
                </Campo>
              )}
              {a.atividadeNome && (
                <Campo span={12}>
                  <Field label="Atividade">
                    <Input value={a.atividadeNome} readOnly />
                  </Field>
                </Campo>
              )}
              <Campo span={12}>
                <Field label="Data">
                  <Input value={dataBr(a.data)} readOnly />
                </Field>
              </Campo>
              {a.lesao && (
                <Campo span={12}>
                  <Field label="Lesão">
                    <Input value={a.lesao} readOnly />
                  </Field>
                </Campo>
              )}
              {a.consequencia && (
                <Campo span={12}>
                  <Field label="Consequência">
                    <Input value={a.consequencia} readOnly />
                  </Field>
                </Campo>
              )}
              {a.atendimento && (
                <Campo span={12}>
                  <Field label="Atendimento">
                    <Input value={a.atendimento} readOnly />
                  </Field>
                </Campo>
              )}
              {a.houveAfastamento && (
                <Campo span={12}>
                  <Field label="Afastamento">
                    <Input value={`${a.diasAfastamento ?? '—'} dia(s)`} readOnly />
                  </Field>
                </Campo>
              )}
              {a.numeroCat && !a.exigeCat && (
                <Campo span={12}>
                  <Field label="CAT">
                    <Input value={a.numeroCat} readOnly />
                  </Field>
                </Campo>
              )}
            </FormGrid>
          </Card>
          <BlocoCat
            acidente={a}
            podeEditar={podeNaObra(usuario, 'acidente:editar', a.obraId)}
            aoAbrirComprovante={() => void visualizar({
              titulo: 'Comprovante da CAT',
              nomeArquivo: `CAT-${a.numeroCat ?? a.id}.pdf`,
              obter: async () => {
                const blob = await api.acidentes.baixarComprovanteCat(a.id);
                if (!blob) throw new Error('Comprovante não encontrado.');
                return blob;
              },
            })}
            aoRegistrar={async () => {
              await carregar();
              sucessoToast('CAT registrada.');
            }}
          />
          {pessoasExternas.length > 0 && (
            <Card densidade="compacta" titulo={`Pessoas externas envolvidas (${pessoasExternas.length})`}>
              <div style={{ display: 'grid', gap: 16 }}>
                {pessoasExternas.map((p) => {
                  const claros = dadosClaros[p.id];
                  return (
                    <div key={p.id} style={{ display: 'grid', gap: 8 }}>
                      <div style={{ fontWeight: 700, fontSize: 15, display: 'flex', flexWrap: 'wrap', gap: 8, alignItems: 'center' }}>
                        {p.nome}
                        <StatusChip tom={tomPorResultadoPessoaExterna[p.resultado] ?? 'neutro'}>
                          {resultadoPessoaExternaLabel[p.resultado]}
                        </StatusChip>
                      </div>
                      <dl style={{ display: 'grid', gridTemplateColumns: 'minmax(90px, 120px) 1fr', gap: '6px 12px', margin: 0, fontSize: 13 }}>
                        <dt>Vínculo</dt>
                        <dd style={{ margin: 0 }}>{vinculoPessoaExternaLabel[p.vinculo]}</dd>
                        {p.vinculo === VinculoPessoaExterna.Terceiro && p.empresa && (<><dt>Empresa</dt><dd style={{ margin: 0 }}>{p.empresa}</dd></>)}
                        {p.idade != null && (<><dt>Idade</dt><dd style={{ margin: 0 }}>{p.idade} anos</dd></>)}
                        {p.lesao && (<><dt>Situação</dt><dd style={{ margin: 0 }}>{p.lesao}</dd></>)}
                        {p.atendimento && (<><dt>Atendimento</dt><dd style={{ margin: 0 }}>{p.atendimento}</dd></>)}
                        {p.cpfMascarado && (
                          <>
                            <dt>CPF</dt>
                            <dd style={{ margin: 0 }}>
                              {claros ? formatarCpf(claros.cpf ?? '') || '—' : <span style={{ letterSpacing: '0.08em' }}>{p.cpfMascarado}</span>}
                            </dd>
                          </>
                        )}
                        {p.telefoneMascarado && (
                          <>
                            <dt>Contato</dt>
                            <dd style={{ margin: 0 }}>
                              {claros ? (claros.telefone ? formatarTelefone(claros.telefone) : '—') : <span style={{ letterSpacing: '0.08em' }}>{p.telefoneMascarado}</span>}
                            </dd>
                          </>
                        )}
                      </dl>
                      {(p.cpfMascarado || p.telefoneMascarado) && podeVerDadosPessoais && (
                        <div>
                          {claros ? (
                            <Button size="small" appearance="subtle" onClick={() => ocultarDadosPessoais(p.id)}>
                              Ocultar dados pessoais
                            </Button>
                          ) : (
                            <>
                              <Button size="small" appearance="secondary" onClick={() => void mostrarDadosPessoais(p.id)}>
                                Mostrar CPF e contato
                              </Button>
                              <Legenda>O acesso fica registrado.</Legenda>
                            </>
                          )}
                        </div>
                      )}
                    </div>
                  );
                })}
                <Legenda>Não gera CAT nem entra nos indicadores NBR 14280.</Legenda>
              </div>
            </Card>
          )}
          {temObito && (
            <LembreteProvidenciasObito
              itens={a.providenciasObito}
              aoAlternar={a.providenciasObito ? (codigo, concluida) => void alternarProvidencia(codigo, concluida) : undefined}
              desabilitado={processando || !podeEditarProvidencias}
            />
          )}
          {acoes.length > 0 && (
            <Card densidade="compacta" titulo="Ações disponíveis">
              <WorkflowActions acoes={acoes} processando={processando} erro={erro} />
            </Card>
          )}
        </>
      }
    >
      {faltaAssinar && (
        <FaixaAssinatura
          acao={
            <>
              {faltaTecnico && (
                <BotaoAcao
                  tom="assinar"
                  icon={<Signature24Regular />}
                  aria-label="Assinar como técnico de segurança"
                  onClick={() => navigate(`/acidentes/${id}/assinar`)}
                >
                  Assinar como técnico
                </BotaoAcao>
              )}
              {faltaEngenheiro && (
                <BotaoAcao
                  tom="assinar"
                  icon={<Signature24Regular />}
                  aria-label="Assinar como engenheiro de segurança"
                  disabled={processando}
                  onClick={() => void assinarComoEngenheiro()}
                >
                  Assinar como engenheiro
                </BotaoAcao>
              )}
            </>
          }
        >
          {mensagemAssinatura}
        </FaixaAssinatura>
      )}

      {erro && (
        <FeedbackInline tom="erro" aoFechar={() => setErro(null)}>
          {erro}
        </FeedbackInline>
      )}

      <div id="cartao-reuniao-analise">
      <CartaoReuniaoAnalise
        acidenteId={a.id}
        reuniao={detalhe.reuniao ?? null}
        usuarios={usuarios}
        somenteLeitura={a.status === StatusAcidente.Concluido}
        aoAtualizar={carregar}
        opcional={registro}
        pedidoAgendar={pedidoAgendarReuniao}
      />
      </div>

      <Card titulo={a.tipo === 1 ? 'Fotos do local do acidente' : 'Fotos do local'}>
        <GradeFotosEvidencia titulo={fotosObrigatorias ? 'Três fotos obrigatórias' : 'Até três fotos (opcionais)'} total={3}
          opcional={!fotosObrigatorias}
          permitirArquivo
          subtitulo="Registre a visão geral, o ponto da ocorrência e um detalhe relevante. Confira os dados antes de sair do local."
          contextoFoto={{ registroId: a.id, obraId: a.obraId, obraNome: a.obraNome ?? '', local: a.local }}
          fotos={(detalhe.fotos ?? []).map(f => ({ ...f, url: fotoUrls[f.id] }))}
          somenteLeitura={a.status === StatusAcidente.Concluido}
          onSelecionarFoto={async (ordem, arquivo) => { await api.acidentes.anexarFoto(a.id, ordem, arquivo); await carregar(); }}
          onRemoverFoto={async fotoId => { try { await api.acidentes.removerFoto(fotoId); await carregar(); } catch (e) { setErro(e instanceof Error ? e.message : 'Falha ao remover foto.'); } }}
          onErroValidacao={setErro} />
      </Card>
      <Text style={{ display: 'block' }}>{a.descricao}</Text>

      {(a.tipo === TipoOcorrencia.Acidente || a.tipo === TipoOcorrencia.DoencaOcupacional || Boolean(a.lesao) || regioesCorpo.length > 0) && (
        <Card titulo="Partes do corpo atingidas" subtitulo="Saem no relatório de investigação, junto com a lesão.">
          <MapaCorporal
            selecionadas={regioesCorpo}
            aoAlterar={a.status === StatusAcidente.Concluido ? undefined : setRegioesCorpo}
          />
          {a.status !== StatusAcidente.Concluido && (
            <FormRodape>
              <Button
                appearance="primary"
                icon={<Save24Regular />}
                onClick={salvarRegioesCorpo}
                disabled={processando || [...regioesCorpo].sort().join() === [...(a.regioesCorpo ?? [])].sort().join()}
              >
                Salvar partes do corpo
              </Button>
            </FormRodape>
          )}
        </Card>
      )}

      {!registro && (
      <Card titulo="Investigação (Seção 28 — análise de causas)">
        <FormSection titulo="Dados da Investigação" numero={1} primeira>
          <FormGrid>
            <Campo span={4}>
              <Field label="Metodologia de investigação">
                <Select value={metodologia} onChange={(_, d) => setMetodologia(d.value)}>
                  <option value="">Não definida</option>
                  {Object.entries(metodologiaInvestigacaoLabel).map(([valor, rotulo]) => (
                    <option key={valor} value={valor}>
                      {rotulo}
                    </option>
                  ))}
                </Select>
              </Field>
            </Campo>
            <Campo span={6}>
              <Field label="Causas identificadas">
                <Textarea value={causas} onChange={(_, d) => setCausas(d.value)} />
              </Field>
            </Campo>
            {a.status !== StatusAcidente.Concluido ? (
              <Campo span={12}>
                <Field
                  label="Conclusão da investigação"
                  hint="Obrigatória para finalizar quando a investigação não gera ações no plano. A justificativa escrita aqui segue junto ao finalizar."
                >
                  <Textarea value={conclusao} maxLength={4000} rows={3} onChange={(_, d) => setConclusao(d.value)} />
                </Field>
              </Campo>
            ) : (
              a.conclusaoInvestigacao && (
                <Campo span={12}>
                  <Field label="Conclusão da investigação">
                    <Textarea value={a.conclusaoInvestigacao} readOnly rows={3} />
                  </Field>
                </Campo>
              )
            )}
          </FormGrid>
        </FormSection>
        <FormRodape>
          <Button appearance="primary" icon={<Save24Regular />} onClick={salvarInvestigacao} disabled={processando}>
            Salvar investigação
          </Button>
        </FormRodape>
      </Card>
      )}

      <Card titulo="Nova ação do plano">
        <FormSection titulo="Nova Ação do Plano" numero={1} primeira>
          <FormGrid>
            <Campo span={2}>
              <Field label="Tipo">
                <Select
                  value={String(novaAcao.tipo)}
                  onChange={(_, d) => setNovaAcao({ ...novaAcao, tipo: Number(d.value) })}
                >
                  {Object.entries(tipoAcaoPlanoLabel)
                    // Registro de ocorrência (fora da obra): não há falha da obra, então não há ação corretiva.
                    .filter(([valor]) => !(a.tipo === TipoOcorrencia.RegistroOcorrencia && Number(valor) === TipoAcaoPlano.Corretiva))
                    .map(([valor, rotulo]) => (
                    <option key={valor} value={valor}>
                      {rotulo}
                    </option>
                  ))}
                </Select>
              </Field>
            </Campo>
            <Campo span={3}>
              <Field label="Descrição" required>
                <Input value={novaAcao.descricao} onChange={(_, d) => setNovaAcao({ ...novaAcao, descricao: d.value })} />
              </Field>
            </Campo>
            <Campo span={3}>
              <Field label="Responsável" required dica="Quem vai resolver a ação. Para inspeção, só vale a inspeção finalizada por esta pessoa.">
                <Select
                  value={novaAcao.responsavelUsuarioId ?? ''}
                  onChange={(_, d) => setNovaAcao({ ...novaAcao, responsavelUsuarioId: d.value })}
                >
                  <option value="">Selecione</option>
                  {usuarios.map((usuario) => (
                    <option key={usuario.id} value={usuario.id}>
                      {usuario.nome}
                    </option>
                  ))}
                </Select>
              </Field>
            </Campo>
            <Campo span={2}>
              <Field label="Prioridade">
                <Select
                  value={String(novaAcao.prioridade)}
                  onChange={(_, d) => setNovaAcao({ ...novaAcao, prioridade: Number(d.value) })}
                >
                  {Object.entries(prioridadeAcaoLabel).map(([valor, rotulo]) => (
                    <option key={valor} value={valor}>
                      {rotulo}
                    </option>
                  ))}
                </Select>
              </Field>
            </Campo>
            <Campo span={2}>
              <Field label="Prazo" dica={prazoEditado ? undefined : 'Sugerido pelo tipo de comprovação; pode alterar.'}>
                <CampoData
                  value={prazoNovaAcao}
                  onChange={(_, d) => {
                    setPrazoEditado(true);
                    setNovaAcao({ ...novaAcao, prazo: d.value });
                  }}
                />
              </Field>
            </Campo>
            <Campo span={12}>
              <Field label="Como comprovar" required>
                <div style={{ display: 'flex', gap: 6, flexWrap: 'wrap', alignItems: 'center' }}>
                  {(['Inspecao', 'Dds', 'Reuniao'] as const).map((opcao) => (
                    <Button
                      key={opcao}
                      size="small"
                      appearance={comoNovaAcao === opcao ? 'primary' : 'secondary'}
                      aria-pressed={comoNovaAcao === opcao}
                      onClick={() => setComoEscolhido(opcao)}
                    >
                      {rotuloComoComprovar[opcao]}
                    </Button>
                  ))}
                  {comoEscolhido === null && novaAcao.descricao.trim() && (
                    <Legenda>Sugestão: {rotuloComoComprovar[sugestaoComo]}</Legenda>
                  )}
                </div>
              </Field>
            </Campo>
            <Campo span={12}>
              <Legenda>
                {comoNovaAcao === 'Inspecao'
                  ? 'Conclui ao vincular, pelo botão Inspeção da linha, a inspeção finalizada e assinada que comprova a ação.'
                  : comoNovaAcao === 'Dds'
                    ? 'O tema entra no DDS de amanhã desta obra; a ação conclui quando o DDS for encerrado com ele ou ao vincular o DDS na linha.'
                    : detalhe.reuniao
                      ? 'A reunião de análise já está agendada e no plano; ela conclui quando for registrada como realizada.'
                      : 'Abre o agendamento da reunião de análise; ela entra no plano como ação e conclui quando for realizada.'}
              </Legenda>
            </Campo>
          </FormGrid>
        </FormSection>
        <FormRodape>
          <Button appearance="primary" onClick={criarAcao} disabled={processando}>
            Adicionar ação
          </Button>
        </FormRodape>
      </Card>

      <Card titulo="Ações do plano">
        {a.status !== StatusAcidente.Concluido && detalhe.acoesPlano.some((acao) => acao.status === StatusAcaoPlano.Concluido || !!acao.dataValidacao) && (
          <div style={{ display: 'flex', justifyContent: 'flex-end', marginBottom: 8 }}>
            <Button appearance="secondary" size="small" onClick={() => void reabrirSemExecucao()} disabled={processando}>
              Reabrir ações concluídas sem execução
            </Button>
          </div>
        )}
        <DataTable
          aria-label="Ações do plano"
          colunas={colunasAcoes}
          linhas={detalhe.acoesPlano}
          chaveLinha={(acao) => acao.id}
          tomLinha={(acao) => (acaoVencida(acao) ? 'alerta' : null)}
          vazio={{ titulo: 'Nenhuma ação do plano cadastrada ainda.' }}
          acoesLinha={(acao) => {
            if (a.status === StatusAcidente.Concluido) return null;
            const concluida = acao.status === StatusAcaoPlano.Concluido || !!acao.dataValidacao;
            // Qual documento prova esta ação: inspeção, DDS ou (sem vínculo definido) qualquer um dos dois.
            const tipoEvidencia: 'Inspecao' | 'Dds' | null =
              acao.tipoResolucao === TipoResolucaoAcaoPlano.Inspecao ? 'Inspecao'
              : acao.tipoResolucao === TipoResolucaoAcaoPlano.Dds || acao.tipoResolucaoAutomatica === 'Dds' ? 'Dds'
              : null;
            // DDS só quando a ação foi agendada como DDS; todo o resto se resolve por inspeção.
            const aceitaDds = tipoEvidencia === 'Dds';
            const aceitaInspecao = !aceitaDds;
            if (concluida)
              return (
                <div style={{ display: 'flex', gap: 4, justifyContent: 'flex-end', alignItems: 'center', flexWrap: 'nowrap', whiteSpace: 'nowrap' }}>
                  {(acao.evidenciaInspecaoId || acao.evidenciaDdsId) ? (
                    <Button
                      appearance="subtle"
                      size="small"
                      icon={<ArrowSwap20Regular />}
                      onClick={() => setAcaoEvidencia({ acao, tipo: acao.evidenciaDdsId ? 'Dds' : 'Inspecao' })}
                      disabled={processando}
                    >
                      Trocar
                    </Button>
                  ) : (
                    <>
                      {aceitaInspecao && (
                        <Tooltip content="Vincular inspeção que comprova a ação" relationship="description">
                          <Button appearance="primary" size="small" icon={<Link20Regular />} onClick={() => setAcaoEvidencia({ acao, tipo: 'Inspecao' })} disabled={processando}>
                            Inspeção
                          </Button>
                        </Tooltip>
                      )}
                      {aceitaDds && (
                        <Tooltip content="Vincular DDS que comprova a ação" relationship="description">
                          <Button appearance="primary" size="small" icon={<Link20Regular />} onClick={() => setAcaoEvidencia({ acao, tipo: 'Dds' })} disabled={processando}>
                            DDS
                          </Button>
                        </Tooltip>
                      )}
                    </>
                  )}
                  <Tooltip content="Reabrir ação" relationship="label">
                    <Button appearance="subtle" size="small" icon={<ArrowUndo20Regular />} onClick={() => void reabrirAcao(acao)} disabled={processando} />
                  </Tooltip>
                </div>
              );
            // Ação aberta: só se conclui vinculando a evidência (inspeção ou DDS; reunião é automática).
            return (
              <div style={{ display: 'flex', gap: 6, justifyContent: 'flex-end', alignItems: 'center', flexWrap: 'nowrap', whiteSpace: 'nowrap' }}>
                {aceitaInspecao && (
                  <Tooltip content="Selecionar inspeção que comprova a ação" relationship="description">
                    <Button appearance="primary" size="small" icon={<Link20Regular />} onClick={() => setAcaoEvidencia({ acao, tipo: 'Inspecao' })} disabled={processando}>
                      Inspeção
                    </Button>
                  </Tooltip>
                )}
                {aceitaDds && (
                  <Tooltip content="Selecionar DDS que comprova a ação" relationship="description">
                    <Button appearance="primary" size="small" icon={<Link20Regular />} onClick={() => setAcaoEvidencia({ acao, tipo: 'Dds' })} disabled={processando}>
                      DDS
                    </Button>
                  </Tooltip>
                )}
              </div>
            );
          }}
        />
      </Card>
      {dialogoConfirmacao}
      <SeletorEvidenciaAcao
        acao={acaoEvidencia?.acao ?? null}
        tipo={acaoEvidencia?.tipo ?? 'Inspecao'}
        aoFechar={() => setAcaoEvidencia(null)}
        aoVincular={async () => {
          setAcaoEvidencia(null);
          await carregar();
          sucessoToast('Evidência vinculada e ação concluída.');
        }}
      />
      <Dialog open={!!acaoResolvendo} onOpenChange={(_, d) => { if (!d.open) setAcaoResolvendo(null); }}>
        <DialogSurface>
          <DialogBody>
            <DialogTitle>Marcar ação como resolvida</DialogTitle>
            <DialogContent>
              <div style={{ display: 'grid', gap: 10 }}>
                <Text>"{acaoResolvendo?.descricao}"</Text>
                <Field label="Como foi resolvido?" required>
                  <Textarea
                    value={comoResolvido}
                    onChange={(_, d) => setComoResolvido(d.value)}
                    rows={4}
                    maxLength={1000}
                    placeholder="Descreva o que foi feito (ex.: andaimes reinspecionados, sapatas repostas)."
                  />
                </Field>
                <Legenda>Fica registrado com seu nome e a data. Se precisar, use Reabrir para desfazer.</Legenda>
                {erro && acaoResolvendo && <FeedbackInline tom="erro">{erro}</FeedbackInline>}
              </div>
            </DialogContent>
            <DialogActions>
              <Button appearance="secondary" onClick={() => setAcaoResolvendo(null)} disabled={processando}>
                Cancelar
              </Button>
              <Button appearance="primary" onClick={() => void salvarResolvido()} disabled={processando}>
                Marcar como resolvida
              </Button>
            </DialogActions>
          </DialogBody>
        </DialogSurface>
      </Dialog>
      <Dialog open={!!acaoAlterando} onOpenChange={(_, d) => { if (!d.open) setAcaoAlterando(null); }}>
        <DialogSurface>
          <DialogBody>
            <DialogTitle>Como esta ação se resolve?</DialogTitle>
            <DialogContent>
              <div style={{ display: 'grid', gap: 10 }}>
                <Text>"{acaoAlterando?.descricao}"</Text>
                <FormGrid>
                  <CampoComoSeResolve valor={resolucaoAlterando} aoMudar={setResolucaoAlterando} />
                </FormGrid>
                {erro && acaoAlterando && <FeedbackInline tom="erro">{erro}</FeedbackInline>}
              </div>
            </DialogContent>
            <DialogActions>
              <Button appearance="secondary" onClick={() => setAcaoAlterando(null)} disabled={processando}>
                Cancelar
              </Button>
              <Button appearance="primary" onClick={() => void salvarResolucao()} disabled={processando}>
                Salvar
              </Button>
            </DialogActions>
          </DialogBody>
        </DialogSurface>
      </Dialog>
    </DetailPageLayout>
  );
}
