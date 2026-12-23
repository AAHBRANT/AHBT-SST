import { useEffect, useMemo, useRef, useState } from 'react';
import { useNavigate, useSearchParams } from 'react-router-dom';
import {
  BotaoAcao,
  BotaoVoltar,
  Button,
  Campo,
  Card,
  EstadoVazio,
  FeedbackInline,
  Field,
  FormGrid,
  FormRodape,
  FormSection,
  Input,
  PageHeader,
  PainelCriacaoInline,
  Select,
  StatusChip,
  useConfirmar,
  type Tom,
} from '@ui';
import {
  Add24Regular,
  ArrowUpload24Regular,
  QrCode24Regular,
  ClipboardTaskListLtr24Regular,
  Delete24Regular,
  Edit24Regular,
  Eye24Regular,
  Open24Regular,
  Signature24Regular,
} from '@fluentui/react-icons';
import {
  api,
  StatusInspecao,
  statusInspecaoLabel,
  type AlojamentoInspecaoResumo,
  type ItemInspecionavelResumo,
  type Obra,
  type TemaInspecaoResumo,
  type UsuarioOpcao,
} from '../../lib/api';
import { CamposPeriodicidadeInspecao, payloadPeriodicidade, pendenciaPeriodicidade, SeloProximaInspecao } from './PeriodicidadeInspecao';
import { CamposDadosItem, dadosParaEdicao, dadosParaEnvio, dadosVazios, ResumoDadosItem } from './DadosItemTema';
import { ImportarItensTema } from './ImportarItensTema';
import { EditorChecklistTema } from './EditorChecklistTema';
import { useVisualizadorPdf } from '../../components/useVisualizadorPdf';
import { usePodeNaObra, useSouAdministrador } from '../../lib/UsuarioLogadoContext';
import { useSucessoToast } from '../../hooks/useSucessoToast';
import { useFiltroObra } from '../../lib/ObraAtivaContext';

const tomStatus: Record<ItemInspecionavelResumo['statusUltimaInspecao'], Tom> = {
  inspecionado: 'ok',
  nunca: 'atencao',
};

function rotuloStatus(status: ItemInspecionavelResumo['statusUltimaInspecao'], dias?: number | null) {
  if (status === 'nunca') return 'Nunca inspecionado';
  if (!dias) return 'Inspecionado hoje';
  return `Inspecionado · há ${dias} ${dias === 1 ? 'dia' : 'dias'}`;
}

function formatarData(data: string) {
  return new Date(data).toLocaleDateString('pt-BR');
}

function nomePdf(tema: TemaInspecaoResumo, item: ItemInspecionavelResumo, inspecao: AlojamentoInspecaoResumo) {
  const nome = `${tema.nome}-${item.identificacao}`.replace(/[^\w-]+/g, '-');
  return `inspecao-${nome}-${formatarData(inspecao.data).replaceAll('/', '-')}.pdf`;
}

// Dentro de um tema (ex.: Andaime): todos os itens cadastrados, de todas as obras, cada um com o seu
// histórico de inspeções. Mesmo desenho dos Veículos — "Nova/Continuar inspeção" abre a inspeção atômica
// do item, com o checklist do tema (Conforme / Não Conforme, foto na não conformidade).
export function TemaInspecaoView({
  tema,
  aoVoltar,
  aoAlterado,
}: {
  tema: TemaInspecaoResumo;
  aoVoltar: () => void;
  aoAlterado: () => void;
}) {
  const navigate = useNavigate();
  const souAdministrador = useSouAdministrador();
  const { confirmar, dialogElement } = useConfirmar();
  const sucessoToast = useSucessoToast();
  const { visualizar, dialogoVisualizador } = useVisualizadorPdf();
  const [obras, setObras] = useState<Obra[]>([]);
  const [usuarios, setUsuarios] = useState<UsuarioOpcao[]>([]);
  const [editandoId, setEditandoId] = useState<string | null>(null);
  const [itens, setItens] = useState<ItemInspecionavelResumo[]>([]);
  // Ligado à obra ativa do cabeçalho: vale para o sistema todo (28/10/2026).
  const [obraFiltro, setObraFiltro] = useFiltroObra();
  const [erro, setErro] = useState<string | null>(null);
  const [erroPainel, setErroPainel] = useState<string | null>(null);
  const [carregando, setCarregando] = useState(true);
  const [painelAberto, setPainelAberto] = useState(false);
  const [editandoChecklist, setEditandoChecklist] = useState(false);
  const [importando, setImportando] = useState(false);
  const [setorFiltro, setSetorFiltro] = useState('');
  // Veio do QR Code da etiqueta: mostra só o item lido.
  const [params, setParams] = useSearchParams();
  const itemLido = params.get('item');
  const extintor = !!tema.controlaExtintor;
  const podeEditarChecklist = usePodeNaObra()('checklist:gerenciar');
  const [formulario, setFormulario] = useState({ obraId: '', identificacao: '', descricao: '', periodicidadeDias: '', responsavelInspecaoId: '', dados: dadosVazios });
  const [salvando, setSalvando] = useState(false);

  async function carregar() {
    try {
      setErro(null);
      const [obs, lista, listaUsuarios] = await Promise.all([
        api.obras.listar(),
        api.temasInspecao.listarItens(tema.id),
        api.usuarios.opcoes().catch(() => [] as UsuarioOpcao[]),
      ]);
      setObras(obs);
      setUsuarios(listaUsuarios);
      setItens(lista);
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Falha ao carregar os itens do tema.');
    } finally {
      setCarregando(false);
    }
  }

  useEffect(() => {
    void carregar();
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [tema.id]);

  const daObra = useMemo(() => (obraFiltro ? itens.filter((i) => i.obraId === obraFiltro) : itens), [itens, obraFiltro]);
  const setoresDe = (lista: ItemInspecionavelResumo[]) =>
    [...new Set(lista.map((i) => i.dados?.setor).filter((s): s is string => !!s))].sort((a, b) => a.localeCompare(b, 'pt-BR'));
  const setores = useMemo(() => setoresDe(daObra), [daObra]);
  const setorAtivo = setores.includes(setorFiltro) ? setorFiltro : '';
  const visiveis = useMemo(
    () => (itemLido && itens.some((i) => i.id === itemLido)
      ? itens.filter((i) => i.id === itemLido)
      : setorAtivo ? daObra.filter((i) => i.dados?.setor === setorAtivo) : daObra),
    [itens, daObra, setorAtivo, itemLido],
  );
  const lendoEtiqueta = !!itemLido && visiveis.length === 1 && visiveis[0].id === itemLido;
  // Um bloco por setor; sem setor cadastrado, a lista continua como era.
  const grupos = useMemo(() => {
    const nomes = setoresDe(visiveis);
    if (nomes.length === 0) return [{ nome: '', itens: visiveis }];
    return [...nomes, ''].map((nome) => ({ nome: nome || 'Sem setor', itens: visiveis.filter((i) => (i.dados?.setor ?? '') === nome) }))
      .filter((g) => g.itens.length > 0);
  }, [visiveis]);

  // No celular o cabeçalho do módulo é longo: a leitura do QR já desce até o item.
  const avisoEtiqueta = useRef<HTMLDivElement>(null);
  useEffect(() => {
    if (lendoEtiqueta) avisoEtiqueta.current?.scrollIntoView({ block: 'start' });
  }, [lendoEtiqueta]);

  function sairDaEtiqueta() {
    setParams((atual) => {
      const novo = new URLSearchParams(atual);
      novo.delete('item');
      return novo;
    }, { replace: true });
  }

  function verEtiquetas(item?: ItemInspecionavelResumo) {
    void visualizar({
      titulo: item ? `Etiqueta — ${item.identificacao}` : `Etiquetas — ${tema.nome}${setorAtivo ? ` — ${setorAtivo}` : ''}`,
      nomeArquivo: `etiquetas-${(item?.identificacao ?? tema.nome).replace(/[^\w-]+/g, '-')}.pdf`,
      obter: () => api.temasInspecao.baixarEtiquetas(tema.id, item ? { itemId: item.id } : { obraId: obraFiltro, setor: setorAtivo }),
    });
  }

  function abrirCadastro() {
    // O item novo herda a periodicidade padrão do tema (editável).
    setEditandoId(null);
    setFormulario({
      obraId: obraFiltro, identificacao: '', descricao: '',
      periodicidadeDias: tema.periodicidadeDiasPadrao ? String(tema.periodicidadeDiasPadrao) : '', responsavelInspecaoId: '',
      dados: { ...dadosVazios, setor: setorAtivo },
    });
    setErroPainel(null);
    setPainelAberto(true);
  }

  function abrirEdicao(item: ItemInspecionavelResumo) {
    setEditandoId(item.id);
    setFormulario({
      obraId: item.obraId, identificacao: item.identificacao, descricao: item.descricao ?? '',
      periodicidadeDias: item.periodicidadeInspecaoDias ? String(item.periodicidadeInspecaoDias) : '',
      responsavelInspecaoId: item.responsavelInspecaoUsuarioId ?? '',
      dados: dadosParaEdicao(item.dados),
    });
    setErroPainel(null);
    setPainelAberto(true);
  }

  async function salvarItem() {
    if (!formulario.obraId) return setErroPainel('Selecione a obra do item.');
    if (!formulario.identificacao.trim()) return setErroPainel(`Informe como o item é identificado (ex.: ${tema.nome} A-03).`);
    const periodicidade = { dias: formulario.periodicidadeDias, responsavelId: formulario.responsavelInspecaoId };
    const pendencia = pendenciaPeriodicidade(periodicidade);
    if (pendencia) return setErroPainel(pendencia);
    try {
      setSalvando(true);
      setErroPainel(null);
      if (editandoId) {
        await api.temasInspecao.atualizarItem(editandoId, { descricao: formulario.descricao.trim() || null, ...payloadPeriodicidade(periodicidade), dados: dadosParaEnvio(formulario.dados) });
      } else {
        await api.temasInspecao.criarItem(tema.id, {
          obraId: formulario.obraId,
          identificacao: formulario.identificacao.trim(),
          descricao: formulario.descricao.trim() || null,
          ...payloadPeriodicidade(periodicidade),
          dados: dadosParaEnvio(formulario.dados),
        });
      }
      sucessoToast(editandoId ? 'Item atualizado.' : 'Item cadastrado.');
      setPainelAberto(false);
      await carregar();
      aoAlterado();
    } catch (e) {
      setErroPainel(e instanceof Error ? e.message : 'Não foi possível cadastrar o item.');
    } finally {
      setSalvando(false);
    }
  }

  async function excluirItem(item: ItemInspecionavelResumo) {
    if (!(await confirmar(`Excluir "${item.identificacao}"? O histórico de inspeções é preservado.`))) return;
    try {
      setErro(null);
      await api.temasInspecao.excluirItem(item.id);
      await carregar();
      aoAlterado();
      sucessoToast('Item excluído com sucesso.');
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Não foi possível excluir o item.');
    }
  }

  // Clique em "Nova/Continuar inspeção" obtém (ou cria, se não houver uma em andamento) a inspeção atômica
  // do item e abre o detalhe — mesmo fluxo de VeiculosTab.abrirInspecao.
  async function abrirInspecao(itemId: string) {
    try {
      const resultado = await api.temasInspecao.obterOuCriarInspecaoAtual(itemId);
      navigate(`/prevencao/inspecoes/${resultado.inspecaoId}`, {
        state: resultado.foiCriadaAgora
          ? undefined
          : { avisoRetomada: `Inspeção em andamento, criada em ${new Date(resultado.criadaEm).toLocaleString('pt-BR')}.` },
      });
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Não foi possível abrir a inspeção deste item.');
    }
  }

  function visualizarPdfInspecao(item: ItemInspecionavelResumo, inspecao: AlojamentoInspecaoResumo) {
    void visualizar({
      titulo: `${tema.nome} — ${item.identificacao} — ${formatarData(inspecao.data)}`,
      nomeArquivo: nomePdf(tema, item, inspecao),
      obter: () => api.inspecoes.baixarPdf(inspecao.id),
    });
  }

  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: 16 }}>
      {dialogElement}
      {dialogoVisualizador}
      <PageHeader
        titulo={tema.nome}
        subtitulo={`${tema.totalItens} ${tema.totalItens === 1 ? 'item cadastrado' : 'itens cadastrados'} · checklist com ${tema.totalItensChecklist} ${tema.totalItensChecklist === 1 ? 'item' : 'itens'}${tema.modeloInterCement ? ' · modelo InterCement' : ''}`}
        filtros={<BotaoVoltar rotulo="Voltar aos cards de inspeção" onClick={aoVoltar} />}
        acoes={
          <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
            {podeEditarChecklist && tema.checklistModeloId && (
              <Button icon={<Edit24Regular />} onClick={() => setEditandoChecklist((v) => !v)} aria-expanded={editandoChecklist}>
                {editandoChecklist ? 'Fechar checklist' : 'Editar checklist'}
              </Button>
            )}
            <Button icon={<ArrowUpload24Regular />} onClick={() => setImportando((v) => !v)} aria-expanded={importando}>
              {importando ? 'Fechar planilha' : 'Cadastrar por planilha'}
            </Button>
            {daObra.length > 0 && <Button icon={<QrCode24Regular />} onClick={() => verEtiquetas()}>Etiquetas com QR</Button>}
            <Button appearance="primary" icon={<Add24Regular />} onClick={painelAberto ? () => setPainelAberto(false) : abrirCadastro}>
              {painelAberto ? 'Fechar' : `Cadastrar ${tema.nome.toLowerCase()}`}
            </Button>
          </div>
        }
      />

      {tema.aguardandoAprovacao && (
        <FeedbackInline tom="atencao">
          Checklist aguardando aprovação: a InterCement cita este formulário, mas ainda não o enviou. Monte os itens e aprove para liberar as inspeções.
        </FeedbackInline>
      )}

      {editandoChecklist && tema.checklistModeloId && (
        <EditorChecklistTema
          key={tema.checklistModeloId}
          checklistId={tema.checklistModeloId}
          aoAlterado={aoAlterado}
          aoFechar={() => setEditandoChecklist(false)}
        />
      )}

      {erro && <FeedbackInline tom="erro" aoFechar={() => setErro(null)}>{erro}</FeedbackInline>}

      {importando && (
        <ImportarItensTema
          tema={tema}
          obras={obras}
          obraInicial={obraFiltro}
          usuarios={usuarios}
          aoConcluir={() => { void carregar(); aoAlterado(); }}
          aoFechar={() => setImportando(false)}
        />
      )}

      <PainelCriacaoInline aberto={painelAberto} titulo={editandoId ? `Editar ${tema.nome.toLowerCase()}` : `Cadastrar ${tema.nome.toLowerCase()}`}>
        <FormSection titulo="Dados do item" numero={1} primeira>
          {erroPainel && <FeedbackInline tom="erro" aoFechar={() => setErroPainel(null)}>{erroPainel}</FeedbackInline>}
          <FormGrid>
            <Campo span={6}>
              <Field label="Obra" required>
                <Select value={formulario.obraId} disabled={!!editandoId} onChange={(_, d) => setFormulario({ ...formulario, obraId: d.value })}>
                  <option value="">Selecione</option>
                  {obras.map((obra) => (
                    <option key={obra.id} value={obra.id}>{obra.nome}</option>
                  ))}
                </Select>
              </Field>
            </Campo>
            <Campo span={6}>
              <Field label="Identificação" required>
                <Input
                  value={formulario.identificacao}
                  disabled={!!editandoId}
                  maxLength={150}
                  placeholder={`Ex.: ${tema.nome} A-03 — fachada norte`}
                  onChange={(_, d) => setFormulario({ ...formulario, identificacao: d.value })}
                />
              </Field>
            </Campo>
            <Campo span={12}>
              <Field label="Descrição">
                <Input
                  value={formulario.descricao}
                  maxLength={500}
                  onChange={(_, d) => setFormulario({ ...formulario, descricao: d.value })}
                />
              </Field>
            </Campo>
            <CamposDadosItem
              valor={formulario.dados}
              aoMudar={(dados) => setFormulario((f) => ({ ...f, dados }))}
              setores={setoresDe(itens.filter((i) => i.obraId === formulario.obraId))}
              extintor={extintor}
            />
            <CamposPeriodicidadeInspecao
              valor={{ dias: formulario.periodicidadeDias, responsavelId: formulario.responsavelInspecaoId }}
              aoMudar={(v) => setFormulario({ ...formulario, periodicidadeDias: v.dias, responsavelInspecaoId: v.responsavelId })}
              usuarios={usuarios}
            />
          </FormGrid>
          <FormRodape>
            <Button onClick={() => setPainelAberto(false)}>Cancelar</Button>
            <Button appearance="primary" onClick={salvarItem} disabled={salvando}>{editandoId ? 'Salvar alterações' : 'Cadastrar'}</Button>
          </FormRodape>
        </FormSection>
      </PainelCriacaoInline>

      {lendoEtiqueta && (
        <div ref={avisoEtiqueta} style={{ display: 'flex', flexWrap: 'wrap', gap: 12, alignItems: 'center', scrollMarginTop: 80 }}>
          <FeedbackInline tom="info">Item da etiqueta lida.</FeedbackInline>
          <Button onClick={sairDaEtiqueta}>Ver todos os itens</Button>
        </div>
      )}

      {!lendoEtiqueta && <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(220px, 320px))', gap: 12 }}>
        <Field label="Filtrar por obra">
          <Select value={obraFiltro} onChange={(_, d) => setObraFiltro(d.value)} aria-label="Filtrar itens por obra">
            <option value="">Todas as obras</option>
            {obras.map((obra) => (
              <option key={obra.id} value={obra.id}>{obra.nome}</option>
            ))}
          </Select>
        </Field>
        {setores.length > 0 && (
          <Field label="Filtrar por setor">
            <Select value={setorAtivo} onChange={(_, d) => setSetorFiltro(d.value)} aria-label="Filtrar itens por setor">
              <option value="">Todos os setores</option>
              {setores.map((s) => <option key={s} value={s}>{s}</option>)}
            </Select>
          </Field>
        )}
      </div>}

      {!carregando && visiveis.length === 0 && (
        <Card>
          <EstadoVazio
            titulo={`Nenhum item de ${tema.nome.toLowerCase()} cadastrado${obraFiltro ? ' nesta obra' : ''}.`}
            descricao="Use o botão de cadastro para incluir o primeiro e começar as inspeções."
          />
        </Card>
      )}

      {grupos.map((grupo) => (
      <section key={grupo.nome} aria-label={grupo.nome || tema.nome}>
      {grupo.nome && (
        <div style={{ fontWeight: 700, fontSize: 14, margin: '4px 0 10px' }}>
          {grupo.nome} <span style={{ fontWeight: 400 }}>· {grupo.itens.length} {grupo.itens.length === 1 ? 'item' : 'itens'}</span>
        </div>
      )}
      <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fill, minmax(300px, 1fr))', gap: 16 }}>
        {grupo.itens.map((item) => {
          const ultima = item.ultimaInspecaoConcluida;
          // Inspeção já finalizada que espera assinatura: ocupa a vaga do item.
          const aguardando = item.historicoInspecoes.find((i) => i.status === StatusInspecao.AguardandoAssinatura);
          return (
            <Card key={item.id}>
              <div style={{ display: 'flex', flexDirection: 'column', gap: 10 }}>
                <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-start', gap: 8 }}>
                  <div style={{ flex: 1, minWidth: 0 }}>
                    <div style={{ fontWeight: 600, overflowWrap: 'anywhere' }}>{item.identificacao}</div>
                    <ResumoDadosItem dados={item.dados} extintor={extintor} />
                    <div style={{ fontSize: 12 }}>{item.obraNome}</div>
                    {item.descricao && <div style={{ fontSize: 12 }}>{item.descricao}</div>}
                  </div>
                  <div style={{ display: 'flex', gap: 4, flexShrink: 0 }}>
                    <BotaoAcao tom="ver" icon={<QrCode24Regular />} onClick={() => verEtiquetas(item)} aria-label="Etiqueta com QR Code" />
                    <BotaoAcao tom="ver" icon={<Edit24Regular />} onClick={() => abrirEdicao(item)} aria-label="Editar item" />
                    {souAdministrador && (
                      <BotaoAcao tom="excluir" icon={<Delete24Regular />} onClick={() => excluirItem(item)} aria-label="Excluir item" />
                    )}
                  </div>
                </div>

                <div style={{ display: 'flex', gap: 6, flexWrap: 'wrap' }}>
                  <StatusChip tom={tomStatus[item.statusUltimaInspecao]}>
                    {rotuloStatus(item.statusUltimaInspecao, item.diasDesdeUltimaInspecao)}
                  </StatusChip>
                  {item.inspecaoEmAndamento && <StatusChip tom="info">Inspeção em andamento</StatusChip>}
                  {aguardando && <StatusChip tom="atencao">Aguardando assinatura</StatusChip>}
                </div>
                <SeloProximaInspecao
                  proximaEm={item.proximaInspecaoEm}
                  dias={item.periodicidadeInspecaoDias}
                  responsavelNome={item.responsavelInspecaoNome}
                />

                {ultima && (
                  <div style={{ fontSize: 12 }}>
                    Última concluída: {formatarData(ultima.data)} · {ultima.itensNaoConformes} não conformidade(s)
                  </div>
                )}

                {aguardando && (
                  <div style={{ fontSize: 12 }}>
                    Finalizada em {formatarData(aguardando.data)} · {aguardando.itensNaoConformes} não conformidade(s). Falta só a assinatura.
                  </div>
                )}

                <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap', marginTop: 4 }}>
                  {aguardando ? (
                    <Button
                      appearance="primary"
                      icon={<Signature24Regular />}
                      onClick={() => navigate(`/prevencao/inspecoes/${aguardando.id}/assinar`)}
                    >
                      Assinar inspeção
                    </Button>
                  ) : (
                    <Button
                      appearance="primary"
                      icon={<ClipboardTaskListLtr24Regular />}
                      disabled={tema.aguardandoAprovacao && !item.inspecaoEmAndamento}
                      onClick={() => abrirInspecao(item.id)}
                    >
                      {item.inspecaoEmAndamento ? 'Continuar inspeção' : 'Nova inspeção'}
                    </Button>
                  )}
                  {ultima && (
                    <BotaoAcao tom="ver" icon={<Eye24Regular />} onClick={() => visualizarPdfInspecao(item, ultima)} aria-label="Ver e baixar PDF da última inspeção">
                      PDF
                    </BotaoAcao>
                  )}
                </div>

                {item.historicoInspecoes.length > 0 && (
                  <div style={{ borderTop: '1px solid rgba(0, 0, 0, 0.08)', paddingTop: 10, marginTop: 2 }}>
                    <div style={{ fontSize: 12, fontWeight: 700, marginBottom: 8 }}>Histórico de inspeções</div>
                    <div style={{ display: 'flex', flexDirection: 'column', gap: 8 }}>
                      {item.historicoInspecoes.map((inspecao) => {
                        return (
                          <div key={inspecao.id} style={{ display: 'grid', gridTemplateColumns: '1fr auto', alignItems: 'center', gap: 8, fontSize: 12 }}>
                            <div>
                              <div style={{ fontWeight: 600 }}>
                                {formatarData(inspecao.data)} · {statusInspecaoLabel[inspecao.status]}
                              </div>
                              <div>
                                {inspecao.itensRespondidos}/{inspecao.totalItens} itens · {inspecao.itensNaoConformes} não conformidade(s)
                              </div>
                            </div>
                            <div style={{ display: 'flex', gap: 6 }}>
                              <BotaoAcao
                                tom="ver"
                                icon={<Open24Regular />}
                                onClick={() =>
                                  inspecao.status === StatusInspecao.EmAndamento
                                    ? abrirInspecao(item.id)
                                    : navigate(`/prevencao/inspecoes/${inspecao.id}`)
                                }
                                aria-label="Abrir inspeção"
                              />
                              {inspecao.status !== StatusInspecao.EmAndamento && (
                                <BotaoAcao tom="ver" icon={<Eye24Regular />} onClick={() => visualizarPdfInspecao(item, inspecao)} aria-label="Ver e baixar PDF" />
                              )}
                            </div>
                          </div>
                        );
                      })}
                    </div>
                  </div>
                )}
              </div>
            </Card>
          );
        })}
      </div>
      </section>
      ))}
    </div>
  );
}
