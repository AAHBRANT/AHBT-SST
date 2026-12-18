import { useCallback, useEffect, useMemo, useRef, useState, type CSSProperties } from 'react';
import { useNavigate, useSearchParams } from 'react-router-dom';
import {
  Abas,
  BarraProgresso,
  Button,
  Card,
  Carregando,
  Checkbox,
  DataTable,
  EstadoVazio,
  FeedbackInline,
  Input,
  KpiCard,
  Select,
  StatusChip,
  Switch,
  Text,
  designTokens,
  tokensUi,
  useConfirmar,
  type Coluna,
  type Tom,
} from '@ui';
import { Checkmark20Regular, Open20Regular, Search20Regular, Sparkle20Regular } from '@fluentui/react-icons';
import {
  api,
  type CertificadoSemNumero,
  type CertificadosSemNumero,
  type LeituraNumeroCertificado,
  type Obra,
} from '../../lib/api';
import { usePodeNaObra } from '../../lib/UsuarioLogadoContext';
import { useSucessoToast } from '../../hooks/useSucessoToast';

// Certificados sem número (mockup aprovado em 18/12/2026, docs/mockups/certificados-releitura-ia-2026-12-18.html):
// a IA relê o arquivo anexado e SUGERE o número; o treinamento só recebe o número quando o técnico confirma.
// O nº do certificado de NR-06 vai para a cláusula 2 da Ficha de EPI.

type Sub = 'conferir' | 'sem-arquivo' | 'concluidos';
type Nivel = 'confiavel' | 'atencao' | 'sem-numero' | 'falhou' | 'nao-lido';

const dataBr = (iso?: string | null) => (iso ? iso.slice(0, 10).split('-').reverse().join('/') : '—');
const dataHoraBr = (iso?: string | null) =>
  iso ? new Date(iso.endsWith('Z') ? iso : `${iso}Z`).toLocaleString('pt-BR', { dateStyle: 'short', timeStyle: 'short' }) : '—';
const origemRotulo: Record<CertificadoSemNumero['origem'], string> = {
  turma: 'Turma',
  externo: 'Externo',
  'lancado-a-mao': 'Lançado à mão',
};

function nivelDe(c: CertificadoSemNumero): Nivel {
  const l = c.leitura;
  if (!l) return 'nao-lido';
  if (l.situacao === 'lido') return l.confiavel ? 'confiavel' : 'atencao';
  if (l.situacao === 'sem-numero') return 'sem-numero';
  return 'falhou';
}

const chipNivel: Record<Nivel, { tom: Tom; texto: string }> = {
  confiavel: { tom: 'ok', texto: 'Confiável' },
  atencao: { tom: 'atencao', texto: 'Atenção' },
  'sem-numero': { tom: 'alerta', texto: 'Sem número' },
  falhou: { tom: 'alerta', texto: 'Não leu' },
  'nao-lido': { tom: 'neutro', texto: 'Não lido' },
};

const iniciais = (nome: string) =>
  nome
    .split(' ')
    .filter(Boolean)
    .filter((_, i, a) => i === 0 || i === a.length - 1)
    .map((p) => p[0]?.toUpperCase())
    .join('');

const s = {
  grade: { display: 'grid', gridTemplateColumns: 'minmax(280px, 380px) 1fr', gap: tokensUi.espaco.lg, alignItems: 'start' } as CSSProperties,
  kpis: { display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(170px, 1fr))', gap: tokensUi.espaco.md, marginBottom: tokensUi.espaco.lg } as CSSProperties,
  filtros: { display: 'flex', flexWrap: 'wrap', gap: tokensUi.espaco.sm, alignItems: 'center', marginBottom: tokensUi.espaco.md } as CSSProperties,
  item: (sel: boolean): CSSProperties => ({
    display: 'flex',
    gap: tokensUi.espaco.sm,
    alignItems: 'flex-start',
    padding: `${tokensUi.espaco.md} ${tokensUi.espaco.md}`,
    borderBottom: tokensUi.bordaSuave,
    cursor: 'pointer',
    background: sel ? tokensUi.status.alerta.fundo : undefined,
    boxShadow: sel ? `inset 3px 0 0 ${designTokens.colorPrimary}` : undefined,
  }),
  lista: {
    background: designTokens.colorSurface, border: tokensUi.bordaSuave, borderRadius: tokensUi.raio.lg,
    boxShadow: designTokens.cardShadow, overflow: 'hidden',
  } as CSSProperties,
  avatar: {
    width: 32, height: 32, borderRadius: '50%', flex: 'none', display: 'grid', placeItems: 'center',
    fontSize: 12, fontWeight: 700, background: tokensUi.status.neutro.fundo, color: tokensUi.status.neutro.tinta,
  } as CSSProperties,
  mono: { fontFamily: "'Roboto Mono', ui-monospace, monospace", fontSize: 12 } as CSSProperties,
  previa: {
    border: tokensUi.bordaSuave, borderRadius: tokensUi.raio.md, background: designTokens.colorPageBackground,
    minHeight: 320, display: 'grid', placeItems: 'center', overflow: 'hidden',
  } as CSSProperties,
  faixaLote: {
    display: 'flex', alignItems: 'center', gap: tokensUi.espaco.md, padding: `${tokensUi.espaco.sm} ${tokensUi.espaco.md}`,
    background: designTokens.colorPrimary, color: designTokens.colorWhite, borderRadius: tokensUi.raio.md, marginBottom: tokensUi.espaco.md,
  } as CSSProperties,
  check: (ok: boolean | null | undefined): CSSProperties => ({
    color: ok === false ? tokensUi.status.atencao.tinta : ok ? tokensUi.status.ok.tinta : designTokens.colorNeutralMedium,
    fontWeight: 700, width: 16, display: 'inline-block',
  }),
};

export function CertificadosSemNumeroTab({ aoMudarResumo }: { aoMudarResumo?: () => void }) {
  const navigate = useNavigate();
  const [searchParams, setSearchParams] = useSearchParams();
  const pode = usePodeNaObra();
  const sucessoToast = useSucessoToast();
  const { confirmar, dialogElement } = useConfirmar();

  const [obras, setObras] = useState<Obra[]>([]);
  const [obraId, setObraId] = useState('');
  const [soNr6, setSoNr6] = useState(false);
  const [busca, setBusca] = useState('');
  const [sub, setSub] = useState<Sub>('conferir');
  const [dados, setDados] = useState<CertificadosSemNumero | null>(null);
  const [erro, setErro] = useState<string | null>(null);
  const [selId, setSelId] = useState<string | null>(null);
  const [marcados, setMarcados] = useState<Set<string>>(new Set());
  const [numeros, setNumeros] = useState<Record<string, string>>({});
  const [lendo, setLendo] = useState<{ atual: number; total: number } | null>(null);
  const [salvando, setSalvando] = useState(false);
  const pararLeitura = useRef(false);

  const podeEditar = pode('treinamento:editar');

  const carregar = useCallback(async () => {
    try {
      setErro(null);
      setDados(await api.treinamentos.certificadosSemNumero(obraId || undefined));
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Não foi possível carregar os certificados.');
    }
  }, [obraId]);

  useEffect(() => {
    api.obras.listar().then(setObras).catch(() => setObras([]));
  }, []);
  useEffect(() => {
    void carregar();
  }, [carregar]);

  const filtrar = useCallback(
    (lista: CertificadoSemNumero[]) => {
      const termo = busca.trim().toLowerCase();
      return lista.filter((c) => (!soNr6 || c.atendeNr6) && (!termo || c.trabalhadorNome.toLowerCase().includes(termo)));
    },
    [busca, soNr6],
  );

  const conferir = useMemo(() => filtrar(dados?.pendentes.filter((c) => c.temArquivo) ?? []), [dados, filtrar]);
  const semArquivo = useMemo(() => filtrar(dados?.pendentes.filter((c) => !c.temArquivo) ?? []), [dados, filtrar]);
  const concluidos = useMemo(() => filtrar(dados?.concluidos ?? []), [dados, filtrar]);
  const naoLidos = conferir.filter((c) => ['nao-lido', 'falhou'].includes(nivelDe(c)));
  const confiaveis = conferir.filter((c) => nivelDe(c) === 'confiavel');
  const contar = (n: Nivel) => conferir.filter((c) => nivelDe(c) === n).length;

  const selecionado = conferir.find((c) => c.treinamentoId === selId) ?? conferir[0] ?? null;

  const numeroDe = (c: CertificadoSemNumero) => numeros[c.treinamentoId] ?? c.leitura?.numeroLido ?? '';

  const atualizarLeitura = (id: string, leitura: LeituraNumeroCertificado | undefined) =>
    setDados((d) => (d ? { ...d, pendentes: d.pendentes.map((c) => (c.treinamentoId === id ? { ...c, leitura: leitura ?? c.leitura } : c)) } : d));

  // "Ler com IA": um certificado por vez, mostrando o progresso (cada leitura leva alguns segundos).
  const lerComIa = useCallback(
    async (alvos: CertificadoSemNumero[]) => {
      if (alvos.length === 0) return;
      pararLeitura.current = false;
      setErro(null);
      let falhas = 0;
      for (let i = 0; i < alvos.length && !pararLeitura.current; i++) {
        setLendo({ atual: i + 1, total: alvos.length });
        try {
          const leitura = await api.treinamentos.lerNumeroCertificado(alvos[i].treinamentoId);
          atualizarLeitura(alvos[i].treinamentoId, leitura);
        } catch {
          falhas++;
        }
      }
      setLendo(null);
      if (falhas > 0) setErro(`A IA não conseguiu ler ${falhas} certificado(s). Tente de novo em alguns minutos.`);
      aoMudarResumo?.();
    },
    [aoMudarResumo],
  );

  // Vindo do botão "Ler com IA" do aviso (?ler=1): começa a leitura assim que a lista chega.
  useEffect(() => {
    if (searchParams.get('ler') !== '1' || !dados || lendo) return;
    setSearchParams(
      (p) => {
        const novo = new URLSearchParams(p);
        novo.delete('ler');
        return novo;
      },
      { replace: true },
    );
    if (podeEditar) void lerComIa(dados.pendentes.filter((c) => c.temArquivo && ['nao-lido', 'falhou'].includes(nivelDe(c))));
  }, [searchParams, setSearchParams, dados, lendo, lerComIa, podeEditar]);

  const confirmarNumeros = async (itens: { treinamentoId: string; numero: string }[]) => {
    if (itens.length === 0) return;
    setSalvando(true);
    setErro(null);
    try {
      const { gravados } = await api.treinamentos.confirmarNumerosCertificado(itens);
      sucessoToast(gravados === 1 ? 'Número gravado no certificado.' : `${gravados} números gravados.`);
      setMarcados(new Set());
      const proximo = conferir.find((c) => !itens.some((i) => i.treinamentoId === c.treinamentoId));
      setSelId(proximo?.treinamentoId ?? null);
      await carregar();
      aoMudarResumo?.();
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Não foi possível gravar o número.');
    } finally {
      setSalvando(false);
    }
  };

  const deixarSemNumero = async (c: CertificadoSemNumero) => {
    const ok = await confirmar({
      titulo: 'Deixar sem número?',
      mensagem: `O certificado de ${c.trabalhadorNome} (${c.cursoNome}) sai desta lista e continua sem número. Fica registrado quem decidiu.`,
      rotuloConfirmar: 'Deixar sem número',
    });
    if (!ok) return;
    try {
      await api.treinamentos.deixarCertificadoSemNumero(c.treinamentoId);
      await carregar();
      aoMudarResumo?.();
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Não foi possível registrar.');
    }
  };

  const alternarReleitura = async (ligada: boolean) => {
    setDados((d) => (d ? { ...d, releituraAutomatica: ligada } : d));
    try {
      await api.treinamentos.definirReleituraAutomatica(ligada);
    } catch (e) {
      setDados((d) => (d ? { ...d, releituraAutomatica: !ligada } : d));
      setErro(e instanceof Error ? e.message : 'Não foi possível salvar.');
    }
  };

  if (!dados && !erro) return <Carregando />;

  return (
    <div>
      {dialogElement}
      <div style={{ display: 'flex', flexWrap: 'wrap', gap: tokensUi.espaco.md, justifyContent: 'space-between', alignItems: 'flex-end', marginBottom: tokensUi.espaco.md }}>
        <div>
          <Text as="h2" size={500} weight="bold" block>
            Conferir números lidos pela IA
          </Text>
          <Text size={300} style={{ color: designTokens.colorNeutralMedium }}>
            Nada é gravado sem você confirmar. Cada confirmação registra quem conferiu e quando.
          </Text>
        </div>
        {dados && (
          <Switch
            checked={dados.releituraAutomatica}
            disabled={!podeEditar}
            onChange={(_, d) => void alternarReleitura(d.checked)}
            label="Reler sozinho todo certificado novo anexado sem número"
          />
        )}
      </div>

      {erro && <FeedbackInline tom="erro" aoFechar={() => setErro(null)}>{erro}</FeedbackInline>}

      <div style={s.kpis}>
        <KpiCard tom="ok" valor={contar('confiavel')} rotulo="Leitura confiável: nome e curso conferem" indice={0} />
        <KpiCard tom="atencao" valor={contar('atencao')} rotulo="Conferir com atenção" indice={1} />
        <KpiCard tom="alerta" valor={contar('sem-numero')} rotulo="IA não achou número no arquivo" indice={2} />
        <KpiCard tom="neutro" valor={semArquivo.length} rotulo="Sem arquivo: anexar ou digitar" indice={3} onClick={() => setSub('sem-arquivo')} />
      </div>

      {lendo ? (
        <Card>
          <div style={{ display: 'flex', alignItems: 'center', gap: tokensUi.espaco.md }}>
            <Sparkle20Regular />
            <div style={{ flex: 1 }}>
              <Text weight="semibold">
                Lendo com IA: {lendo.atual} de {lendo.total}
              </Text>
              <BarraProgresso percentual={Math.round(((lendo.atual - 1) / lendo.total) * 100)} tom="info" aria-label="Progresso da leitura" />
            </div>
            <Button onClick={() => (pararLeitura.current = true)}>Parar</Button>
          </div>
        </Card>
      ) : (
        naoLidos.length > 0 &&
        podeEditar && (
          <div style={{ ...s.filtros, background: tokensUi.status.info.fundo, padding: tokensUi.espaco.md, borderRadius: tokensUi.raio.md }}>
            <Text>
              {naoLidos.length === 1 ? '1 certificado com arquivo ainda não foi lido.' : `${naoLidos.length} certificados com arquivo ainda não foram lidos.`}
            </Text>
            <Button appearance="primary" icon={<Sparkle20Regular />} onClick={() => void lerComIa(naoLidos)} style={{ marginLeft: 'auto' }}>
              Ler com IA ({naoLidos.length})
            </Button>
          </div>
        )
      )}

      <Abas
        nivel="interno"
        valor={sub}
        aoMudar={setSub}
        aria-label="Certificados sem número"
        abas={[
          { valor: 'conferir', rotulo: `Para conferir (${conferir.length})` },
          { valor: 'sem-arquivo', rotulo: `Sem arquivo (${semArquivo.length})` },
          { valor: 'concluidos', rotulo: `Concluídos (${concluidos.length})` },
        ]}
      />

      <div style={s.filtros}>
        <Select value={obraId} onChange={(_, d) => setObraId(d.value)} aria-label="Obra">
          <option value="">Todas as obras</option>
          {obras.map((o) => (
            <option key={o.id} value={o.id}>
              {o.nome}
            </option>
          ))}
        </Select>
        <Select value={soNr6 ? 'nr6' : ''} onChange={(_, d) => setSoNr6(d.value === 'nr6')} aria-label="Curso">
          <option value="">Todos os cursos</option>
          <option value="nr6">Só NR-06 (vai para a Ficha de EPI)</option>
        </Select>
        <Input contentBefore={<Search20Regular />} placeholder="Buscar trabalhador" value={busca} onChange={(_, d) => setBusca(d.value)} />
        {sub === 'conferir' && podeEditar && confiaveis.length > 0 && (
          <Button style={{ marginLeft: 'auto' }} onClick={() => setMarcados(new Set(confiaveis.map((c) => c.treinamentoId)))}>
            Selecionar os confiáveis ({confiaveis.length})
          </Button>
        )}
      </div>

      {sub === 'conferir' && (
        <>
          {marcados.size > 0 && (
            <div style={s.faixaLote}>
              <Text weight="bold" style={{ color: 'inherit' }}>
                {marcados.size} selecionado(s)
              </Text>
              <span style={{ marginLeft: 'auto', display: 'flex', gap: tokensUi.espaco.sm }}>
                <Button onClick={() => setMarcados(new Set())}>Limpar</Button>
                <Button
                  appearance="primary"
                  icon={<Checkmark20Regular />}
                  disabled={salvando}
                  onClick={() =>
                    void confirmarNumeros(
                      conferir.filter((c) => marcados.has(c.treinamentoId)).map((c) => ({ treinamentoId: c.treinamentoId, numero: numeroDe(c) })),
                    )
                  }
                >
                  Confirmar selecionados
                </Button>
              </span>
            </div>
          )}
          {conferir.length === 0 ? (
            <EstadoVazio titulo="Nada para conferir" descricao="Todos os certificados com arquivo já têm número." />
          ) : (
            <div style={s.grade}>
              <div style={s.lista}>
                {conferir.map((c) => {
                  const nivel = nivelDe(c);
                  return (
                    <div key={c.treinamentoId} style={s.item(c.treinamentoId === selecionado?.treinamentoId)} onClick={() => setSelId(c.treinamentoId)}>
                      {nivel === 'confiavel' && podeEditar ? (
                        <Checkbox
                          checked={marcados.has(c.treinamentoId)}
                          onClick={(e) => e.stopPropagation()}
                          onChange={(_, d) =>
                            setMarcados((m) => {
                              const n = new Set(m);
                              if (d.checked) n.add(c.treinamentoId);
                              else n.delete(c.treinamentoId);
                              return n;
                            })
                          }
                          aria-label={`Selecionar ${c.trabalhadorNome}`}
                        />
                      ) : (
                        <span style={{ width: 32 }} />
                      )}
                      <span style={s.avatar}>{iniciais(c.trabalhadorNome)}</span>
                      <div style={{ flex: 1 }}>
                        <Text weight="semibold" block>
                          {c.trabalhadorNome}
                        </Text>
                        <Text size={200} style={{ color: designTokens.colorNeutralMedium }}>
                          {c.cursoNome} · {dataBr(c.dataRealizacao)}
                        </Text>
                      </div>
                      <div style={{ display: 'flex', flexDirection: 'column', alignItems: 'flex-end', gap: 4 }}>
                        <StatusChip tom={chipNivel[nivel].tom}>{chipNivel[nivel].texto}</StatusChip>
                        {c.leitura?.numeroLido && <span style={{ ...s.mono, whiteSpace: 'nowrap' }}>{c.leitura.numeroLido}</span>}
                      </div>
                    </div>
                  );
                })}
              </div>
              {selecionado && (
                <DetalheCertificado
                  key={selecionado.treinamentoId}
                  c={selecionado}
                  numero={numeroDe(selecionado)}
                  aoMudarNumero={(v) => setNumeros((n) => ({ ...n, [selecionado.treinamentoId]: v }))}
                  podeEditar={podeEditar}
                  ocupado={salvando || !!lendo}
                  aoConfirmar={() => void confirmarNumeros([{ treinamentoId: selecionado.treinamentoId, numero: numeroDe(selecionado).trim() }])}
                  aoLer={() => void lerComIa([selecionado])}
                  aoDeixarSem={() => void deixarSemNumero(selecionado)}
                  aoPular={() => {
                    const i = conferir.findIndex((x) => x.treinamentoId === selecionado.treinamentoId);
                    setSelId(conferir[(i + 1) % conferir.length].treinamentoId);
                  }}
                />
              )}
            </div>
          )}
        </>
      )}

      {sub === 'sem-arquivo' && (
        <SemArquivo
          lista={semArquivo}
          numeros={numeros}
          aoMudarNumero={(id, v) => setNumeros((n) => ({ ...n, [id]: v }))}
          podeEditar={podeEditar}
          ocupado={salvando}
          aoSalvar={(c) => void confirmarNumeros([{ treinamentoId: c.treinamentoId, numero: (numeros[c.treinamentoId] ?? '').trim() }])}
          aoDeixarSem={(c) => void deixarSemNumero(c)}
          aoAbrirPerfil={(c) => navigate(`/pessoas/${c.trabalhadorId}?aba=treinamentos`)}
        />
      )}

      {sub === 'concluidos' && <Concluidos lista={concluidos} />}
    </div>
  );
}

function DetalheCertificado({
  c,
  numero,
  aoMudarNumero,
  podeEditar,
  ocupado,
  aoConfirmar,
  aoLer,
  aoDeixarSem,
  aoPular,
}: {
  c: CertificadoSemNumero;
  numero: string;
  aoMudarNumero: (v: string) => void;
  podeEditar: boolean;
  ocupado: boolean;
  aoConfirmar: () => void;
  aoLer: () => void;
  aoDeixarSem: () => void;
  aoPular: () => void;
}) {
  const [url, setUrl] = useState<string | null>(null);
  const [erroArquivo, setErroArquivo] = useState(false);
  const l = c.leitura;
  const nivel = nivelDe(c);
  const ehPdf = c.arquivoContentType === 'application/pdf';

  useEffect(() => {
    let ativo = true;
    let criada: string | null = null;
    api.treinamentos
      .baixarArquivoCertificado(c.treinamentoId)
      .then((blob) => {
        if (!ativo) return;
        criada = URL.createObjectURL(blob);
        setUrl(criada);
      })
      .catch(() => ativo && setErroArquivo(true));
    return () => {
      ativo = false;
      if (criada) URL.revokeObjectURL(criada);
    };
  }, [c.treinamentoId]);

  const linhaCheck = (ok: boolean | null | undefined, texto: string, faltou: string) => (
    <li style={{ display: 'flex', gap: tokensUi.espaco.sm, alignItems: 'flex-start' }}>
      <span style={s.check(ok)}>{ok === false ? '!' : ok ? '✓' : '–'}</span>
      <Text size={300}>{ok == null ? faltou : texto}</Text>
    </li>
  );

  return (
    <Card>
      <Text as="h3" size={400} weight="bold" block>
        {c.trabalhadorNome}
      </Text>
      <Text size={200} style={{ color: designTokens.colorNeutralMedium }} block>
        {c.cursoNome} · realizado em {dataBr(c.dataRealizacao)} · {origemRotulo[c.origem]} · {c.obraNome}
      </Text>

      <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(260px, 1fr))', gap: tokensUi.espaco.lg, marginTop: tokensUi.espaco.md }}>
        <div>
          <div style={s.previa}>
            {erroArquivo ? (
              <Text>Não foi possível abrir o arquivo.</Text>
            ) : !url ? (
              <Carregando />
            ) : ehPdf ? (
              <iframe title={`Certificado de ${c.trabalhadorNome}`} src={url} style={{ width: '100%', height: 420, border: 0 }} />
            ) : (
              <img src={url} alt={`Certificado de ${c.trabalhadorNome}`} style={{ maxWidth: '100%', maxHeight: 420, objectFit: 'contain' }} />
            )}
          </div>
          {url && (
            <Button appearance="subtle" icon={<Open20Regular />} onClick={() => window.open(url, '_blank')} style={{ marginTop: tokensUi.espaco.xs }}>
              Ampliar
            </Button>
          )}
        </div>

        <div style={{ border: tokensUi.bordaSuave, borderRadius: tokensUi.raio.md, padding: tokensUi.espaco.md }}>
          {nivel === 'nao-lido' || nivel === 'falhou' ? (
            <>
              <Text size={200} weight="bold" style={{ textTransform: 'uppercase', color: designTokens.colorNeutralMedium }} block>
                Leitura da IA
              </Text>
              <Text block style={{ margin: `${tokensUi.espaco.sm} 0` }}>
                {nivel === 'falhou' ? l?.mensagem ?? 'A IA não conseguiu ler este arquivo.' : 'Este certificado ainda não foi lido pela IA.'}
              </Text>
              {podeEditar && (
                <Button appearance="primary" icon={<Sparkle20Regular />} disabled={ocupado} onClick={aoLer}>
                  Ler com IA
                </Button>
              )}
            </>
          ) : (
            <>
              <Text size={200} weight="bold" style={{ textTransform: 'uppercase', color: designTokens.colorNeutralMedium }} block>
                {nivel === 'sem-numero' ? 'Leitura da IA' : 'Número que a IA leu'}
              </Text>
              {nivel === 'sem-numero' && (
                <Text block style={{ margin: `${tokensUi.espaco.sm} 0`, color: tokensUi.status.alerta.tinta, fontWeight: 600 }}>
                  {l?.mensagem}
                </Text>
              )}
              <Input
                value={numero}
                onChange={(_, d) => aoMudarNumero(d.value)}
                placeholder={nivel === 'sem-numero' ? 'Digite o número, se souber' : undefined}
                disabled={!podeEditar}
                style={{ width: '100%', marginTop: tokensUi.espaco.sm, ...s.mono, fontSize: 16 }}
                aria-label="Número do certificado"
              />
              {nivel !== 'sem-numero' && <ul style={{ listStyle: 'none', padding: 0, margin: `${tokensUi.espaco.md} 0`, display: 'grid', gap: 6 }}>
                {linhaCheck(l?.nomeConfere, 'Nome no arquivo confere com o cadastro', 'Nome não aparece no arquivo')}
                {linhaCheck(l?.cursoConfere, 'Curso confere', 'Curso não aparece no arquivo')}
                {linhaCheck(l?.dataConfere, 'Data confere', 'Data não aparece no arquivo')}
              </ul>}
              {nivel === 'atencao' && l?.mensagem && (
                <Text size={300} block style={{ color: tokensUi.status.atencao.tinta, marginBottom: tokensUi.espaco.sm }}>
                  {l.mensagem}
                </Text>
              )}
              {podeEditar && (
                <div style={{ display: 'flex', flexWrap: 'wrap', gap: tokensUi.espaco.sm, marginTop: tokensUi.espaco.sm }}>
                  <Button appearance="primary" icon={<Checkmark20Regular />} disabled={ocupado || !numero.trim()} onClick={aoConfirmar}>
                    {nivel === 'sem-numero' ? 'Salvar número' : 'Confirmar número'}
                  </Button>
                  <Button onClick={aoPular} disabled={ocupado}>
                    Pular
                  </Button>
                  <Button appearance="subtle" onClick={aoLer} disabled={ocupado}>
                    Ler de novo
                  </Button>
                  {nivel === 'sem-numero' && (
                    <Button appearance="subtle" onClick={aoDeixarSem} disabled={ocupado}>
                      Deixar sem número
                    </Button>
                  )}
                </div>
              )}
            </>
          )}
          <div style={{ marginTop: tokensUi.espaco.md, paddingTop: tokensUi.espaco.sm, borderTop: `1px dashed ${designTokens.colorCardBorder}` }}>
            <Text size={200} style={{ color: designTokens.colorNeutralMedium }} block>
              {l ? `Lido pela IA em ${dataHoraBr(l.lidoEmUtc)}` : 'Ainda não lido'}
              {c.arquivoAnexadoEmUtc &&
                ` · arquivo anexado${c.arquivoAnexadoPorNome ? ` por ${c.arquivoAnexadoPorNome}` : ''} em ${dataBr(c.arquivoAnexadoEmUtc)}`}
            </Text>
            {c.atendeNr6 && (
              <Text size={200} weight="bold" style={{ color: designTokens.colorPrimary }} block>
                Vai para a cláusula 2 da Ficha de EPI
              </Text>
            )}
          </div>
        </div>
      </div>
    </Card>
  );
}

function SemArquivo({
  lista,
  numeros,
  aoMudarNumero,
  podeEditar,
  ocupado,
  aoSalvar,
  aoDeixarSem,
  aoAbrirPerfil,
}: {
  lista: CertificadoSemNumero[];
  numeros: Record<string, string>;
  aoMudarNumero: (id: string, v: string) => void;
  podeEditar: boolean;
  ocupado: boolean;
  aoSalvar: (c: CertificadoSemNumero) => void;
  aoDeixarSem: (c: CertificadoSemNumero) => void;
  aoAbrirPerfil: (c: CertificadoSemNumero) => void;
}) {
  const colunas: Coluna<CertificadoSemNumero>[] = [
    { chave: 'trabalhador', rotulo: 'Trabalhador', render: (c) => c.trabalhadorNome },
    { chave: 'curso', rotulo: 'Curso', render: (c) => c.cursoNome },
    { chave: 'data', rotulo: 'Realizado em', render: (c) => dataBr(c.dataRealizacao) },
    { chave: 'origem', rotulo: 'Origem', render: (c) => <StatusChip tom="neutro">{origemRotulo[c.origem]}</StatusChip> },
    {
      chave: 'numero',
      rotulo: 'Número',
      render: (c) =>
        podeEditar ? (
          <Input
            size="small"
            value={numeros[c.treinamentoId] ?? ''}
            onChange={(_, d) => aoMudarNumero(c.treinamentoId, d.value)}
            placeholder="Digitar número"
            aria-label={`Número do certificado de ${c.trabalhadorNome}`}
          />
        ) : (
          '—'
        ),
    },
  ];
  return (
    <>
      <Text size={300} block style={{ color: designTokens.colorNeutralMedium, marginBottom: tokensUi.espaco.sm }}>
        Sem arquivo anexado a IA não tem o que ler. Anexe o certificado no perfil do trabalhador ou digite o número.
      </Text>
      <DataTable
        colunas={colunas}
        linhas={lista}
        chaveLinha={(c) => c.treinamentoId}
        vazio={{ titulo: 'Nenhum certificado sem arquivo', descricao: 'Todos os certificados sem número têm arquivo anexado.' }}
        acoesLinha={(c) => (
          <span style={{ display: 'flex', gap: 4 }}>
            {podeEditar && (
              <Button size="small" appearance="primary" disabled={ocupado || !(numeros[c.treinamentoId] ?? '').trim()} onClick={() => aoSalvar(c)}>
                Salvar
              </Button>
            )}
            <Button size="small" onClick={() => aoAbrirPerfil(c)}>
              Anexar no perfil
            </Button>
            {podeEditar && (
              <Button size="small" appearance="subtle" onClick={() => aoDeixarSem(c)}>
                Deixar sem número
              </Button>
            )}
          </span>
        )}
        aria-label="Certificados sem arquivo"
      />
    </>
  );
}

function Concluidos({ lista }: { lista: CertificadoSemNumero[] }) {
  const colunas: Coluna<CertificadoSemNumero>[] = [
    { chave: 'trabalhador', rotulo: 'Trabalhador', render: (c) => c.trabalhadorNome },
    { chave: 'curso', rotulo: 'Curso', render: (c) => c.cursoNome },
    {
      chave: 'numero',
      rotulo: 'Número',
      render: (c) => (c.leitura?.numeroConfirmado ? <span style={s.mono}>{c.leitura.numeroConfirmado}</span> : '—'),
    },
    {
      chave: 'situacao',
      rotulo: 'Situação',
      render: (c) =>
        c.leitura?.situacao === 'confirmado' ? (
          <StatusChip tom="ok">Número confirmado</StatusChip>
        ) : (
          <StatusChip tom="neutro">Deixado sem número</StatusChip>
        ),
    },
    {
      chave: 'quem',
      rotulo: 'Quem e quando',
      render: (c) => `${c.leitura?.confirmadoPorNome ?? 'Usuário não identificado'} · ${dataHoraBr(c.leitura?.confirmadoEmUtc)}`,
    },
  ];
  return (
    <DataTable
      colunas={colunas}
      linhas={lista}
      chaveLinha={(c) => c.treinamentoId}
      vazio={{ titulo: 'Nada concluído ainda', descricao: 'Os números confirmados aparecem aqui.' }}
      aria-label="Certificados concluídos"
    />
  );
}
