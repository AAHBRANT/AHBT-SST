import { useEffect, useState } from 'react';
import {
  BotaoAcao, Button, Campo, CampoData, Card, DataTable, FeedbackInline, Field, FormGrid, FormRodape, FormSection, Input, PainelCriacaoInline,
  Select, StatusChip, Textarea, useConfirmar, type Coluna,
} from '@ui';
import { ArrowDownload24Regular, Delete24Regular, DocumentError24Regular, ShieldCheckmark24Regular } from '@fluentui/react-icons';
import { salvarBlob } from '../../components/useVisualizadorPdf';
import { useSucessoToast } from '../../hooks/useSucessoToast';
import { usePodeNaObra, useSouAdministrador } from '../../lib/UsuarioLogadoContext';
import { dataBr, diasAte, exigenciasCliente, nivelDesvioLabel, Origem, resultadoDesvioLabel, type DesvioExigencia, type InfracaoCliente } from '../../lib/exigenciasCliente';
import { CampoArquivo } from '../../components/CampoArquivo';
import { ErroInline, useListaExigencia } from './comum';

const novo = (origem: number) => ({
  id: null as string | null, origem, codigo: '', nivelComite: '', dataConstatacao: '', local: '', descricao: '', medidaImediata: '',
  dataNotificacao: '', dataDefesa: '', defesa: '', resultado: 1, dataComunicacao: '', comunicadoA: '', evidenciaNome: '', evidencia: null as File | null,
});
type Form = ReturnType<typeof novo>;

function SituacaoDesvio({ d }: { d: DesvioExigencia }) {
  if (d.origem === Origem.Autodeclaracao)
    return d.isento ? <StatusChip tom="ok">Requisitos da isenção atendidos</StatusChip> : d.codigo === 'GV-12' ? <StatusChip tom="alerta">Sem isenção</StatusChip> : <StatusChip tom="atencao">Falta comprovar</StatusChip>;
  if (d.resultado === 3) return <StatusChip tom="ok">Cancelada</StatusChip>;
  if (d.resultado === 2) return <StatusChip tom="alerta">Mantida</StatusChip>;
  if (d.dataDefesa) return <StatusChip tom="info">Defesa enviada</StatusChip>;
  const vencida = !!d.prazoDefesa && diasAte(d.prazoDefesa) < 0;
  return <StatusChip tom={vencida ? 'alerta' : 'atencao'}>{vencida ? 'Defesa vencida em' : 'Defesa até'} {dataBr(d.prazoDefesa)}</StatusChip>;
}

export function DesviosExigenciaTab({ obraId }: { obraId: string }) {
  const { itens, carregando, erro, setErro, recarregar } = useListaExigencia(obraId, exigenciasCliente.desvios);
  const [infracoes, setInfracoes] = useState<InfracaoCliente[]>([]);
  const [form, setForm] = useState<Form | null>(null);
  const [salvando, setSalvando] = useState(false);
  const [erroPainel, setErroPainel] = useState<string | null>(null);
  const podeNaObra = usePodeNaObra();
  const souAdmin = useSouAdministrador();
  const sucesso = useSucessoToast();
  const { confirmar, dialogElement } = useConfirmar();
  const mudar = (v: Partial<Form>) => setForm((f) => f && { ...f, ...v });

  useEffect(() => {
    exigenciasCliente.infracoes().then(setInfracoes).catch((e) => setErro(e instanceof Error ? e.message : 'Falha ao carregar os códigos.'));
  }, [setErro]);

  function abrir(d: DesvioExigencia) {
    setErroPainel(null);
    setForm({
      ...novo(d.origem), id: d.id, codigo: d.codigo, nivelComite: d.codigo === 'NT-01' ? String(d.nivel) : '', dataConstatacao: d.dataConstatacao.slice(0, 10),
      local: d.local ?? '', descricao: d.descricao, medidaImediata: d.medidaImediata ?? '', dataNotificacao: d.dataNotificacao?.slice(0, 10) ?? '',
      dataDefesa: d.dataDefesa?.slice(0, 10) ?? '', defesa: d.defesa ?? '', resultado: d.resultado, dataComunicacao: d.dataComunicacao?.slice(0, 10) ?? '',
      comunicadoA: d.comunicadoA ?? '', evidenciaNome: d.evidenciaNome ?? '',
    });
  }

  async function salvar() {
    if (!form) return;
    if (!form.dataConstatacao) { setErroPainel('Informe a data da constatação.'); return; }
    try {
      setSalvando(true);
      setErroPainel(null);
      const { id, evidenciaNome: _nome, ...campos } = form;
      await exigenciasCliente.salvarDesvio(obraId, id, campos);
      await recarregar();
      setForm(null);
      sucesso('Desvio salvo.');
    } catch (e) {
      setErroPainel(e instanceof Error ? e.message : 'Falha ao salvar o desvio.');
    } finally {
      setSalvando(false);
    }
  }

  async function executar(acao: () => Promise<unknown>) {
    try { await acao(); } catch (e) { setErro(e instanceof Error ? e.message : 'Falha na operação.'); }
  }

  const auto = form?.origem === Origem.Autodeclaracao;
  const colunas: Coluna<DesvioExigencia>[] = [
    { chave: 'dataConstatacao', rotulo: 'Data', render: (d) => dataBr(d.dataConstatacao) },
    { chave: 'origem', rotulo: 'Origem', render: (d) => (d.origem === Origem.Autodeclaracao ? 'Autodeclarado' : 'Notificado') },
    { chave: 'codigo', rotulo: 'Infração', render: (d) => <div style={{ minWidth: 200 }}><strong>{d.codigo}</strong> · {d.infracao}</div> },
    { chave: 'nivel', rotulo: 'Nível', render: (d) => nivelDesvioLabel[d.nivel] },
    { chave: 'situacao', rotulo: 'Situação', render: (d) => <SituacaoDesvio d={d} /> },
    {
      chave: 'consequencia', rotulo: 'Penalidade prevista',
      render: (d) => <div style={{ minWidth: 220 }}>{d.origem === Origem.Autodeclaracao
        ? (d.isento ? '—' : d.codigo === 'GV-12' ? 'Ocultação de acidente não tem isenção (item 4.5)' : `Falta: ${d.pendenciasIsencao.join(', ')}`)
        : d.consequencia ? `${d.salariosMinimos} salário(s) mínimo(s)${d.reincidencia ? ` · ${d.reincidencia}ª reincidência` : ''} · ${d.consequencia}${d.riscoBloqueioCadastral ? ' · Risco de bloqueio no cadastro de fornecedores' : ''}` : '—'}</div>,
    },
  ];

  return (
    <>
      {dialogElement}
      <ErroInline erro={erro} aoFechar={() => setErro(null)} />
      {podeNaObra('nc:criar', obraId) && !form && (
        <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
          <Button appearance="primary" icon={<ShieldCheckmark24Regular />} onClick={() => { setErroPainel(null); setForm(novo(Origem.Autodeclaracao)); }}>Autodeclarar desvio</Button>
          <Button icon={<DocumentError24Regular />} onClick={() => { setErroPainel(null); setForm(novo(Origem.Notificacao)); }}>Registrar notificação recebida</Button>
        </div>
      )}
      <PainelCriacaoInline aberto={form !== null} titulo={auto ? 'Autodeclaração de desvio' : 'Notificação da InterCement'}>
        {form && (
          <FormSection titulo="Dados do desvio" numero={1} primeira>
            <ErroInline erro={erroPainel} aoFechar={() => setErroPainel(null)} />
            {auto && (
              <FeedbackInline tom="info">
                A isenção vale quando o desvio foi identificado por nós antes da InterCement, corrigido na hora e comunicado com evidências. O G-SST registra, mas não envia a comunicação ao cliente.
              </FeedbackInline>
            )}
            <FormGrid>
              <Campo span={8}>
                <Field label="Infração" required hint={infracoes.find((i) => i.codigo === form.codigo)?.textoCompleto}>
                  <Select value={form.codigo} onChange={(_, d) => mudar({ codigo: d.value })}>
                    <option value="">Selecione</option>
                    {infracoes.map((i) => <option key={i.codigo} value={i.codigo}>{`${i.codigo} · ${i.descricao}`}</option>)}
                  </Select>
                </Field>
              </Campo>
              {form.codigo === 'NT-01' && (
                <Campo span={4}>
                  <Field label="Nível do Comitê" required>
                    <Select value={form.nivelComite} onChange={(_, d) => mudar({ nivelComite: d.value })}>
                      <option value="">Selecione</option>
                      {Object.entries(nivelDesvioLabel).map(([v, r]) => <option key={v} value={v}>{r}</option>)}
                    </Select>
                  </Field>
                </Campo>
              )}
              <Campo span={4}><Field label="Data da constatação" required><CampoData value={form.dataConstatacao} naoFutura onChange={(_, d) => mudar({ dataConstatacao: d.value })} /></Field></Campo>
              <Campo span={8}><Field label="Local / frente"><Input value={form.local} maxLength={200} onChange={(_, d) => mudar({ local: d.value })} /></Field></Campo>
              <Campo span={12}><Field label="Descrição" required><Textarea value={form.descricao} maxLength={2000} onChange={(_, d) => mudar({ descricao: d.value })} /></Field></Campo>
              <Campo span={12}><Field label="Medida adotada na hora"><Textarea value={form.medidaImediata} maxLength={1000} onChange={(_, d) => mudar({ medidaImediata: d.value })} /></Field></Campo>
              {auto ? (
                <>
                  <Campo span={4}><Field label="Comunicado em"><CampoData value={form.dataComunicacao} naoFutura onChange={(_, d) => mudar({ dataComunicacao: d.value })} /></Field></Campo>
                  <Campo span={8}><Field label="Comunicado a"><Input value={form.comunicadoA} maxLength={200} onChange={(_, d) => mudar({ comunicadoA: d.value })} /></Field></Campo>
                </>
              ) : (
                <>
                  <Campo span={4}><Field label="Notificação recebida em" required hint="Abre 5 dias úteis de defesa. O cálculo não desconta feriados: confira."><CampoData value={form.dataNotificacao} naoFutura onChange={(_, d) => mudar({ dataNotificacao: d.value })} /></Field></Campo>
                  <Campo span={4}><Field label="Defesa enviada em"><CampoData value={form.dataDefesa} naoFutura onChange={(_, d) => mudar({ dataDefesa: d.value })} /></Field></Campo>
                  <Campo span={4}>
                    <Field label="Resultado">
                      <Select value={String(form.resultado)} onChange={(_, d) => mudar({ resultado: Number(d.value) })}>
                        {Object.entries(resultadoDesvioLabel).map(([v, r]) => <option key={v} value={v}>{r}</option>)}
                      </Select>
                    </Field>
                  </Campo>
                  <Campo span={12}><Field label="Texto da defesa"><Textarea value={form.defesa} maxLength={4000} onChange={(_, d) => mudar({ defesa: d.value })} /></Field></Campo>
                </>
              )}
              <Campo span={12}>
                <CampoArquivo rotulo="Evidência" arquivo={form.evidencia} nomeAtual={form.evidenciaNome} aoMudar={(evidencia) => mudar({ evidencia })} />
              </Campo>
            </FormGrid>
            <FormRodape>
              <Button onClick={() => setForm(null)}>Cancelar</Button>
              <Button appearance="primary" disabled={salvando} onClick={salvar}>Salvar</Button>
            </FormRodape>
          </FormSection>
        )}
      </PainelCriacaoInline>
      <Card>
        <DataTable
          aria-label="Desvios de SSMA"
          colunas={colunas}
          linhas={itens}
          chaveLinha={(d) => d.id}
          carregando={carregando}
          aoClicarLinha={podeNaObra('nc:editar', obraId) ? abrir : undefined}
          vazio={{ titulo: 'Nenhum desvio registrado.', descricao: 'Autodeclarar antes da InterCement constatar isenta de multa.' }}
          acoesLinha={(d) => (
            <div style={{ display: 'flex', gap: 6 }}>
              {d.evidenciaNome && (
                <BotaoAcao tom="baixar" icon={<ArrowDownload24Regular />} aria-label="Baixar evidência"
                  onClick={(e) => { e.stopPropagation(); void executar(async () => salvarBlob(await exigenciasCliente.baixarEvidencia(d.id), d.evidenciaNome!)); }} />
              )}
              {souAdmin && (
                <BotaoAcao tom="excluir" icon={<Delete24Regular />} aria-label="Excluir"
                  onClick={(e) => { e.stopPropagation(); void executar(async () => { if (await confirmar(`Excluir o desvio ${d.codigo}?`)) { await exigenciasCliente.excluirDesvio(d.id); await recarregar(); } }); }} />
              )}
            </div>
          )}
        />
      </Card>
    </>
  );
}
