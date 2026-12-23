import { useEffect, useState } from 'react';
import { Add24Regular, Delete24Regular, Edit24Regular, Pause24Regular, Play24Regular } from '@fluentui/react-icons';
import { api, MetodoAssinaturaObra, statusObraLabel, StatusObra, type NovaObra, type Obra } from '../lib/api';
import { SeletorFotoCamera } from '../components/SeletorFotoCamera';
import { SlotFotoRemota } from '../components/camera/SlotFotoRemota';
import { useSucessoToast } from '../hooks/useSucessoToast';
import { usePodeNaObra, useSouAdministrador } from '../lib/UsuarioLogadoContext';
import { SeloObraParalisada } from '../components/obras/SeloObraParalisada';
import { ParalisarObraDialog } from '../components/obras/ParalisarObraDialog';
import { RetomarObraDialog } from '../components/obras/RetomarObraDialog';
import { HistoricoParalisacoesObra } from '../components/obras/HistoricoParalisacoesObra';
import { ExigenciasInterCementObra } from '../components/obras/ExigenciasInterCementObra';
import {
  BotaoAcao,
  Button,
  Campo,
  CampoData,
  Card,
  Checkbox,
  DataTable,
  Field,
  FeedbackInline,
  FormGrid,
  FormRodape,
  FormSection,
  Input,
  PageHeader,
  PainelCriacaoInline,
  Select,
  useConfirmar,
  type Coluna,
} from '@ui';

const obraVazia: NovaObra = {
  codigo: '',
  nome: '',
  status: StatusObra.Planejada,
  dataInicio: '',
  dataPrevisaoTermino: '',
  endereco: '',
  cidade: '',
  uf: '',
  cep: '',
  cnpj: '',
  cnae: '',
  grauRisco: null,
  cno: '',
};

// Paralisada não é escolhida no formulário (20/12): usa "Paralisar obra", que registra motivo e período
// e tira a obra dos indicadores. Com a obra paralisada, o formulário só permite encerrá-la.
const statusFormulario = Object.entries(statusObraLabel).filter(([v]) => Number(v) !== StatusObra.Paralisada);

function opcoesStatusEdicao(statusAtual: number): [string, string][] {
  if (statusAtual !== StatusObra.Paralisada) return statusFormulario;
  return Object.entries(statusObraLabel).filter(([v]) =>
    [StatusObra.Paralisada, StatusObra.Concluida, StatusObra.Encerrada].includes(Number(v) as 3 | 4 | 5),
  );
}

function podeParalisar(o: Obra): boolean {
  return !o.paralisacaoAtual && o.status !== StatusObra.Concluida && o.status !== StatusObra.Encerrada;
}

function resumirCnaeGrau(obra: Obra): string {
  const codigoCnae = obra.cnae ? obra.cnae.split(/\s+[—–-]\s+/)[0].trim() : '';
  const partes = [codigoCnae, obra.grauRisco != null ? `GR ${obra.grauRisco}` : ''].filter(Boolean);
  return partes.length > 0 ? partes.join(' · ') : '—';
}

export function ObrasPage() {
  const souAdmin = useSouAdministrador();
  const podeNaObra = usePodeNaObra();
  const [paralisando, setParalisando] = useState<Obra | null>(null);
  const [retomando, setRetomando] = useState<Obra | null>(null);
  const [versaoParalisacoes, setVersaoParalisacoes] = useState(0);
  const [obras, setObras] = useState<Obra[]>([]);
  const [painelAberto, setPainelAberto] = useState(false);
  const [novaObra, setNovaObra] = useState<NovaObra>(obraVazia);
  const [logoNovaObra, setLogoNovaObra] = useState<File | null>(null);
  const [erroLista, setErroLista] = useState(null as string | null);
  const [erroPainel, setErroPainel] = useState(null as string | null);
  const [carregando, setCarregando] = useState(false);
  const [carregandoLista, setCarregandoLista] = useState(true);
  const [obraEditando, setObraEditando] = useState<Obra | null>(null);
  const [erroEdicao, setErroEdicao] = useState(null as string | null);
  const [salvandoEdicao, setSalvandoEdicao] = useState(false);
  const { confirmar, dialogElement } = useConfirmar();
  const sucessoToast = useSucessoToast();

  async function carregar() {
    try {
      setErroLista(null);
      const lista = await api.obras.listar();
      setObras(lista);
      return lista;
    } catch (e) {
      setErroLista(e instanceof Error ? e.message : 'Falha ao carregar obras.');
    } finally {
      setCarregandoLista(false);
    }
  }

  useEffect(() => {
    carregar();
  }, []);

  async function cancelarAgendamento(obra: Obra) {
    if (!(await confirmar('Cancelar a paralisação agendada desta obra?'))) return;
    try {
      await api.obras.retomar(obra.id, { dataRetorno: null, observacao: 'Agendamento cancelado' });
      await aposParalisacao('Paralisação agendada cancelada.');
    } catch (e) {
      setErroEdicao(e instanceof Error ? e.message : 'Falha ao cancelar o agendamento.');
    }
  }

  // Depois de paralisar/retomar: recarrega a lista e atualiza o painel de edição aberto (status e selo).
  async function aposParalisacao(mensagem: string) {
    setParalisando(null);
    setRetomando(null);
    setVersaoParalisacoes((v) => v + 1);
    const lista = await carregar();
    if (lista && obraEditando) {
      const atual = lista.find((o) => o.id === obraEditando.id);
      if (atual)
        setObraEditando({
          ...obraEditando,
          status: atual.status,
          paralisacaoAtual: atual.paralisacaoAtual ?? null,
          periodosParalisacao: atual.periodosParalisacao ?? [],
          exigenciasInterCementDesde: atual.exigenciasInterCementDesde ?? null,
        });
    }
    if (mensagem) sucessoToast(mensagem);
  }

  async function enviarLogo(obraId: string, arquivo: File) {
    try {
      setErroLista(null);
      await api.obras.anexarLogo(obraId, arquivo);
      await carregar();
      sucessoToast('Logo atualizado com sucesso.');
    } catch (e) {
      setErroLista(e instanceof Error ? e.message : 'Falha ao enviar o logo.');
    }
  }

  function fecharPainel() {
    setPainelAberto(false);
    setNovaObra(obraVazia);
    setLogoNovaObra(null);
    setErroPainel(null);
  }

  async function criar() {
    if (!logoNovaObra) {
      setErroPainel('A logomarca da obra é obrigatória para finalizar o cadastro.');
      return;
    }
    try {
      setCarregando(true);
      setErroPainel(null);
      await api.obras.criar(
        {
          ...novaObra,
          dataInicio: novaObra.dataInicio || null,
          dataPrevisaoTermino: novaObra.dataPrevisaoTermino || null,
        },
        logoNovaObra,
      );
      await carregar();
      sucessoToast('Obra criada com sucesso.');
      fecharPainel();
    } catch (e) {
      setErroPainel(e instanceof Error ? e.message : 'Falha ao criar obra.');
    } finally {
      setCarregando(false);
    }
  }

  function abrirEdicao(obra: Obra) {
    setObraEditando(obra);
    setErroEdicao(null);
  }

  function fecharEdicao() {
    setObraEditando(null);
    setErroEdicao(null);
  }

  function alternarMetodo(metodo: number, ligado: boolean) {
    if (!obraEditando) return;
    const metodos = ligado ? obraEditando.metodosAssinatura | metodo : obraEditando.metodosAssinatura & ~metodo;
    setObraEditando({ ...obraEditando, metodosAssinatura: metodos });
  }

  async function salvarEdicao() {
    if (!obraEditando) return;
    try {
      setSalvandoEdicao(true);
      setErroEdicao(null);
      await api.obras.atualizar(obraEditando.id, {
        codigo: obraEditando.codigo,
        nome: obraEditando.nome,
        status: obraEditando.status,
        dataInicio: obraEditando.dataInicio,
        dataPrevisaoTermino: obraEditando.dataPrevisaoTermino,
        dataTerminoReal: obraEditando.dataTerminoReal,
        endereco: obraEditando.endereco,
        cidade: obraEditando.cidade,
        uf: obraEditando.uf,
        cep: obraEditando.cep,
        cnpj: obraEditando.cnpj,
        cnae: obraEditando.cnae,
        grauRisco: obraEditando.grauRisco ?? null,
        cno: obraEditando.cno ?? '',
      });
      await api.obras.atualizarMetodosAssinatura(obraEditando.id, {
        biometria: (obraEditando.metodosAssinatura & MetodoAssinaturaObra.Biometria) !== 0,
        reconhecimentoFacial: (obraEditando.metodosAssinatura & MetodoAssinaturaObra.ReconhecimentoFacial) !== 0,
      });
      await carregar();
      sucessoToast('Obra atualizada com sucesso.');
      fecharEdicao();
    } catch (e) {
      setErroEdicao(e instanceof Error ? e.message : 'Falha ao atualizar obra.');
    } finally {
      setSalvandoEdicao(false);
    }
  }

  async function excluir(id: string) {
    if (!(await confirmar('Excluir esta obra? Essa ação não pode ser desfeita.'))) return;
    try {
      await api.obras.excluir(id);
      await carregar();
      sucessoToast('Obra excluída com sucesso.');
    } catch (e) {
      setErroLista(e instanceof Error ? e.message : 'Falha ao excluir obra.');
    }
  }

  const colunas: Coluna<Obra>[] = [
    { chave: 'codigo', rotulo: 'Código' },
    { chave: 'nome', rotulo: 'Nome' },
    {
      chave: 'status',
      rotulo: 'Status',
      render: (o) =>
        o.paralisacaoAtual ? (
          <SeloObraParalisada paralisacao={o.paralisacaoAtual} />
        ) : (
          statusObraLabel[o.status]
        ),
    },
    { chave: 'cidadeUf', rotulo: 'Cidade/UF', render: (o) => `${o.cidade ?? ''}${o.uf ? `/${o.uf}` : ''}` || '—' },
    { chave: 'cnpj', rotulo: 'CNPJ', render: (o) => o.cnpj || '—' },
    { chave: 'cnaeGrau', rotulo: 'CNAE / Grau', render: resumirCnaeGrau },
    {
      chave: 'logo',
      rotulo: 'Logo',
      render: (o) => (
        <div onClick={(ev) => ev.stopPropagation()}>
          <SlotFotoRemota
            rotulo="Logo da obra"
            id={o.id}
            temFoto={o.temLogo}
            baixarFoto={api.obras.baixarLogo}
            tamanho="compacta"
            permitirCamera={false}
            aoSelecionarArquivo={(arquivo) => enviarLogo(o.id, arquivo)}
            aoErroValidacao={setErroLista}
          />
        </div>
      ),
    },
  ];

  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: 16 }}>
      {dialogElement}
      <PageHeader
        titulo="Obras cadastradas"
        acoes={
          <Button
            appearance="primary"
            icon={<Add24Regular />}
            onClick={() => (painelAberto ? fecharPainel() : setPainelAberto(true))}
            aria-expanded={painelAberto}
            aria-controls="painel-nova-obra"
          >
            {painelAberto ? 'Fechar' : 'Adicionar obra'}
          </Button>
        }
      />

      {erroLista && (
        <FeedbackInline tom="erro" aoFechar={() => setErroLista(null)}>
          {erroLista}
        </FeedbackInline>
      )}

      <div id="painel-nova-obra">
        <PainelCriacaoInline aberto={painelAberto} titulo="Adicionar obra">
          <FormSection titulo="Dados Gerais da Obra" numero={1} primeira>
            {erroPainel && (
              <FeedbackInline tom="erro" aoFechar={() => setErroPainel(null)}>
                {erroPainel}
              </FeedbackInline>
            )}
            <FormGrid>
              <Campo span={2}>
                <Field label="Código">
                  <Input value={novaObra.codigo} onChange={(_, d) => setNovaObra({ ...novaObra, codigo: d.value })} />
                </Field>
              </Campo>
              <Campo span={4}>
                <Field label="Nome">
                  <Input value={novaObra.nome} onChange={(_, d) => setNovaObra({ ...novaObra, nome: d.value })} />
                </Field>
              </Campo>
              <Campo span={2}>
                <Field label="Status">
                  <Select
                    value={novaObra.status}
                    onChange={(_, d) => setNovaObra({ ...novaObra, status: Number(d.value) })}
                  >
                    {statusFormulario.map(([valor, rotulo]) => (
                      <option key={valor} value={valor}>
                        {rotulo}
                      </option>
                    ))}
                  </Select>
                </Field>
              </Campo>
              <Campo span={2}>
                <Field label="Data de início">
                  <CampoData
                    value={novaObra.dataInicio ?? ''}
                    onChange={(_, d) => setNovaObra({ ...novaObra, dataInicio: d.value })}
                  />
                </Field>
              </Campo>
              <Campo span={2}>
                <Field label="Previsão de término">
                  <CampoData
                    value={novaObra.dataPrevisaoTermino ?? ''}
                    onChange={(_, d) => setNovaObra({ ...novaObra, dataPrevisaoTermino: d.value })}
                  />
                </Field>
              </Campo>
            </FormGrid>
          </FormSection>

          <FormSection titulo="Enquadramento, Endereço e Logomarca" numero={2}>
            <FormGrid>
              <Campo span={3}>
                <Field label="CNPJ">
                  <Input
                    value={novaObra.cnpj ?? ''}
                    maxLength={18}
                    onChange={(_, d) => setNovaObra({ ...novaObra, cnpj: d.value })}
                  />
                </Field>
              </Campo>
              <Campo span={6}>
                <Field label="CNAE (número e descrição)">
                  <Input
                    value={novaObra.cnae ?? ''}
                    maxLength={200}
                    placeholder="Ex.: 4211-1/01 — Construção de rodovias"
                    onChange={(_, d) => setNovaObra({ ...novaObra, cnae: d.value })}
                  />
                </Field>
              </Campo>
              <Campo span={3}>
                <Field label="CNO (Receita Federal)">
                  <Input
                    value={novaObra.cno ?? ''}
                    maxLength={20}
                    placeholder="00.000.00000/00"
                    onChange={(_, d) => setNovaObra({ ...novaObra, cno: d.value })}
                  />
                </Field>
              </Campo>
              <Campo span={3}>
                <Field label="Grau de risco (NR-04)">
                  <Select
                    value={novaObra.grauRisco != null ? String(novaObra.grauRisco) : ''}
                    onChange={(_, d) => setNovaObra({ ...novaObra, grauRisco: d.value ? Number(d.value) : null })}
                  >
                    <option value="">Selecione…</option>
                    {[1, 2, 3, 4].map((n) => (
                      <option key={n} value={n}>
                        {n}
                      </option>
                    ))}
                  </Select>
                </Field>
              </Campo>
              <Campo span={5}>
                <Field label="Endereço">
                  <Input
                    value={novaObra.endereco ?? ''}
                    onChange={(_, d) => setNovaObra({ ...novaObra, endereco: d.value })}
                  />
                </Field>
              </Campo>
              <Campo span={3}>
                <Field label="Cidade">
                  <Input value={novaObra.cidade ?? ''} onChange={(_, d) => setNovaObra({ ...novaObra, cidade: d.value })} />
                </Field>
              </Campo>
              <Campo span={2}>
                <Field label="UF">
                  <Input
                    value={novaObra.uf ?? ''}
                    maxLength={2}
                    onChange={(_, d) => setNovaObra({ ...novaObra, uf: d.value.toUpperCase() })}
                  />
                </Field>
              </Campo>
              <Campo span={2}>
                <Field label="CEP">
                  <Input
                    value={novaObra.cep ?? ''}
                    maxLength={10}
                    onChange={(_, d) => setNovaObra({ ...novaObra, cep: d.value })}
                  />
                </Field>
              </Campo>
              <Campo span={12}>
                <Field label="Logomarca da obra" required>
                  <div style={{ display: 'flex', alignItems: 'center', gap: 8 }}>
                    <SeletorFotoCamera
                      rotulo={logoNovaObra ? logoNovaObra.name : 'Tirar foto ou escolher arquivo'}
                      tiposAceitos="image/jpeg,image/png"
                      aoSelecionarArquivo={(arquivo) => setLogoNovaObra(arquivo)}
                      aoErroValidacao={setErroPainel}
                    />
                  </div>
                </Field>
              </Campo>
            </FormGrid>
            <FormRodape info="Estes dados e a logomarca alimentam automaticamente a documentação da obra (PGR, Ordem de Serviço, Escopo do PCMSO, CIPA, APR, PT, DDS, Ficha de EPI e Relatório de Fiscalização).">
              <Button appearance="secondary" onClick={fecharPainel}>
                Cancelar
              </Button>
              <Button appearance="primary" icon={<Add24Regular />} onClick={criar} disabled={carregando || !logoNovaObra}>
                Adicionar obra
              </Button>
            </FormRodape>
          </FormSection>
        </PainelCriacaoInline>
      </div>

      <div id="painel-editar-obra">
        <PainelCriacaoInline aberto={obraEditando !== null} titulo="Editar obra">
          {obraEditando && (
            <>
              <>
              {obraEditando.paralisacaoAtual && (
                <SeloObraParalisada
                  variante="banner"
                  paralisacao={obraEditando.paralisacaoAtual}
                  acoes={
                    obraEditando.paralisacaoAtual.situacao === 'EmCurso' &&
                    podeNaObra('organizacional:editar', obraEditando.id) ? (
                      <Button appearance="primary" icon={<Play24Regular />} onClick={() => setRetomando(obraEditando)}>
                        Retomar obra
                      </Button>
                    ) : obraEditando.paralisacaoAtual.situacao === 'Agendada' &&
                      podeNaObra('organizacional:editar', obraEditando.id) ? (
                      <Button appearance="secondary" onClick={() => cancelarAgendamento(obraEditando)}>
                        Cancelar agendamento
                      </Button>
                    ) : undefined
                  }
                />
              )}
              <FormSection titulo="Dados Gerais da Obra" numero={1} primeira>
                {erroEdicao && (
                  <FeedbackInline tom="erro" aoFechar={() => setErroEdicao(null)}>
                    {erroEdicao}
                  </FeedbackInline>
                )}
                <FormGrid>
                  <Campo span={2}>
                    <Field label="Código">
                      <Input
                        value={obraEditando.codigo}
                        onChange={(_, d) => setObraEditando({ ...obraEditando, codigo: d.value })}
                      />
                    </Field>
                  </Campo>
                  <Campo span={4}>
                    <Field label="Nome">
                      <Input
                        value={obraEditando.nome}
                        onChange={(_, d) => setObraEditando({ ...obraEditando, nome: d.value })}
                      />
                    </Field>
                  </Campo>
                  <Campo span={2}>
                    <Field label="Status">
                      <Select
                        value={obraEditando.status}
                        onChange={(_, d) => setObraEditando({ ...obraEditando, status: Number(d.value) })}
                      >
                        {opcoesStatusEdicao(obraEditando.status).map(([valor, rotulo]) => (
                          <option key={valor} value={valor} disabled={Number(valor) === StatusObra.Paralisada}>
                            {rotulo}
                          </option>
                        ))}
                      </Select>
                    </Field>
                  </Campo>
                  <Campo span={2}>
                    <Field label="Data de início">
                      <CampoData
                        value={obraEditando.dataInicio ?? ''}
                        onChange={(_, d) => setObraEditando({ ...obraEditando, dataInicio: d.value })}
                      />
                    </Field>
                  </Campo>
                  <Campo span={2}>
                    <Field label="Previsão de término">
                      <CampoData
                        value={obraEditando.dataPrevisaoTermino ?? ''}
                        onChange={(_, d) => setObraEditando({ ...obraEditando, dataPrevisaoTermino: d.value })}
                      />
                    </Field>
                  </Campo>
                </FormGrid>
              </FormSection>

              <FormSection titulo="Enquadramento e Endereço" numero={2}>
                <FormGrid>
                  <Campo span={3}>
                    <Field label="CNPJ">
                      <Input
                        value={obraEditando.cnpj ?? ''}
                        maxLength={18}
                        onChange={(_, d) => setObraEditando({ ...obraEditando, cnpj: d.value })}
                      />
                    </Field>
                  </Campo>
                  <Campo span={6}>
                    <Field label="CNAE (número e descrição)">
                      <Input
                        value={obraEditando.cnae ?? ''}
                        maxLength={200}
                        placeholder="Ex.: 4211-1/01 — Construção de rodovias"
                        onChange={(_, d) => setObraEditando({ ...obraEditando, cnae: d.value })}
                      />
                    </Field>
                  </Campo>
                  <Campo span={3}>
                    <Field label="CNO (Receita Federal)">
                      <Input
                        value={obraEditando.cno ?? ''}
                        maxLength={20}
                        placeholder="00.000.00000/00"
                        onChange={(_, d) => setObraEditando({ ...obraEditando, cno: d.value })}
                      />
                    </Field>
                  </Campo>
                  <Campo span={3}>
                    <Field label="Grau de risco (NR-04)">
                      <Select
                        value={obraEditando.grauRisco != null ? String(obraEditando.grauRisco) : ''}
                        onChange={(_, d) =>
                          setObraEditando({ ...obraEditando, grauRisco: d.value ? Number(d.value) : null })
                        }
                      >
                        <option value="">Selecione…</option>
                        {[1, 2, 3, 4].map((n) => (
                          <option key={n} value={n}>
                            {n}
                          </option>
                        ))}
                      </Select>
                    </Field>
                  </Campo>
                  <Campo span={5}>
                    <Field label="Endereço">
                      <Input
                        value={obraEditando.endereco ?? ''}
                        onChange={(_, d) => setObraEditando({ ...obraEditando, endereco: d.value })}
                      />
                    </Field>
                  </Campo>
                  <Campo span={3}>
                    <Field label="Cidade">
                      <Input
                        value={obraEditando.cidade ?? ''}
                        onChange={(_, d) => setObraEditando({ ...obraEditando, cidade: d.value })}
                      />
                    </Field>
                  </Campo>
                  <Campo span={2}>
                    <Field label="UF">
                      <Input
                        value={obraEditando.uf ?? ''}
                        maxLength={2}
                        onChange={(_, d) => setObraEditando({ ...obraEditando, uf: d.value.toUpperCase() })}
                      />
                    </Field>
                  </Campo>
                  <Campo span={2}>
                    <Field label="CEP">
                      <Input
                        value={obraEditando.cep ?? ''}
                        maxLength={10}
                        onChange={(_, d) => setObraEditando({ ...obraEditando, cep: d.value })}
                      />
                    </Field>
                  </Campo>
                </FormGrid>
              </FormSection>

              <FormSection titulo="Assinatura eletrônica" numero={3}>
                <div style={{ display: 'flex', flexDirection: 'column', gap: 8 }}>
                  <Checkbox
                    label="Impressão digital (leitor Futronic)"
                    checked={(obraEditando.metodosAssinatura & MetodoAssinaturaObra.Biometria) !== 0}
                    onChange={(_, d) => alternarMetodo(MetodoAssinaturaObra.Biometria, !!d.checked)}
                  />
                  <Checkbox
                    label="Reconhecimento facial"
                    checked={(obraEditando.metodosAssinatura & MetodoAssinaturaObra.ReconhecimentoFacial) !== 0}
                    onChange={(_, d) => alternarMetodo(MetodoAssinaturaObra.ReconhecimentoFacial, !!d.checked)}
                  />
                </div>
              </FormSection>

              <FormSection titulo="Paralisações" numero={4}>
                {podeParalisar(obraEditando) && podeNaObra('organizacional:editar', obraEditando.id) && (
                  <div style={{ marginBottom: 12 }}>
                    <Button icon={<Pause24Regular />} onClick={() => setParalisando(obraEditando)}>
                      Paralisar obra
                    </Button>
                  </div>
                )}
                <HistoricoParalisacoesObra
                  obra={obraEditando}
                  podeEditar={podeNaObra('organizacional:editar', obraEditando.id)}
                  souAdmin={souAdmin}
                  versao={versaoParalisacoes}
                  aoAlterar={() => void aposParalisacao('')}
                />
              </FormSection>

              <FormSection titulo="Exigências do cliente" numero={5}>
                <ExigenciasInterCementObra
                  obra={obraEditando}
                  podeEditar={podeNaObra('organizacional:editar', obraEditando.id)}
                  aoAlterar={() => aposParalisacao('')}
                />
                <FormRodape>
                  <Button appearance="secondary" onClick={fecharEdicao}>
                    Cancelar
                  </Button>
                  <Button appearance="primary" onClick={salvarEdicao} disabled={salvandoEdicao}>
                    Salvar
                  </Button>
                </FormRodape>
              </FormSection>
              </>
            </>
          )}
        </PainelCriacaoInline>
      </div>

      <Card>
        <DataTable
          aria-label="Obras cadastradas"
          colunas={colunas}
          linhas={obras}
          chaveLinha={(o) => o.id}
          carregando={carregandoLista}
          vazio={{
            titulo: 'Nenhuma obra cadastrada ainda.',
            acao: { rotulo: 'Adicionar obra', aoClicar: () => setPainelAberto(true) },
          }}
          acoesLinha={(o) => (
            <>
              {podeNaObra('organizacional:editar', o.id) && o.paralisacaoAtual?.situacao === 'EmCurso' && (
                <BotaoAcao
                  tom="atencao"
                  icon={<Play24Regular />}
                  title="Retomar obra"
                  onClick={(evento) => {
                    evento.stopPropagation();
                    setRetomando(o);
                  }}
                  aria-label="Retomar obra"
                />
              )}
              {podeNaObra('organizacional:editar', o.id) && podeParalisar(o) && (
                <BotaoAcao
                  tom="atencao"
                  icon={<Pause24Regular />}
                  title="Paralisar obra"
                  onClick={(evento) => {
                    evento.stopPropagation();
                    setParalisando(o);
                  }}
                  aria-label="Paralisar obra"
                />
              )}
              <BotaoAcao
                tom="ver"
                icon={<Edit24Regular />}
                onClick={(evento) => {
                  evento.stopPropagation();
                  abrirEdicao(o);
                }}
                aria-label="Editar"
              />
              {souAdmin && (
                <BotaoAcao
                  tom="excluir"
                  icon={<Delete24Regular />}
                  onClick={(evento) => {
                    evento.stopPropagation();
                    excluir(o.id);
                  }}
                  aria-label="Excluir"
                />
              )}
            </>
          )}
        />
      </Card>

      {paralisando && (
        <ParalisarObraDialog
          obra={paralisando}
          aberto
          aoFechar={() => setParalisando(null)}
          aoConcluir={(p) =>
            void aposParalisacao(
              p?.situacao === 'Agendada' ? 'Paralisação agendada.' : 'Obra paralisada. Ela saiu dos indicadores a partir do início.',
            )
          }
        />
      )}
      {retomando?.paralisacaoAtual && (
        <RetomarObraDialog
          obra={retomando}
          paralisacao={retomando.paralisacaoAtual}
          aberto
          aoFechar={() => setRetomando(null)}
          aoConcluir={() => void aposParalisacao('Obra retomada. Ela volta a contar nos indicadores.')}
        />
      )}
    </div>
  );
}
