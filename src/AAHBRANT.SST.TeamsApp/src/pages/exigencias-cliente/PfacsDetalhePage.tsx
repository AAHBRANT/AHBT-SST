import { useCallback, useEffect, useMemo, useRef, useState, type ReactNode } from 'react';
import { useParams } from 'react-router-dom';
import {
  Abas, BotaoAcao, Button, Campo, CampoData, Card, Carregando, Checkbox, DetailPageLayout, FeedbackInline, Field, FormGrid, FormSection, Input,
  Select, StatusChip, Textarea, designTokens, tokensUi,
} from '@ui';
import { Add24Regular, ArrowDown24Regular, ArrowDownload24Regular, ArrowUp24Regular, Database24Regular, Delete24Regular, Eye24Regular, Save24Regular } from '@fluentui/react-icons';
import { CampoArquivo } from '../../components/CampoArquivo';
import { SeletorTrabalhadores } from '../../components/SeletorTrabalhadores';
import { salvarBlob, useVisualizadorPdf } from '../../components/useVisualizadorPdf';
import { useSucessoToast } from '../../hooks/useSucessoToast';
import { api, type Trabalhador } from '../../lib/api';
import { ANEXO_OUTRO, completarVazios, pfacsApi, type AssinantePfacs, type ConteudoPfacs, type Pfacs, type RiscoPfacs } from '../../lib/pfacs';
import { usePodeNaObra, useSouAdministrador } from '../../lib/UsuarioLogadoContext';
import { ErroInline } from './comum';

const PASSOS = ['Atividade', 'Pessoas', 'Etapas', 'Recursos', 'Lideranças', 'Assinaturas'];
type Passo = '1' | '2' | '3' | '4' | '5' | '6';
const FREQUENCIAS = ['Integral', 'Horária', 'Diária', 'Semanal', 'Na Emissão'];

interface CampoLinha<T> { chave: keyof T & string; rotulo: string; span: 2 | 3 | 4 | 5 | 6 | 8 | 12; numero?: boolean; longo?: boolean; opcoes?: string[] }

// Lista de linhas do formulário (quadros dos itens 2, 3, 4, 5 e 10): cada linha é um bloco que empilha no celular.
function Linhas<T extends object>({ itens, campos, nova, rotuloNova, aoMudar }: {
  itens: T[]; campos: CampoLinha<T>[]; nova: () => T; rotuloNova: string; aoMudar: (itens: T[]) => void;
}) {
  const mudar = (i: number, chave: string, valor: string | number) => aoMudar(itens.map((x, j) => (j === i ? { ...x, [chave]: valor } : x)));
  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: 10, marginBottom: 20 }}>
      {itens.map((item, i) => (
        <div key={i} style={{ display: 'flex', gap: 10, alignItems: 'flex-start', padding: '12px 14px 0', border: `1px solid ${tokensUi.bordaSuave}`, borderRadius: tokensUi.raio.md }}>
          <div style={{ flex: 1, minWidth: 0 }}>
            <FormGrid>
              {campos.map((c) => {
                const valor = String((item as Record<string, unknown>)[c.chave] ?? '');
                return (
                  <Campo key={c.chave} span={c.span}>
                    <Field label={c.rotulo}>
                      {c.opcoes ? (
                        <Select value={valor} onChange={(_, d) => mudar(i, c.chave, d.value)}>
                          {[...new Set(['', ...c.opcoes, valor])].map((o) => <option key={o} value={o}>{o || 'Escolha'}</option>)}
                        </Select>
                      ) : c.longo ? (
                        <Textarea value={valor} resize="vertical" rows={3} onChange={(_, d) => mudar(i, c.chave, d.value)} />
                      ) : (
                        <Input value={valor} type={c.numero ? 'number' : 'text'} min={c.numero ? 1 : undefined}
                          onChange={(_, d) => mudar(i, c.chave, c.numero ? Math.max(0, Math.trunc(Number(d.value) || 0)) : d.value)} />
                      )}
                    </Field>
                  </Campo>
                );
              })}
            </FormGrid>
          </div>
          <div style={{ paddingTop: 24 }}>
            <BotaoAcao tom="excluir" icon={<Delete24Regular />} aria-label={`Remover linha ${i + 1}`} onClick={() => aoMudar(itens.filter((_, j) => j !== i))} />
          </div>
        </div>
      ))}
      <div><Button icon={<Add24Regular />} onClick={() => aoMudar([...itens, nova()])}>{rotuloNova}</Button></div>
    </div>
  );
}

function Riscos({ itens, aoMudar }: { itens: RiscoPfacs[]; aoMudar: (r: RiscoPfacs[]) => void }) {
  return (
    <Linhas itens={itens} aoMudar={aoMudar} rotuloNova="Adicionar risco" nova={() => ({ perigo: '', medidas: '' })}
      campos={[{ chave: 'perigo', rotulo: 'Perigo / risco', span: 5, longo: true }, { chave: 'medidas', rotulo: 'Medidas de controle', span: 6, longo: true }]} />
  );
}

export function PfacsDetalhePage() {
  const { id = '' } = useParams<{ id: string }>();
  const [p, setP] = useState<Pfacs | null>(null);
  const [passo, setPasso] = useState<Passo>('1');
  const [alterado, setAlterado] = useState(false);
  const [ocupado, setOcupado] = useState(false);
  const [erro, setErro] = useState<string | null>(null);
  const [avisos, setAvisos] = useState<string[]>([]);
  const [trabalhadores, setTrabalhadores] = useState<Trabalhador[]>([]);
  const edicao = useRef(0);
  const gravado = useRef(0);
  const atual = useRef<Pfacs | null>(null);
  const fila = useRef<Promise<void>>(Promise.resolve());
  const podeEditar = usePodeNaObra()('apr:editar', p?.obraId);
  const souAdmin = useSouAdministrador();
  const sucesso = useSucessoToast();
  const { visualizar, dialogoVisualizador } = useVisualizadorPdf();
  const obraId = p?.obraId;

  useEffect(() => { pfacsApi.obter(id).then((x) => { atual.current = x; setP(x); }).catch((e) => setErro(e instanceof Error ? e.message : 'Falha ao carregar o PFACS.')); }, [id]);
  useEffect(() => { if (obraId) api.trabalhadores.listar(obraId).then(setTrabalhadores).catch(() => setErro('Não foi possível carregar a equipe da obra.')); }, [obraId]);
  useEffect(() => {
    if (!alterado) return;
    const avisar = (e: BeforeUnloadEvent) => e.preventDefault();
    window.addEventListener('beforeunload', avisar);
    return () => window.removeEventListener('beforeunload', avisar);
  }, [alterado]);

  const mudar = useCallback((v: Partial<Pfacs>) => {
    if (!atual.current) return;
    edicao.current++;
    atual.current = { ...atual.current, ...v };
    setP(atual.current);
    setAlterado(true);
  }, []);
  const mudarC = useCallback((v: Partial<ConteudoPfacs>) => {
    if (atual.current) mudar({ conteudo: { ...atual.current.conteudo, ...v } });
  }, [mudar]);

  async function executar(acao: () => Promise<void>, falha: string) {
    try { setOcupado(true); setErro(null); await acao(); return true; } catch (e) { setErro(e instanceof Error ? e.message : falha); return false; } finally { setOcupado(false); }
  }

  // O que a pessoa digitou enquanto o servidor respondia continua na tela; dele vêm versão, anexos e pendências.
  function absorver(lido: Pfacs, marca: number) {
    if (marca === edicao.current && marca === gravado.current) { atual.current = lido; setP(lido); setAlterado(false); return; }
    const parcial = { versao: lido.versao, anexos: lido.anexos, anexosExigidos: lido.anexosExigidos, pendencias: lido.pendencias };
    if (atual.current) atual.current = { ...atual.current, ...parcial };
    setP((a) => a && { ...a, ...parcial });
  }
  // Um salvamento por vez: dois ao mesmo tempo usariam a mesma versão e o segundo seria recusado.
  function gravarSeMudou() {
    const proximo = fila.current.catch(() => undefined).then(async () => {
      const agora = atual.current;
      if (!agora || !podeEditar || edicao.current === gravado.current) return;
      const marca = edicao.current;
      await pfacsApi.salvar(agora);
      gravado.current = marca;
      absorver(await pfacsApi.obter(agora.id), marca);
    });
    fila.current = proximo;
    return proximo;
  }
  // Sair da tela pelo menu ou pelo Voltar também salva; se falhar, o aviso central de erro aparece.
  // Passa pela mesma fila para esperar um salvamento que ainda esteja em andamento.
  const gravarAoSair = useRef<() => Promise<void>>(async () => undefined);
  useEffect(() => { gravarAoSair.current = gravarSeMudou; });
  useEffect(() => () => { void gravarAoSair.current().catch(() => undefined); }, []);

  // Trocar de passo salva: o roteiro é longo e ninguém deve perder o que escreveu.
  const irPara = (novo: Passo) => { setPasso(novo); void executar(gravarSeMudou, 'Falha ao salvar.'); };

  async function completar() {
    if (!p) return;
    await executar(async () => {
      const s = await pfacsApi.sugerir(p.id, p.conteudo.executantes.flatMap((e) => (e.trabalhadorId ? [e.trabalhadorId] : [])), p.conteudo.atividadesCriticas);
      const { novo, preenchidos } = completarVazios(atual.current?.conteudo ?? p.conteudo, s.conteudo);
      if (preenchidos.length > 0) { mudar({ conteudo: novo }); await gravarSeMudou(); }
      setAvisos([preenchidos.length > 0 ? `Preenchido: ${preenchidos.join(', ')}. Confira antes de usar.` : 'Não havia campo em branco com dados no sistema.', ...s.avisos]);
    }, 'Falha ao buscar os dados.');
  }

  async function comAnexo(acao: () => Promise<unknown>) {
    await executar(async () => {
      await gravarSeMudou();
      await acao();
      const marca = edicao.current;
      absorver(await pfacsApi.obter(id), marca);
    }, 'Falha no anexo.');
  }

  const porPasso = useMemo(() => PASSOS.map((_, i) => p?.pendencias.filter((x) => x.passo === i + 1).length ?? 0), [p?.pendencias]);
  if (!p) return erro ? <FeedbackInline tom="erro">{erro}</FeedbackInline> : <Carregando variante="detalhe" linhas={8} />;
  const c = p.conteudo;

  const texto = (chave: keyof ConteudoPfacs & string, rotulo: string, hint?: string, linhas = 4) => (
    <Campo span={12}><Field label={rotulo} hint={hint}><Textarea value={c[chave] as string} rows={linhas} resize="vertical" onChange={(_, d) => mudarC({ [chave]: d.value })} /></Field></Campo>
  );
  const assinante = (chave: 'elaborador' | 'aprovador' | 'aprovadorSst' | 'cienciaArea' | 'cienciaSst', rotulo: string) => {
    const a: AssinantePfacs = c[chave];
    return (
      <>
        <Campo span={6}><Field label={`${rotulo}: nome`}><Input value={a.nome} onChange={(_, d) => mudarC({ [chave]: { ...a, nome: d.value } })} /></Field></Campo>
        <Campo span={6}><Field label="Cargo"><Input value={a.cargo} onChange={(_, d) => mudarC({ [chave]: { ...a, cargo: d.value } })} /></Field></Campo>
      </>
    );
  };
  const moverEtapa = (i: number, para: number) => {
    const l = [...c.etapas];
    [l[i], l[para]] = [l[para], l[i]];
    mudarC({ etapas: l });
  };
  const mudarEtapa = (i: number, v: Partial<ConteudoPfacs['etapas'][number]>) => mudarC({ etapas: c.etapas.map((e, j) => (j === i ? { ...e, ...v } : e)) });

  function escolherEquipe(atualizar: (atuais: string[]) => string[]) {
    const ids = atualizar(c.executantes.flatMap((e) => (e.trabalhadorId ? [e.trabalhadorId] : [])));
    const deFora = c.executantes.filter((e) => !e.trabalhadorId);
    mudarC({ executantes: [...ids.map((t) => c.executantes.find((e) => e.trabalhadorId === t)
      ?? { trabalhadorId: t, nome: trabalhadores.find((x) => x.id === t)?.nome ?? '', areaEmpresa: c.empresaContratada }), ...deFora] });
  }

  const telas: Record<Passo, ReactNode> = {
    '1': (
      <>
        <FormSection titulo="Identificação" primeira>
          <FormGrid>
            <Campo span={8}><Field label="Atividade" required><Input value={p.atividadeNome} maxLength={300} onChange={(_, d) => mudar({ atividadeNome: d.value })} /></Field></Campo>
            <Campo span={4}><Field label="Empresa contratada"><Input value={c.empresaContratada} maxLength={200} onChange={(_, d) => mudarC({ empresaContratada: d.value })} /></Field></Campo>
            <Campo span={4}><Field label="UGB / área"><Input value={p.area ?? ''} maxLength={200} onChange={(_, d) => mudar({ area: d.value })} /></Field></Campo>
            <Campo span={4}><Field label="Equipamento"><Input value={p.equipamento ?? ''} maxLength={200} onChange={(_, d) => mudar({ equipamento: d.value })} /></Field></Campo>
            <Campo span={4}>
              <Field label="Tipo de atividade">
                <Select value={p.rotineira ? 'r' : 'e'} onChange={(_, d) => mudar({ rotineira: d.value === 'r' })}><option value="e">Eventual</option><option value="r">Rotineira</option></Select>
              </Field>
            </Campo>
            <Campo span={4}><Field label="Elaboração" hint="Início das atividades" required><CampoData value={p.dataElaboracao.slice(0, 10)} onChange={(_, d) => mudar({ dataElaboracao: d.value })} /></Field></Campo>
            <Campo span={4}><Field label="Vencimento" hint="Entrega final da atividade"><CampoData value={p.dataVencimento?.slice(0, 10) ?? ''} onChange={(_, d) => mudar({ dataVencimento: d.value })} /></Field></Campo>
            <Campo span={4}><Field label="Revisão"><Input type="number" min={0} value={String(p.revisao)} onChange={(_, d) => mudar({ revisao: Math.max(0, Math.trunc(Number(d.value) || 0)) })} /></Field></Campo>
          </FormGrid>
        </FormSection>
        <FormSection titulo="Atividades críticas envolvidas">
          <div style={{ display: 'flex', flexDirection: 'column', gap: 8, marginBottom: 20 }}>
            {p.atividades.map((a) => {
              const marcada = c.atividadesCriticas.includes(a.codigo);
              return (
                <div key={a.codigo} style={{ border: `1px solid ${marcada ? designTokens.colorPrimary : tokensUi.bordaSuave}`, borderRadius: tokensUi.raio.md, padding: '4px 8px' }}>
                  <Checkbox label={a.texto} checked={marcada} style={{ width: '100%' }}
                    onChange={(_, d) => mudarC({ atividadesCriticas: d.checked ? [...c.atividadesCriticas, a.codigo] : c.atividadesCriticas.filter((x) => x !== a.codigo) })} />
                </div>
              );
            })}
          </div>
        </FormSection>
        <FormSection titulo="Anexos">
          {alterado && <p style={{ marginTop: 0 }}>Salve para atualizar a lista de anexos obrigatórios.</p>}
          <FormGrid>
            {[...p.anexosExigidos, { tipo: ANEXO_OUTRO, rotulo: 'Outros anexos', enviado: false }].map((x) => (
              <Campo key={x.tipo} span={12}>
                <CampoArquivo rotulo={x.tipo === ANEXO_OUTRO ? x.rotulo : `${x.rotulo} (obrigatório)`} arquivo={null} aoMudar={(f) => { if (f) void comAnexo(() => pfacsApi.anexar(p.id, x.tipo, f)); }} />
              </Campo>
            ))}
          </FormGrid>
          {p.anexos.map((a) => (
            <div key={a.id} style={{ display: 'flex', alignItems: 'center', gap: 8, padding: '8px 0', borderTop: `1px solid ${tokensUi.bordaSuave}` }}>
              <span style={{ flex: 1, minWidth: 0, overflowWrap: 'anywhere' }}>
                <strong>{a.arquivoNome}</strong><br />{p.anexosExigidos.find((x) => x.tipo === a.tipo)?.rotulo ?? 'Outro anexo'}
              </span>
              <BotaoAcao tom="baixar" icon={<ArrowDownload24Regular />} aria-label={`Baixar ${a.arquivoNome}`} onClick={() => void executar(async () => salvarBlob(await pfacsApi.baixarAnexo(p.id, a.id), a.arquivoNome), 'Falha ao baixar.')} />
              {souAdmin && <BotaoAcao tom="excluir" icon={<Delete24Regular />} aria-label={`Remover ${a.arquivoNome}`} onClick={() => void comAnexo(() => pfacsApi.removerAnexo(p.id, a.id))} />}
            </div>
          ))}
        </FormSection>
      </>
    ),
    '2': (
      <>
        <FormSection titulo="Item 14: quem vai executar" primeira>
          <SeletorTrabalhadores aria-label="Executantes" trabalhadores={trabalhadores} obraId={p.obraId} selecionados={c.executantes.flatMap((e) => (e.trabalhadorId ? [e.trabalhadorId] : []))} aoMudar={escolherEquipe} rotuloEscolhidos={['executante', 'executantes']} />
          <div style={{ height: 16 }} />
          <Linhas itens={c.executantes} aoMudar={(executantes) => mudarC({ executantes })} rotuloNova="Adicionar pessoa fora do cadastro" nova={() => ({ trabalhadorId: null, nome: '', areaEmpresa: '' })}
            campos={[{ chave: 'nome', rotulo: 'Nome', span: 6 }, { chave: 'areaEmpresa', rotulo: 'Área / empresa', span: 6 }]} />
        </FormSection>
        <FormSection titulo="Participantes do planejamento">
          <Linhas itens={c.participantes} aoMudar={(participantes) => mudarC({ participantes })} rotuloNova="Adicionar participante" nova={() => ({ nome: '', empresa: c.empresaContratada })}
            campos={[{ chave: 'nome', rotulo: 'Nome', span: 6 }, { chave: 'empresa', rotulo: 'Empresa', span: 6 }]} />
        </FormSection>
        <FormSection titulo="Item 1: escopo"><FormGrid>{texto('escopo', 'A atividade consiste em', 'Conforme o contrato fechado.')}</FormGrid></FormSection>
        <FormSection titulo="Item 2: recursos humanos">
          <FormGrid>{texto('turnos', 'Turnos', 'Quantos turnos e como serão distribuídos. Considere o maior número previsto no histograma.', 2)}</FormGrid>
          <Linhas itens={c.recursosHumanos} aoMudar={(recursosHumanos) => mudarC({ recursosHumanos })} rotuloNova="Adicionar função" nova={() => ({ cargo: '', quantidade: 1, empresa: c.empresaContratada, horario: '' })}
            campos={[{ chave: 'cargo', rotulo: 'Cargo / função', span: 4 }, { chave: 'quantidade', rotulo: 'Quantidade', span: 2, numero: true }, { chave: 'empresa', rotulo: 'Empresa', span: 3 }, { chave: 'horario', rotulo: 'Horário', span: 3 }]} />
        </FormSection>
        <FormSection titulo="Item 3: responsáveis pela atividade">
          <Linhas itens={c.responsaveis} aoMudar={(responsaveis) => mudarC({ responsaveis })} rotuloNova="Adicionar responsável" nova={() => ({ nome: '', cargo: '', empresa: c.empresaContratada, turno: '' })}
            campos={[{ chave: 'nome', rotulo: 'Nome', span: 4 }, { chave: 'cargo', rotulo: 'Cargo / função', span: 3 }, { chave: 'empresa', rotulo: 'Empresa', span: 3 }, { chave: 'turno', rotulo: 'Turno', span: 2 }]} />
        </FormSection>
        <FormSection titulo="Item 4: terceiros">
          <Checkbox label="Não haverá contratação de terceiros" checked={c.semTerceiros} onChange={(_, d) => mudarC({ semTerceiros: d.checked === true })} />
          {!c.semTerceiros && (
            <Linhas itens={c.terceiros} aoMudar={(terceiros) => mudarC({ terceiros })} rotuloNova="Adicionar empresa" nova={() => ({ nome: '', especialidade: '', comprovacao: '' })}
              campos={[{ chave: 'nome', rotulo: 'Empresa', span: 4 }, { chave: 'especialidade', rotulo: 'Especialidade', span: 4 }, { chave: 'comprovacao', rotulo: 'Comprovação da especialidade', span: 4 }]} />
          )}
        </FormSection>
      </>
    ),
    '3': (
      <>
        <FormSection titulo="Item 5: premissas básicas" primeira>
          <FormGrid>{texto('premissas', 'Passos comuns a todas as etapas', 'Um por linha.', 6)}</FormGrid>
          <Riscos itens={c.riscosPremissas} aoMudar={(riscosPremissas) => mudarC({ riscosPremissas })} />
        </FormSection>
        {c.etapas.map((e, i) => (
          <FormSection key={i} titulo={`${i + 1}ª etapa da atividade`}>
            <div style={{ display: 'flex', justifyContent: 'flex-end', gap: 6 }}>
              <Button size="small" icon={<ArrowUp24Regular />} aria-label={`Subir etapa ${i + 1}`} disabled={i === 0} onClick={() => moverEtapa(i, i - 1)} />
              <Button size="small" icon={<ArrowDown24Regular />} aria-label={`Descer etapa ${i + 1}`} disabled={i === c.etapas.length - 1} onClick={() => moverEtapa(i, i + 1)} />
              <Button size="small" icon={<Delete24Regular />} onClick={() => mudarC({ etapas: c.etapas.filter((_, j) => j !== i) })}>Remover etapa</Button>
            </div>
            <FormGrid>
              <Campo span={12}><Field label="Nome da etapa"><Input value={e.titulo} onChange={(_, d) => mudarEtapa(i, { titulo: d.value })} /></Field></Campo>
              <Campo span={12}><Field label="Passo a passo" hint="Na ordem em que acontece, um por linha."><Textarea rows={4} resize="vertical" value={e.passos} onChange={(_, d) => mudarEtapa(i, { passos: d.value })} /></Field></Campo>
              <Campo span={12}><Field label="Nota" hint="O que fazer em caso de imprevisto (opcional)."><Input value={e.nota} onChange={(_, d) => mudarEtapa(i, { nota: d.value })} /></Field></Campo>
            </FormGrid>
            <Riscos itens={e.riscos} aoMudar={(riscos) => mudarEtapa(i, { riscos })} />
          </FormSection>
        ))}
        <Button appearance="primary" icon={<Add24Regular />} onClick={() => mudarC({ etapas: [...c.etapas, { titulo: '', passos: '', nota: '', riscos: [{ perigo: '', medidas: '' }] }] })}>Adicionar etapa</Button>
      </>
    ),
    '4': (
      <>
        <FormSection titulo="Item 6: ferramentas e equipamentos" primeira>
          <FormGrid>
            {texto('ferramentasManuais', 'Ferramentas manuais', 'Uma por linha. Se não houver, escreva "Não se aplica".')}
            {texto('ferramentasEletricas', 'Ferramentas elétricas')}
            {texto('equipamentosEspeciais', 'Equipamentos especiais e móveis')}
          </FormGrid>
        </FormSection>
        <FormSection titulo="Item 7: resgate, EPC e EPI">
          <FormGrid>{texto('equipamentosResgate', 'Equipamentos de resgate')}{texto('epcs', 'EPC')}{texto('epis', 'EPI')}</FormGrid>
        </FormSection>
        <FormSection titulo="Item 8: normas e procedimentos"><FormGrid>{texto('normas', 'Normas e procedimentos aplicados', 'Uma por linha.', 8)}</FormGrid></FormSection>
        <FormSection titulo="Item 9: plano de emergência"><FormGrid>{texto('planoEmergencia', 'Atendimento específico desta atividade', 'Hospital, contatos, ponto de encontro, quem resgata e como.', 8)}</FormGrid></FormSection>
      </>
    ),
    '5': (
      <>
        <FormSection titulo="Item 10: presença das lideranças" primeira>
          <Linhas itens={c.liderancas} aoMudar={(liderancas) => mudarC({ liderancas })} rotuloNova="Adicionar momento" nova={() => ({ momento: '', nomes: '', frequencia: '' })}
            campos={[{ chave: 'momento', rotulo: 'Momento', span: 4 }, { chave: 'nomes', rotulo: 'Lideranças presentes', span: 5 }, { chave: 'frequencia', rotulo: 'Frequência', span: 3, opcoes: FREQUENCIAS }]} />
        </FormSection>
        <FormSection titulo="Item 11: comentários adicionais"><FormGrid>{texto('comentarios', 'Particularidades da atividade', 'Opcional.')}</FormGrid></FormSection>
      </>
    ),
    '6': (
      <>
        <FormSection titulo="Item 12: aprovações da contratada" primeira>
          <FormGrid>{assinante('elaborador', 'Elaboração')}{assinante('aprovador', 'Aprovação')}{assinante('aprovadorSst', 'Aprovação SST')}</FormGrid>
        </FormSection>
        <FormSection titulo="Item 13: ciência da InterCement">
          <FormGrid>{assinante('cienciaArea', 'Gerente ou coordenação da área')}{assinante('cienciaSst', 'SST InterCement')}</FormGrid>
          <p>Se ainda não souber os nomes, deixe em branco: o PDF sai com a linha para preencher à mão.</p>
        </FormSection>
      </>
    ),
  };

  return (
    <>
      {dialogoVisualizador}
      <DetailPageLayout
        cabecalho={{
          titulo: p.numero, subtitulo: `${p.atividadeNome} · ${p.obraNome}`, voltarPara: '/gestao-sst?secao=exigencias-cliente&aba=pfacs', rotuloVoltar: 'Voltar aos PFACS',
          status: <StatusChip tom={p.pendencias.length === 0 ? 'ok' : 'atencao'}>{p.pendencias.length === 0 ? 'Completo' : 'Em elaboração'}</StatusChip>,
          acoes: (
            <>
              <Button icon={<Eye24Regular />} disabled={ocupado} onClick={() => void executar(async () => { await gravarSeMudou(); void visualizar({ titulo: `PFACS ${p.numero}`, nomeArquivo: `${p.numero}.pdf`, obter: () => pfacsApi.pdf(p.id) }); }, 'Falha ao gerar o PDF.')}>Ver PDF</Button>
              {podeEditar && <Button appearance="primary" icon={<Save24Regular />} disabled={ocupado || !alterado} onClick={async () => { if (await executar(gravarSeMudou, 'Falha ao salvar.')) sucesso('PFACS salvo.'); }}>{alterado ? 'Salvar' : 'Salvo'}</Button>}
            </>
          ),
        }}
        lateral={(
          <>
            {podeEditar && (
              <Card titulo="Dados do sistema">
                <p style={{ marginTop: 0 }}>Completa os campos em branco com o PGR, a APR aprovada, a equipe e a matriz de EPI.</p>
                <Button icon={<Database24Regular />} disabled={ocupado} onClick={() => void completar()}>Completar campos</Button>
                {avisos.length > 0 && <ul style={{ paddingLeft: 18, marginBottom: 0 }}>{avisos.map((a) => <li key={a} style={{ marginBottom: 6 }}>{a}</li>)}</ul>}
              </Card>
            )}
            <Card titulo={p.pendencias.length === 0 ? 'Tudo preenchido' : `O que falta (${p.pendencias.length})`}>
              {p.pendencias.length === 0 ? <p style={{ margin: 0 }}>O PDF já pode ser assinado e enviado à InterCement.</p> : (
                <ul style={{ paddingLeft: 18, margin: 0 }}>
                  {p.pendencias.filter((x) => x.passo === Number(passo)).map((x) => <li key={x.texto} style={{ marginBottom: 6 }}>{x.texto}</li>)}
                  {porPasso[Number(passo) - 1] === 0 && <li>Este passo está completo. Veja os passos com número ao lado.</li>}
                </ul>
              )}
              {alterado && <p style={{ marginBottom: 0 }}>A lista atualiza ao salvar.</p>}
            </Card>
          </>
        )}
      >
        <ErroInline erro={erro} aoFechar={() => setErro(null)} />
        <Abas nivel="interno" aria-label="Passos do PFACS" valor={passo} aoMudar={irPara}
          abas={PASSOS.map((r, i) => ({ valor: String(i + 1) as Passo, rotulo: `${i + 1}. ${r}`, contador: porPasso[i] || undefined }))} />
        <Card>
          <fieldset disabled={!podeEditar} style={{ border: 0, padding: 0, margin: 0, minWidth: 0 }}>{telas[passo]}</fieldset>
          {passo !== '6' && <div style={{ display: 'flex', justifyContent: 'flex-end', marginTop: 20 }}><Button appearance="primary" onClick={() => { irPara(String(Number(passo) + 1) as Passo); window.scrollTo({ top: 0 }); }}>Próximo passo</Button></div>}
        </Card>
      </DetailPageLayout>
    </>
  );
}
