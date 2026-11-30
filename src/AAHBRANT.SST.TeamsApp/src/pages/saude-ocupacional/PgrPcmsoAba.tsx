import { useCallback, useEffect, useRef, useState, type ReactNode } from 'react';
import {
  Button,
  Card,
  DataTable,
  Dialog,
  DialogActions,
  DialogBody,
  DialogContent,
  DialogSurface,
  DialogTitle,
  FeedbackInline,
  Field,
  Input,
  StatusChip,
  Text,
  Textarea,
  tokensUi,
  type Coluna,
  type Tom,
} from '@ui';
import {
  api,
  type DivergenciaPcmso,
  type ImpactoPcmso,
  type ImpactoPcmsoObra,
  type MudancaCriticaPcmso,
  type MudancaFuncaoPcmso,
  type MudancaRiscoPcmso,
} from '../../lib/api';
import { useNavigate } from 'react-router-dom';

// Aba "PGR × PCMSO" do PCMSO (30/11/2026). Tudo que relaciona PGR e PCMSO num lugar só, sem repetir item:
// (1) mudanças desde a última revisão do PGR, com o parecer da IA, e (2) situação hoje, só com o que não aparece
// nas mudanças. A pendência fecha com uma nova revisão do PCMSO ou com a confirmação "sem impacto" do engenheiro;
// o parecer da IA nunca fecha sozinho.

export const rotuloNivel: Record<number, string> = { 1: 'Trivial', 2: 'Baixo', 3: 'Moderado', 4: 'Alto', 5: 'Crítico' };
const ghe = (n: number) => `GHE ${String(n).padStart(2, '0')}`;
const dataBr = (iso?: string | null) => (iso ? new Date(iso).toLocaleDateString('pt-BR') : '—');
const revisao = (i: ImpactoPcmso) => (i.numeroRevisaoPgr != null ? `revisão ${String(i.numeroRevisaoPgr).padStart(2, '0')}` : 'nova revisão');

export function textoMudancas(i: ImpactoPcmso): string {
  return `${i.quantidadeMudancas} ${i.quantidadeMudancas === 1 ? 'item' : 'itens'}`;
}

// Carrega a aba e, enquanto a revisão pendente ainda não tem parecer da IA (gerado em segundo plano), confere de novo
// a cada 10 s por até 3 minutos.
export function useImpactoPgr(obraId?: string | null) {
  const [dados, setDados] = useState<ImpactoPcmsoObra | null>(null);
  const [erro, setErro] = useState<string | null>(null);
  const tentativas = useRef(0);

  const carregar = useCallback(async () => {
    if (!obraId) return;
    try {
      setDados(await api.escopoPcmso.impactoPgr(obraId));
      setErro(null);
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Não foi possível carregar a comparação com o PGR.');
    }
  }, [obraId]);

  useEffect(() => {
    tentativas.current = 0;
    void carregar();
  }, [carregar]);

  const aguardandoParecer = dados?.impacto?.situacao === 2 && !dados.impacto.parecerIa && !dados.impacto.parecerIaFalhou;
  useEffect(() => {
    if (!aguardandoParecer || tentativas.current >= 18) return;
    const t = setTimeout(() => {
      tentativas.current += 1;
      void carregar();
    }, 10_000);
    return () => clearTimeout(t);
  }, [aguardandoParecer, dados, carregar]);

  return { dados, erro, carregar };
}

const estiloFaixa = (tom: 'laranja' | 'verde') => ({
  display: 'flex',
  flexWrap: 'wrap' as const,
  gap: 16,
  alignItems: 'flex-start',
  justifyContent: 'space-between',
  padding: '14px 16px',
  marginBottom: 16,
  borderRadius: 10,
  border: `1px solid ${tom === 'laranja' ? '#fdba74' : '#86efac'}`,
  borderLeft: `5px solid ${tom === 'laranja' ? '#c2410c' : '#16a34a'}`,
  background: tom === 'laranja' ? '#fff7ed' : '#f0fdf4',
});

// Faixa no topo do PCMSO enquanto a revisão do PGR está pendente.
export function FaixaRevisaoPendente({ impacto, podeConfirmar, aoEnviar, aoAnexar, aoConfirmar }: {
  impacto: ImpactoPcmso;
  podeConfirmar: boolean;
  aoEnviar: () => void;
  aoAnexar: () => void;
  aoConfirmar: () => void;
}) {
  const iaSugereSemImpacto = impacto.parecerIa === 2;
  const confirmar = podeConfirmar && (
    <Button appearance={iaSugereSemImpacto ? 'primary' : 'secondary'} onClick={aoConfirmar}>
      {iaSugereSemImpacto ? 'Confirmar sem impacto' : 'Marcar sem impacto'}
    </Button>
  );
  return (
    <div style={estiloFaixa(iaSugereSemImpacto ? 'verde' : 'laranja')} role="status">
      <div style={{ flex: '1 1 320px' }}>
        <Text weight="semibold" size={400} style={{ display: 'block', color: iaSugereSemImpacto ? '#166534' : '#9a3412', marginBottom: 4 }}>
          {iaSugereSemImpacto ? 'A IA sugere que esta revisão do PGR não afeta o PCMSO' : 'O PGR mudou depois da última revisão deste PCMSO'}
        </Text>
        <Text size={300} style={{ display: 'block', color: iaSugereSemImpacto ? '#14532d' : '#7c2d12' }}>
          A {revisao(impacto)} do PGR, de {dataBr(impacto.dataRevisaoPgrUtc)}{impacto.revisadoPorNome ? ` (${impacto.revisadoPorNome})` : ''}, mudou{' '}
          <b>{textoMudancas(impacto)}</b> que entram no PCMSO.{' '}
          {iaSugereSemImpacto
            ? 'Pelo parecer da IA, as mudanças já estão cobertas pelo quadro de exames atual. Falta o Engenheiro de Segurança confirmar.'
            : 'O PCMSO precisa ser revisado para acompanhar o PGR (NR-07). Exames e periodicidade continuam sendo decisão do médico.'}
        </Text>
      </div>
      <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
        {iaSugereSemImpacto && confirmar}
        <Button appearance={iaSugereSemImpacto ? 'secondary' : 'primary'} onClick={aoEnviar}>Enviar mudanças ao médico</Button>
        <Button onClick={aoAnexar}>Anexar nova revisão do PCMSO</Button>
        {!iaSugereSemImpacto && confirmar}
      </div>
    </div>
  );
}

function SelecaoIa() {
  return (
    <span
      aria-hidden
      style={{
        width: 30, height: 30, borderRadius: 8, display: 'inline-grid', placeItems: 'center', flex: 'none',
        background: 'linear-gradient(135deg,#0f766e,#10b981)', color: '#fff', fontWeight: 800, fontSize: 12,
        boxShadow: '0 0 10px rgba(16,185,129,.45)',
      }}
    >
      IA
    </span>
  );
}

function CartaoParecerIa({ impacto, aoGerar, gerando }: { impacto: ImpactoPcmso; aoGerar: () => void; gerando: boolean }) {
  const pendente = impacto.situacao === 2;
  const selo = impacto.parecerIa === 1
    ? <StatusChip tom="alerta">Precisa revisar o PCMSO</StatusChip>
    : impacto.parecerIa === 2
      ? <StatusChip tom="ok">Sem impacto provável</StatusChip>
      : null;
  return (
    <div style={{ background: 'var(--colorNeutralBackground1)', border: `1px solid ${tokensUi.bordaSuave}`, borderRadius: 10, marginBottom: 16, overflow: 'hidden' }}>
      <div style={{ display: 'flex', alignItems: 'center', gap: 10, flexWrap: 'wrap', padding: '12px 16px', borderBottom: `1px solid ${tokensUi.bordaSuave}` }}>
        <SelecaoIa />
        <Text weight="semibold" size={400}>Parecer da IA</Text>
        {selo}
        {impacto.parecerIaGeradoEmUtc && (
          <Text size={200} style={{ marginLeft: 'auto', color: 'var(--colorNeutralForeground3)' }}>
            Gerado em {new Date(impacto.parecerIaGeradoEmUtc).toLocaleString('pt-BR', { dateStyle: 'short', timeStyle: 'short' })}
          </Text>
        )}
      </div>
      <div style={{ padding: '12px 16px' }}>
        {impacto.parecerIaTexto ? (
          <Text size={300} style={{ display: 'block', whiteSpace: 'pre-line', lineHeight: 1.6 }}>{impacto.parecerIaTexto}</Text>
        ) : impacto.parecerIaFalhou ? (
          <Text size={300}>A IA não conseguiu gerar o parecer. Tente de novo.</Text>
        ) : (
          <Text size={300}>{pendente ? 'A IA está analisando as mudanças com o quadro de exames atual…' : 'Sem parecer da IA para esta revisão.'}</Text>
        )}
      </div>
      <div style={{ display: 'flex', gap: 12, alignItems: 'center', justifyContent: 'space-between', flexWrap: 'wrap', padding: '10px 16px', background: 'var(--colorNeutralBackground2)', borderTop: `1px solid ${tokensUi.bordaSuave}` }}>
        <Text size={200} style={{ color: 'var(--colorNeutralForeground3)' }}>
          A IA não define exames nem periodicidade: só aponta o que o PCMSO atual não cobre. A decisão é do médico.
        </Text>
        {pendente && (
          <Button size="small" onClick={aoGerar} disabled={gerando}>{gerando ? 'Gerando…' : 'Gerar parecer de novo'}</Button>
        )}
      </div>
    </div>
  );
}

function Secao({ numero, titulo, subtitulo }: { numero: number; titulo: string; subtitulo?: ReactNode }) {
  return (
    <div style={{ display: 'flex', gap: 10, alignItems: 'baseline', flexWrap: 'wrap', margin: '20px 0 10px' }}>
      <Text weight="bold" size={300} style={{ color: 'var(--sst-marsala, #670000)', textTransform: 'uppercase', letterSpacing: '.04em' }}>
        {numero} · {titulo}
      </Text>
      {subtitulo && <Text size={200} style={{ color: 'var(--colorNeutralForeground3)' }}>{subtitulo}</Text>}
    </div>
  );
}

const chip = (tom: Tom, texto: string) => <StatusChip tom={tom}>{texto}</StatusChip>;

function TabelasMudancas({ impacto, examesPorFuncao }: { impacto: ImpactoPcmso; examesPorFuncao: Record<string, number> }) {
  const { funcoes, riscos, criticas } = impacto.mudancas;
  const colFuncoes: Coluna<MudancaFuncaoPcmso>[] = [
    { chave: 'tipo', rotulo: 'Mudança', largura: '110px', render: (f) => (f.tipo === 1 ? chip('info', 'Entrou') : chip('alerta', 'Saiu')) },
    {
      chave: 'funcao', rotulo: 'Função', render: (f) => (
        <div>
          <Text weight="semibold">{f.funcao}</Text>
          {(f.riscos.length > 0 || f.criticas.length > 0) && (
            <Text size={200} style={{ display: 'block', color: 'var(--colorNeutralForeground3)' }}>
              {[...f.riscos.slice(0, 5), ...f.criticas].join(' · ')}{f.riscos.length > 5 ? ' …' : ''}
            </Text>
          )}
        </div>
      ),
    },
    { chave: 'ghe', rotulo: 'GHE', render: (f) => f.ghes.map(ghe).join(', ') || '—' },
    {
      chave: 'pcmso', rotulo: 'No PCMSO hoje', render: (f) => {
        const n = examesPorFuncao[f.funcao] ?? 0;
        if (f.tipo === 1 && n === 0) return <Text weight="semibold" style={{ color: '#c2410c' }}>Sem exames definidos</Text>;
        return n > 0 ? `${n} exame(s) definido(s)` : 'Sem exames';
      },
    },
  ];
  const colRiscos: Coluna<MudancaRiscoPcmso>[] = [
    { chave: 'tipo', rotulo: 'Mudança', largura: '110px', render: (r) => (r.tipo === 1 ? chip('info', 'Novo') : r.tipo === 2 ? chip('alerta', 'Retirado') : chip('atencao', 'Nível')) },
    { chave: 'risco', rotulo: 'Risco', render: (r) => (<div><Text weight="semibold">{r.perigo}</Text>{r.tipoAgente && <Text size={200} style={{ display: 'block' }}>{r.tipoAgente}</Text>}</div>) },
    { chave: 'funcoes', rotulo: 'GHE e funções', render: (r) => `${r.ghes.map(ghe).join(', ')}${r.ghes.length ? ' · ' : ''}${r.funcoes.join(', ')}` },
    {
      chave: 'nivel', rotulo: 'Nível', largura: '170px', render: (r) => (r.tipo === 3
        ? <span><s style={{ color: 'var(--colorNeutralForeground3)' }}>{rotuloNivel[r.nivelAntes ?? 0]}</s> → <b>{rotuloNivel[r.nivelDepois ?? 0]}</b></span>
        : r.tipo === 1 ? rotuloNivel[r.nivelDepois ?? 0] : <s style={{ color: 'var(--colorNeutralForeground3)' }}>{rotuloNivel[r.nivelAntes ?? 0]}</s>),
    },
  ];
  const colCriticas: Coluna<MudancaCriticaPcmso>[] = [
    { chave: 'tipo', rotulo: 'Mudança', largura: '110px', render: (c) => (c.tipo === 1 ? chip('info', 'Nova') : chip('alerta', 'Retirada')) },
    { chave: 'atividade', rotulo: 'Atividade', render: (c) => <Text weight="semibold">{c.atividade}</Text> },
    { chave: 'funcoes', rotulo: 'Funções', render: (c) => c.funcoes.join(', ') },
  ];
  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: 16 }}>
      {funcoes.length > 0 && (
        <Card titulo="Funções" subtitulo="A função que entra ou sai traz junto os riscos e as atividades críticas dela.">
          <DataTable aria-label="Funções que mudaram" densidade="compacta" colunas={colFuncoes} linhas={funcoes} chaveLinha={(f) => `${f.tipo}-${f.funcao}`} />
        </Card>
      )}
      {riscos.length > 0 && (
        <Card titulo="Riscos" subtitulo="Só o que muda exame: agente novo, agente retirado ou nível diferente.">
          <DataTable aria-label="Riscos que mudaram" densidade="compacta" colunas={colRiscos} linhas={riscos} chaveLinha={(r) => `${r.tipo}-${r.perigo}-${r.funcoes.join()}`} />
        </Card>
      )}
      {criticas.length > 0 && (
        <Card titulo="Atividades críticas" subtitulo="Pedem aptidão específica no ASO.">
          <DataTable aria-label="Atividades críticas que mudaram" densidade="compacta" colunas={colCriticas} linhas={criticas} chaveLinha={(c) => `${c.tipo}-${c.atividade}`} />
        </Card>
      )}
    </div>
  );
}

const textoDivergencia = (d: DivergenciaPcmso) =>
  d.situacao === 2
    ? `Está no PGR${d.ghesPgr.length ? ` (${d.ghesPgr.map(ghe).join(', ')})` : ''}${d.trabalhadores ? ` e tem ${d.trabalhadores} trabalhador(es) ativo(s)` : ''}, mas não tem exames no PCMSO.`
    : d.situacao === 3
      ? `Tem ${d.examesPcmso} exame(s) no PCMSO, mas não está no PGR vigente. Avaliar com o médico se sai do quadro.`
      : `${d.trabalhadores} trabalhador(es) ativo(s) numa função que não está no PGR nem no PCMSO. Conferir a função no cadastro das pessoas.`;

function SituacaoHoje({ dados }: { dados: ImpactoPcmsoObra }) {
  const totalExames = Object.values(dados.examesPorFuncao).reduce((a, b) => a + b, 0);
  if (!dados.temPgrVigente) return <FeedbackInline tom="info">A obra não tem PGR vigente: não há com o que comparar.</FeedbackInline>;
  // PCMSO só em PDF: listar cada função como "sem exame" seria ruído. Uma linha diz o que falta.
  if (totalExames === 0) {
    return (
      <FeedbackInline tom="aviso">
        O quadro de exames deste PCMSO ainda não está cadastrado no sistema (só o PDF). Use "Ler com IA" na aba PCMSO ou cadastre em "Exames por função" para a comparação funcionar.
      </FeedbackInline>
    );
  }
  if (dados.outrasDivergencias.length === 0) {
    return <FeedbackInline tom="sucesso">PGR e PCMSO batem: as funções do PGR vigente têm exames definidos e todos os trabalhadores ativos estão em funções do PCMSO.</FeedbackInline>;
  }
  const colunas: Coluna<DivergenciaPcmso>[] = [
    { chave: 'o-que', rotulo: 'O que falta', largura: '150px', render: (d) => (d.situacao === 2 ? chip('alerta', 'Sem exame') : d.situacao === 3 ? chip('atencao', 'Fora do PGR') : chip('atencao', 'Fora dos dois')) },
    { chave: 'funcao', rotulo: 'Função', render: (d) => <Text weight="semibold">{d.funcao}</Text> },
    { chave: 'detalhe', rotulo: 'Detalhe', render: textoDivergencia },
  ];
  return (
    <Card titulo="Outras divergências" subtitulo="O que já aparece nas mudanças acima não se repete aqui.">
      <DataTable aria-label="Divergências entre PGR e PCMSO" densidade="compacta" colunas={colunas} linhas={dados.outrasDivergencias} chaveLinha={(d) => `${d.situacao}-${d.funcao}`} />
      <Text size={200} style={{ display: 'block', marginTop: 8 }}>
        PGR e PCMSO usam o mesmo cadastro de funções. Quando duas funções parecem a mesma, corrija no cadastro de funções.
      </Text>
    </Card>
  );
}

const rotuloSituacao: Record<number, string> = {
  1: 'Sem mudança que afete o PCMSO',
  3: 'Confirmada sem impacto',
  4: 'PCMSO revisado',
};

function Historico({ itens }: { itens: ImpactoPcmso[] }) {
  if (itens.length === 0) return null;
  const colunas: Coluna<ImpactoPcmso>[] = [
    { chave: 'rev', rotulo: 'Revisão do PGR', render: (i) => `${revisao(i)} · ${dataBr(i.dataRevisaoPgrUtc)}` },
    { chave: 'sit', rotulo: 'Resultado', render: (i) => rotuloSituacao[i.situacao] ?? '—' },
    {
      chave: 'quem', rotulo: 'Detalhe', render: (i) => (i.situacao === 3
        ? `${i.confirmadoPorNome ?? '—'} em ${dataBr(i.confirmadoEmUtc)}: ${i.justificativa ?? ''}`
        : i.situacao === 4 ? `Fechada pela revisão do PCMSO em ${dataBr(i.resolvidoEmUtc)}` : `${i.quantidadeMudancas} mudança(s)`),
    },
  ];
  return (
    <Card titulo="Revisões do PGR já avaliadas">
      <DataTable aria-label="Revisões do PGR já avaliadas" densidade="compacta" colunas={colunas} linhas={itens} chaveLinha={(i) => i.id} />
    </Card>
  );
}

export function AbaPgrPcmso({ dados, recarregar }: { dados: ImpactoPcmsoObra; recarregar: () => Promise<void> }) {
  const [gerando, setGerando] = useState(false);
  const [erro, setErro] = useState<string | null>(null);
  const impacto = dados.impacto;
  const pendente = impacto?.situacao === 2;

  async function gerarParecer() {
    if (!impacto) return;
    setGerando(true);
    setErro(null);
    try {
      await api.escopoPcmso.gerarParecerIa(impacto.id);
      await recarregar();
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'A IA não conseguiu gerar o parecer.');
    } finally {
      setGerando(false);
    }
  }

  return (
    <div>
      {erro && <FeedbackInline tom="erro" aoFechar={() => setErro(null)}>{erro}</FeedbackInline>}
      <Secao
        numero={1}
        titulo="Mudanças desde a última revisão do PGR"
        subtitulo={impacto ? `${revisao(impacto)} do PGR em ${dataBr(impacto.dataRevisaoPgrUtc)}` : undefined}
      />
      {!impacto ? (
        <FeedbackInline tom="info">Nenhuma revisão do PGR registrada desde que a comparação começou a ser feita.</FeedbackInline>
      ) : !pendente ? (
        <FeedbackInline tom="sucesso">
          {impacto.situacao === 1 && 'A última revisão do PGR não mudou nada que afete o PCMSO.'}
          {impacto.situacao === 3 && `Mudanças da última revisão do PGR confirmadas sem impacto por ${impacto.confirmadoPorNome ?? '—'} em ${dataBr(impacto.confirmadoEmUtc)}.`}
          {impacto.situacao === 4 && `O PCMSO foi revisado depois da última revisão do PGR (${dataBr(impacto.resolvidoEmUtc)}).`}
        </FeedbackInline>
      ) : (
        <>
          <CartaoParecerIa impacto={impacto} aoGerar={() => void gerarParecer()} gerando={gerando} />
          <TabelasMudancas impacto={impacto} examesPorFuncao={dados.examesPorFuncao} />
        </>
      )}

      <Secao numero={2} titulo="Situação hoje" subtitulo="PGR vigente × quadro de exames do PCMSO × trabalhadores ativos da obra" />
      <SituacaoHoje dados={dados} />

      <div style={{ marginTop: 16 }}>
        <Historico itens={dados.historico} />
      </div>
      <Text size={200} style={{ display: 'block', marginTop: 12, color: 'var(--colorNeutralForeground3)' }}>
        Não entram na comparação: medidas de prevenção, EPIs, plano de ação e textos de descrição. Eles não mudam exame.
      </Text>
    </div>
  );
}

// Enviar as mudanças ao médico (e-mail digitado na hora, como no envio do escopo).
export function DialogoEnviarMudancas({ impactoId, medicoNome, aberto, aoFechar, aoEnviar }: {
  impactoId: string;
  medicoNome?: string | null;
  aberto: boolean;
  aoFechar: () => void;
  aoEnviar: (email: string) => void;
}) {
  const [email, setEmail] = useState('');
  const [nome, setNome] = useState(medicoNome ?? '');
  const [mensagem, setMensagem] = useState('');
  const [enviando, setEnviando] = useState(false);
  const [erro, setErro] = useState<string | null>(null);

  async function enviar() {
    setEnviando(true);
    setErro(null);
    try {
      await api.escopoPcmso.enviarMudancas(impactoId, email.trim(), nome.trim(), mensagem.trim());
      aoEnviar(email.trim());
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Falha ao enviar o e-mail.');
    } finally {
      setEnviando(false);
    }
  }

  return (
    <Dialog open={aberto} onOpenChange={(_, d) => !d.open && aoFechar()}>
      <DialogSurface>
        <DialogBody>
          <DialogTitle>Enviar mudanças do PGR ao médico</DialogTitle>
          <DialogContent>
            <div style={{ display: 'flex', flexDirection: 'column', gap: 12 }}>
              <Text size={200}>Sai pela caixa sst@aahbrant.com com a lista do que mudou e pede a avaliação da revisão do PCMSO.</Text>
              {erro && <FeedbackInline tom="erro">{erro}</FeedbackInline>}
              <Field label="E-mail do médico" required>
                <Input type="email" value={email} onChange={(_, d) => setEmail(d.value)} />
              </Field>
              <Field label="Nome do médico">
                <Input value={nome} onChange={(_, d) => setNome(d.value)} />
              </Field>
              <Field label="Mensagem adicional">
                <Textarea value={mensagem} onChange={(_, d) => setMensagem(d.value)} maxLength={2000} />
              </Field>
            </div>
          </DialogContent>
          <DialogActions>
            <Button onClick={aoFechar}>Cancelar</Button>
            <Button appearance="primary" onClick={() => void enviar()} disabled={enviando || !/^\S+@\S+\.\S+$/.test(email.trim())}>
              {enviando ? 'Enviando…' : 'Enviar'}
            </Button>
          </DialogActions>
        </DialogBody>
      </DialogSurface>
    </Dialog>
  );
}

// Confirmar "sem impacto": só o Engenheiro de Segurança. A justificativa vem da IA quando ela sugeriu sem impacto.
export function DialogoConfirmarSemImpacto({ impacto, aberto, aoFechar, aoConfirmar }: {
  impacto: ImpactoPcmso;
  aberto: boolean;
  aoFechar: () => void;
  aoConfirmar: () => void;
}) {
  const [justificativa, setJustificativa] = useState(impacto.parecerIaJustificativa ?? '');
  const [salvando, setSalvando] = useState(false);
  const [erro, setErro] = useState<string | null>(null);

  useEffect(() => {
    if (aberto) setJustificativa(impacto.parecerIaJustificativa ?? '');
  }, [aberto, impacto.parecerIaJustificativa]);

  async function confirmar() {
    setSalvando(true);
    setErro(null);
    try {
      await api.escopoPcmso.confirmarSemImpacto(impacto.id, justificativa.trim());
      aoConfirmar();
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Não foi possível confirmar.');
    } finally {
      setSalvando(false);
    }
  }

  return (
    <Dialog open={aberto} onOpenChange={(_, d) => !d.open && aoFechar()}>
      <DialogSurface>
        <DialogBody>
          <DialogTitle>Confirmar que a revisão do PGR não afeta o PCMSO</DialogTitle>
          <DialogContent>
            <div style={{ display: 'flex', flexDirection: 'column', gap: 12 }}>
              <Text size={200}>
                Fica registrado com seu nome, a data, a justificativa e o parecer da IA deste momento, e aparece em "Revisões do PGR já avaliadas".
              </Text>
              {erro && <FeedbackInline tom="erro">{erro}</FeedbackInline>}
              <Field
                label="Justificativa"
                required
                hint={impacto.parecerIaJustificativa ? 'Preenchida pela IA. Confira e edite o que precisar.' : undefined}
              >
                <Textarea value={justificativa} onChange={(_, d) => setJustificativa(d.value)} maxLength={2000} rows={5} />
              </Field>
            </div>
          </DialogContent>
          <DialogActions>
            <Button onClick={aoFechar}>Cancelar</Button>
            <Button appearance="primary" onClick={() => void confirmar()} disabled={salvando || !justificativa.trim()}>
              {salvando ? 'Confirmando…' : 'Confirmar sem impacto'}
            </Button>
          </DialogActions>
        </DialogBody>
      </DialogSurface>
    </Dialog>
  );
}

function resumoMudancas(i: ImpactoPcmso): string[] {
  const { funcoes, riscos, criticas } = i.mudancas;
  const linhas: string[] = [];
  const entraram = funcoes.filter((f) => f.tipo === 1).length;
  const sairam = funcoes.filter((f) => f.tipo === 2).length;
  if (entraram || sairam) linhas.push([entraram && `${entraram} função(ões) entraram`, sairam && `${sairam} saíram`].filter(Boolean).join(' e '));
  const novos = riscos.filter((r) => r.tipo === 1).length;
  const nivel = riscos.filter((r) => r.tipo === 3).length;
  const retirados = riscos.filter((r) => r.tipo === 2).length;
  const partesRisco = [novos && `${novos} risco(s) novo(s)`, nivel && `${nivel} com nível diferente`, retirados && `${retirados} retirado(s)`].filter(Boolean);
  if (partesRisco.length) linhas.push(partesRisco.join(', '));
  if (criticas.length) linhas.push(`${criticas.length} mudança(s) em atividade crítica`);
  return linhas;
}

// Cartão "Impacto no PCMSO" na aprovação do PGR (30/11/2026). Obra sem PCMSO ativo continua oferecendo o rascunho.
export function CartaoImpactoPcmso({ obraId, rascunho }: { obraId: string; rascunho: ReactNode }) {
  const { dados } = useImpactoPgr(obraId);
  const [pcmsoId, setPcmsoId] = useState<string | null | undefined>(undefined);
  const navigate = useNavigate();

  useEffect(() => {
    api.pcmsos.listar()
      .then((lista) => setPcmsoId(lista.find((p) => p.obraId === obraId && (p.status === 3 || p.status === 2))?.id ?? null))
      .catch(() => setPcmsoId(null));
  }, [obraId]);

  if (pcmsoId === undefined) return null;
  if (pcmsoId === null) return <Card titulo="PCMSO da obra">{rascunho}</Card>;

  const i = dados?.impacto;
  const pendente = i?.situacao === 2;
  return (
    <Card
      titulo="Impacto no PCMSO"
      acoes={pendente ? <StatusChip tom="atencao">Revisão pendente</StatusChip> : i ? <StatusChip tom="ok">Em dia</StatusChip> : undefined}
    >
      {!i ? (
        <Text size={300}>Comparando com a revisão anterior do PGR…</Text>
      ) : !pendente ? (
        <Text size={300}>{i.situacao === 1 ? 'Nenhuma mudança que afete o PCMSO.' : 'As mudanças desta revisão do PGR já foram avaliadas para o PCMSO.'}</Text>
      ) : (
        <>
          <Text size={300} style={{ display: 'block' }}>
            Comparando com a revisão anterior do PGR, mudaram <b>{textoMudancas(i)}</b> que entram no PCMSO:
          </Text>
          <ul style={{ margin: '6px 0 0', paddingLeft: 18 }}>
            {resumoMudancas(i).map((l) => <li key={l}><Text size={300}>{l}</Text></li>)}
          </ul>
          {i.parecerIa && (
            <div style={{ marginTop: 10, padding: '8px 10px', borderRadius: 6, background: i.parecerIa === 1 ? '#fef2f2' : '#f0fdf4', color: i.parecerIa === 1 ? '#991b1b' : '#166534' }}>
              <Text size={300}>
                <b>Parecer da IA:</b> {i.parecerIa === 1 ? 'precisa revisar o PCMSO.' : 'sem impacto provável; falta o Engenheiro de Segurança confirmar.'}
              </Text>
            </div>
          )}
        </>
      )}
      <div style={{ marginTop: 12 }}>
        <Button appearance={pendente ? 'primary' : 'secondary'} onClick={() => navigate(`/operacao/saude-ocupacional/pcmso/${pcmsoId}?aba=pgr`)}>
          Abrir PGR × PCMSO
        </Button>
      </div>
    </Card>
  );
}
