import { useCallback, useEffect, useState, type ReactNode } from 'react';
import { useParams } from 'react-router-dom';
import { Button, Campo, CampoData, Card, Carregando, DetailPageLayout, FeedbackInline, Field, FormGrid, Input, StatusChip, Textarea } from '@ui';
import { ArrowDownload24Regular, DocumentPdf24Regular, Megaphone24Regular, Warning24Regular } from '@fluentui/react-icons';
import { CampoArquivo } from '../../components/CampoArquivo';
import { salvarBlob, useVisualizadorPdf } from '../../components/useVisualizadorPdf';
import { useSucessoToast } from '../../hooks/useSucessoToast';
import { hojeIso, Pdf, recusaApi, Situacao, situacaoLabel, type DireitoRecusa, type RegistroRecusa } from '../../lib/direitoRecusa';
import { usePodeNaObra, useUsuarioLogado } from '../../lib/UsuarioLogadoContext';
import { SimNao } from './BotoesResposta';
import { ErroInline } from './comum';
import { tomSituacao } from './DireitoRecusaTab';
import { FormRegistroRecusa, registroCompleto } from './FormRegistroRecusa';

interface Etapa { p1: boolean | null; p2: boolean | null; texto: string; nome: string; data: string }

const PROXIMO: Record<number, string> = {
  1: 'A gestão avalia o risco junto com quem recusou.',
  2: 'A Segurança do Trabalho diz se a ação é adequada.',
  3: 'A Segurança do Trabalho não aprovou a ação. A gestão precisa definir outra.',
  4: 'Aplique a ação, confira o local e encerre para liberar a retomada.',
  5: 'Retomada autorizada. Retire a placa e divulgue no DDS.',
};

export function DireitoRecusaDetalhePage() {
  const { id = '' } = useParams<{ id: string }>();
  const [r, setR] = useState<DireitoRecusa | null>(null);
  const [registro, setRegistro] = useState<RegistroRecusa | null>(null);
  const [gestao, setGestao] = useState<Etapa | null>(null);
  const [sst, setSst] = useState<Etapa | null>(null);
  const [fim, setFim] = useState<Etapa | null>(null);
  const [divulgacao, setDivulgacao] = useState({ data: '', forma: '' });
  const [rever, setRever] = useState<'gestao' | 'sst' | null>(null);
  const [ocupado, setOcupado] = useState(false);
  const [erro, setErro] = useState<string | null>(null);
  const { usuario } = useUsuarioLogado();
  const podeEditar = usePodeNaObra()('apr:editar', r?.obraId);
  const sucesso = useSucessoToast();
  const { visualizar, dialogoVisualizador } = useVisualizadorPdf();

  const carregar = useCallback(async () => {
    const x = await recusaApi.obter(id);
    const etapa = (p1?: boolean | null, p2?: boolean | null, texto?: string | null, nome?: string | null, data?: string | null): Etapa =>
      ({ p1: p1 ?? null, p2: p2 ?? null, texto: texto ?? '', nome: nome ?? '', data: data?.slice(0, 10) ?? hojeIso() });
    setR(x);
    setRegistro(x);
    setGestao(etapa(x.riscoProcede, x.possivelControlar, x.recomendacoesGestao, x.avaliadorGestao, x.dataAvaliacaoGestao));
    setSst(etapa(x.acaoAdequada, null, x.comentariosSst, x.avaliadorSst, x.dataAvaliacaoSst));
    setFim(etapa(x.riscoEliminado, x.aindaExisteRisco, '', x.responsavelEncerramento, x.dataEncerramento));
    setDivulgacao({ data: x.dataDivulgacao?.slice(0, 10) ?? hojeIso(), forma: x.formaDivulgacao ?? 'DDS' });
    setRever(null);
  }, [id]);
  useEffect(() => { carregar().catch((e) => setErro(e instanceof Error ? e.message : 'Falha ao carregar.')); }, [carregar]);

  async function gravar(acao: () => Promise<unknown>, mensagem: string) {
    try { setOcupado(true); setErro(null); await acao(); await carregar(); sucesso(mensagem); } catch (e) { setErro(e instanceof Error ? e.message : 'Falha ao salvar.'); window.scrollTo({ top: 0 }); } finally { setOcupado(false); }
  }

  if (!r || !registro || !gestao || !sst || !fim) return erro ? <FeedbackInline tom="erro">{erro}</FeedbackInline> : <Carregando variante="detalhe" linhas={8} />;
  const s = r.situacao;
  const editaRegistro = podeEditar && s === Situacao.AguardandoGestao;
  const editaGestao = podeEditar && (s === Situacao.AguardandoGestao || s === Situacao.GestaoRever || rever === 'gestao');
  const editaSst = podeEditar && rever !== 'gestao' && (s === Situacao.AguardandoSst || rever === 'sst');
  const editaFim = podeEditar && rever === null && s === Situacao.AguardandoEncerramento;
  const registroMudou = JSON.stringify(registro) !== JSON.stringify(r);
  const ver = (tipo: number, titulo: string, sufixo = '') => void visualizar({ titulo: `${titulo} ${r.numero}`, nomeArquivo: `${r.numero}${sufixo}.pdf`, obter: () => recusaApi.pdf(r.id, tipo) });

  const quem = (e: Etapa, mudar: (v: Etapa) => void, rotulo: string, edita: boolean) => (
    <FormGrid>
      <Campo span={8}>
        <Field dica="" label={rotulo} required={edita}>
          <Input value={e.nome} maxLength={200} readOnly={!edita} onChange={(_, d) => mudar({ ...e, nome: d.value })}
            contentAfter={edita && !e.nome && usuario?.nome ? <Button size="small" appearance="subtle" onClick={() => mudar({ ...e, nome: usuario.nome })}>Sou eu</Button> : undefined} />
        </Field>
      </Campo>
      <Campo span={4}><Field dica="" label="Data" required={edita}><CampoData value={e.data} readOnly={!edita} naoFutura onChange={(_, d) => mudar({ ...e, data: d.value })} /></Field></Campo>
    </FormGrid>
  );
  const texto = (e: Etapa, mudar: (v: Etapa) => void, rotulo: string, edita: boolean, obrigatorio: boolean, hint?: string) => (
    <Field dica="" label={rotulo} required={edita && obrigatorio} hint={edita ? hint : undefined} style={{ marginBottom: 16 }}>
      <Textarea value={e.texto} rows={3} maxLength={1500} resize="vertical" readOnly={!edita} onChange={(_, d) => mudar({ ...e, texto: d.value })} />
    </Field>
  );
  const rodape = (...botoes: ReactNode[]) => <div style={{ display: 'flex', flexWrap: 'wrap', justifyContent: 'flex-end', gap: 8, marginTop: 16 }}>{botoes}</div>;
  const espera = (t: string) => <p style={{ margin: 0 }}>{t}</p>;
  const podeRever = podeEditar && rever === null && s !== Situacao.Encerrado;

  return (
    <>
      {dialogoVisualizador}
      <DetailPageLayout
        cabecalho={{
          titulo: r.numero, subtitulo: `Direito de Recusa · ${r.local} · ${r.obraNome}`, voltarPara: '/gestao-sst?secao=exigencias-cliente&aba=recusa', rotuloVoltar: 'Voltar aos registros',
          status: <StatusChip tom={tomSituacao(s)}>{situacaoLabel[s]}</StatusChip>,
          acoes: <Button icon={<DocumentPdf24Regular />} onClick={() => ver(Pdf.Formulario, 'Direito de Recusa')}>Ver formulário</Button>,
        }}
        lateral={(
          <>
            <Card titulo={s === Situacao.Encerrado ? 'Atividade liberada' : 'Atividade parada'}>
              <p style={{ marginTop: 0 }}>{PROXIMO[s]}</p>
              {s !== Situacao.Encerrado && (
                <>
                  <p>Isole o local e fixe a placa. Ninguém pode executar a atividade até o encerramento.</p>
                  <Button appearance="primary" icon={<Warning24Regular />} onClick={() => ver(Pdf.Placa, 'Placa', '-placa')}>Imprimir placa</Button>
                </>
              )}
            </Card>
            <Card titulo="Divulgação">
              <p style={{ marginTop: 0 }}>A versão para DDS sai sem os nomes. Confira se os textos não identificam ninguém.</p>
              <Button icon={<Megaphone24Regular />} onClick={() => ver(Pdf.Divulgacao, 'Divulgação', '-divulgacao')}>Versão para DDS</Button>
            </Card>
          </>
        )}
      >
        <ErroInline erro={erro} aoFechar={() => setErro(null)} />
        <Card titulo="1. Registro">
          <FormRegistroRecusa obraId={r.obraId} valor={registro} travado={!editaRegistro} aoMudar={setRegistro} />
          {editaRegistro && registroMudou && rodape(
            <Button key="d" onClick={() => setRegistro(r)}>Desfazer</Button>,
            <Button key="s" appearance="primary" disabled={ocupado || !registroCompleto(registro)} onClick={() => void gravar(() => recusaApi.editar(r.id, registro, r.versao), 'Registro corrigido.')}>Salvar correção</Button>,
          )}
        </Card>

        <Card titulo="2. Avaliação pela gestão">
          <SimNao pergunta="O risco procede?" valor={gestao.p1} travado={!editaGestao} aoMudar={(v) => setGestao({ ...gestao, p1: v })} />
          <SimNao pergunta="Há possibilidade de eliminar ou controlar os riscos?" valor={gestao.p2} travado={!editaGestao} aoMudar={(v) => setGestao({ ...gestao, p2: v })} />
          {texto(gestao, setGestao, 'Recomendações', editaGestao, true, gestao.p1 === false
            ? 'Registre o esclarecimento dado a quem recusou: quais controles existem e por que são eficazes.' : 'Medidas combinadas com quem recusou.')}
          {quem(gestao, setGestao, 'Gerente ou coordenador', editaGestao)}
          {editaGestao && registroMudou && s === Situacao.AguardandoGestao && <p>Salve ou desfaça a correção do registro antes de avaliar.</p>}
          {editaGestao && rodape(
            rever === 'gestao' && <Button key="c" onClick={() => void carregar()}>Cancelar</Button>,
            <Button key="s" appearance="primary" disabled={ocupado || (s === Situacao.AguardandoGestao && registroMudou) || gestao.p1 === null || gestao.p2 === null || !gestao.texto.trim() || !gestao.nome.trim() || !gestao.data}
              onClick={() => void gravar(() => recusaApi.avaliarGestao(r.id, { riscoProcede: gestao.p1, possivelControlar: gestao.p2, recomendacoes: gestao.texto, avaliador: gestao.nome, data: gestao.data, versao: r.versao }), 'Avaliação da gestão salva.')}>
              Salvar avaliação
            </Button>,
          )}
          {!editaGestao && podeRever && rodape(<Button key="r" title="A Segurança do Trabalho terá de avaliar de novo" onClick={() => setRever('gestao')}>Alterar avaliação</Button>)}
        </Card>

        <Card titulo="3. Avaliação pela Segurança do Trabalho">
          {s === Situacao.AguardandoGestao ? espera('Abre depois da avaliação da gestão.') : (
            <>
              <SimNao pergunta="A ação definida é adequada?" valor={sst.p1} travado={!editaSst} aoMudar={(v) => setSst({ ...sst, p1: v })} />
              {texto(sst, setSst, 'Recomendações e comentários', editaSst, sst.p1 === false, sst.p1 === false ? 'Explique o que a gestão precisa rever.' : undefined)}
              {quem(sst, setSst, 'Técnico ou engenheiro de segurança', editaSst)}
              {editaSst && rodape(
                rever === 'sst' && <Button key="c" onClick={() => void carregar()}>Cancelar</Button>,
                <Button key="s" appearance="primary" disabled={ocupado || sst.p1 === null || !sst.nome.trim() || !sst.data || (sst.p1 === false && !sst.texto.trim())}
                  onClick={() => void gravar(() => recusaApi.avaliarSst(r.id, { acaoAdequada: sst.p1, comentarios: sst.texto, avaliador: sst.nome, data: sst.data, versao: r.versao }), 'Avaliação da Segurança salva.')}>
                  Salvar avaliação
                </Button>,
              )}
              {!editaSst && podeRever && s === Situacao.AguardandoEncerramento && rodape(<Button key="r" onClick={() => setRever('sst')}>Alterar avaliação</Button>)}
            </>
          )}
        </Card>

        <Card titulo="4. Encerramento">
          {s < Situacao.AguardandoEncerramento ? espera('Abre quando a Segurança do Trabalho considerar a ação adequada.') : (
            <>
              <SimNao pergunta="O risco foi eliminado ou controlado?" valor={fim.p1} travado={!editaFim} aoMudar={(v) => setFim({ ...fim, p1: v })} />
              <SimNao pergunta="Ainda existe risco para quem trabalha na área ou no equipamento?" valor={fim.p2} simEhBom={false} travado={!editaFim} aoMudar={(v) => setFim({ ...fim, p2: v })} />
              {(fim.p1 === false || fim.p2 === true) && <div style={{ marginBottom: 16 }}><FeedbackInline tom="aviso">Ainda não dá para encerrar: a atividade continua parada. Se a ação não resolveu, altere a avaliação da gestão.</FeedbackInline></div>}
              {quem(fim, setFim, 'Responsável pelo encerramento', editaFim)}
              {editaFim && rodape(
                <Button key="s" appearance="primary" disabled={ocupado || fim.p1 !== true || fim.p2 !== false || !fim.nome.trim() || !fim.data}
                  onClick={() => void gravar(() => recusaApi.encerrar(r.id, { riscoEliminado: fim.p1, aindaExisteRisco: fim.p2, responsavel: fim.nome, data: fim.data, versao: r.versao }), 'Encerrado. A atividade pode ser retomada.')}>
                  Encerrar e liberar
                </Button>,
              )}
            </>
          )}
        </Card>

        {s === Situacao.Encerrado && (
          <Card titulo="5. Assinaturas e divulgação">
            {podeEditar ? <CampoArquivo rotulo="Formulário com todas as assinaturas" arquivo={null} nomeAtual={r.assinadoNome ?? undefined} aoMudar={(f) => { if (f) void gravar(() => recusaApi.anexarAssinado(r.id, f), 'Formulário assinado anexado.'); }} />
              : !r.assinadoNome && espera('Formulário assinado ainda não anexado.')}
            {r.assinadoNome && rodape(<Button key="b" icon={<ArrowDownload24Regular />} onClick={() => void recusaApi.baixarAssinado(r.id).then((b) => salvarBlob(b, r.assinadoNome!)).catch((e) => setErro(e instanceof Error ? e.message : 'Falha ao baixar.'))}>Baixar assinado</Button>)}
            <div style={{ height: 16 }} />
            <FormGrid>
              <Campo span={8}><Field dica="" label="Divulgado em" hint={podeEditar ? 'DDS, comitê ou reunião' : undefined}><Input value={divulgacao.forma} maxLength={200} readOnly={!podeEditar} onChange={(_, d) => setDivulgacao({ ...divulgacao, forma: d.value })} /></Field></Campo>
              <Campo span={4}><Field dica="" label="Data da divulgação"><CampoData value={divulgacao.data} readOnly={!podeEditar} naoFutura onChange={(_, d) => setDivulgacao({ ...divulgacao, data: d.value })} /></Field></Campo>
            </FormGrid>
            {podeEditar && rodape(<Button key="d" appearance="primary" disabled={ocupado || !divulgacao.data || !divulgacao.forma.trim()} onClick={() => void gravar(() => recusaApi.divulgar(r.id, divulgacao), 'Divulgação registrada.')}>{r.dataDivulgacao ? 'Atualizar divulgação' : 'Registrar divulgação'}</Button>)}
          </Card>
        )}
      </DetailPageLayout>
    </>
  );
}
