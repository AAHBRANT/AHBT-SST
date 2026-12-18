import { useEffect, useRef, useState } from 'react';
import { makeStyles } from '@fluentui/react-components';
import { Button, Field, Input, CampoData, FeedbackInline, IaLendo, PainelLateral, StatusChip, designTokens, tokensUi } from '@ui';
import { ArrowClockwise24Regular, LockOpen24Regular, Sparkle24Regular } from '@fluentui/react-icons';
import { api, type Empresa, type ParecerEmpresa, type PendenciaAnalise } from '../../lib/api';
import { useSouAdministrador } from '../../lib/UsuarioLogadoContext';

// Painel do Analista de Documentação (mockup aprovado para início em 18/12/2026): parecer da empresa inteira,
// pendências por pessoa e da empresa, reanálise e liberação por exceção (só administrador).

const ETAPAS = [
  'Lendo documentos da empresa',
  'Conferindo o ASO de cada pessoa',
  'Checando treinamentos e integração',
  'Conferindo EPI e ordem de serviço',
  'Montando o parecer',
];

const useEstilos = makeStyles({
  bloco: { display: 'flex', flexDirection: 'column', gap: tokensUi.espaco.sm },
  parecer: {
    borderRadius: '14px',
    padding: '14px 16px',
    display: 'flex',
    flexDirection: 'column',
    gap: '6px',
    animationName: { from: { opacity: 0, transform: 'translateY(6px)' }, to: { opacity: 1, transform: 'none' } },
    animationDuration: '320ms',
    '@media (prefers-reduced-motion: reduce)': { animationName: 'none' },
  },
  apta: { backgroundColor: '#e8f7ee', color: '#0f7a37' },
  naoApta: { backgroundColor: '#fdecec', color: '#b91c1c' },
  neutro: { backgroundColor: '#f3f3f8', color: designTokens.colorNeutralDark },
  parecerTitulo: { fontSize: '18px', fontWeight: 900 },
  parecerTexto: { color: designTokens.colorNeutralDark, fontSize: '13.5px' },
  meta: { color: designTokens.colorNeutralMedium, fontSize: '12px' },
  secao: { fontSize: '13px', fontWeight: 700, color: designTokens.colorNeutralMedium, marginTop: tokensUi.espaco.sm },
  pend: {
    display: 'grid',
    gridTemplateColumns: 'auto minmax(0, 1fr)',
    gap: '10px',
    padding: '10px 0',
    borderTop: `1px solid ${tokensUi.bordaSuave}`,
    animationName: { from: { opacity: 0, transform: 'translateX(-6px)' }, to: { opacity: 1, transform: 'none' } },
    animationDuration: '260ms',
    animationFillMode: 'both',
    '@media (prefers-reduced-motion: reduce)': { animationName: 'none' },
  },
  pendTitulo: { fontWeight: 700, fontSize: '13.5px' },
  pendTexto: { fontSize: '13px', color: designTokens.colorNeutralDark },
  pendRef: { fontSize: '11.5px', color: designTokens.colorNeutralMedium },
  excecao: {
    border: `1px solid ${tokensUi.bordaSuave}`,
    borderRadius: '12px',
    padding: '12px',
    display: 'flex',
    flexDirection: 'column',
    gap: tokensUi.espaco.sm,
  },
  acoes: { display: 'flex', gap: tokensUi.espaco.sm, flexWrap: 'wrap', justifyContent: 'flex-end' },
});

function dataHora(iso: string | null) {
  if (!iso) return '';
  return new Date(iso).toLocaleString('pt-BR', { day: '2-digit', month: '2-digit', year: 'numeric', hour: '2-digit', minute: '2-digit' });
}

function dataCurta(iso: string | null) {
  if (!iso) return '';
  const [a, m, d] = iso.slice(0, 10).split('-');
  return `${d}/${m}/${a}`;
}

export interface ParecerEmpresaPainelProps {
  empresa: Empresa | null;
  /** true = já abre analisando (clique em "Analisar" na lista). */
  analisarAoAbrir: boolean;
  aoFechar: () => void;
  aoAtualizar: () => void;
}

export function ParecerEmpresaPainel({ empresa, analisarAoAbrir, aoFechar, aoAtualizar }: ParecerEmpresaPainelProps) {
  const e = useEstilos();
  const souAdmin = useSouAdministrador();
  const [parecer, setParecer] = useState<ParecerEmpresa | null>(null);
  const [analisando, setAnalisando] = useState(false);
  const [etapa, setEtapa] = useState(0);
  const [erro, setErro] = useState<string | null>(null);
  const [excecaoAberta, setExcecaoAberta] = useState(false);
  const [motivo, setMotivo] = useState('');
  const [ate, setAte] = useState<string | null>(null);
  const [salvando, setSalvando] = useState(false);
  const relogio = useRef<number | null>(null);

  async function analisar(id: string) {
    setErro(null);
    setAnalisando(true);
    setEtapa(0);
    // As etapas avançam pelo tempo (a análise é uma chamada só); a última espera a resposta.
    relogio.current = window.setInterval(() => setEtapa((x) => Math.min(x + 1, ETAPAS.length - 1)), 2200);
    try {
      setParecer(await api.terceirizados.empresas.analisar(id));
      aoAtualizar();
    } catch (err) {
      setErro(err instanceof Error ? err.message : 'Falha ao analisar a empresa.');
    } finally {
      if (relogio.current) window.clearInterval(relogio.current);
      setAnalisando(false);
    }
  }

  useEffect(() => {
    setParecer(null);
    setErro(null);
    setExcecaoAberta(false);
    if (!empresa) return;
    if (analisarAoAbrir) void analisar(empresa.id);
    else
      api.terceirizados.empresas
        .obterParecer(empresa.id)
        .then(setParecer)
        .catch((err) => setErro(err instanceof Error ? err.message : 'Falha ao carregar o parecer.'));
    return () => {
      if (relogio.current) window.clearInterval(relogio.current);
    };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [empresa?.id, analisarAoAbrir]);

  async function liberar() {
    if (!empresa) return;
    try {
      setSalvando(true);
      setParecer(await api.terceirizados.empresas.liberarPorExcecao(empresa.id, motivo, ate));
      setExcecaoAberta(false);
      setMotivo('');
      setAte(null);
      aoAtualizar();
    } catch (err) {
      setErro(err instanceof Error ? err.message : 'Falha ao liberar.');
    } finally {
      setSalvando(false);
    }
  }

  async function cancelarExcecao() {
    if (!empresa) return;
    try {
      setParecer(await api.terceirizados.empresas.cancelarLiberacaoExcecao(empresa.id));
      aoAtualizar();
    } catch (err) {
      setErro(err instanceof Error ? err.message : 'Falha ao cancelar a liberação.');
    }
  }

  const bloqueia = parecer?.pendencias.filter((p) => p.nivel === 'BLOQUEIA') ?? [];
  const avisos = parecer?.pendencias.filter((p) => p.nivel === 'AVISO') ?? [];

  function Pendencia({ p, i }: { p: PendenciaAnalise; i: number }) {
    return (
      <div className={e.pend} style={{ animationDelay: `${i * 60}ms` }}>
        <StatusChip tom={p.nivel === 'BLOQUEIA' ? 'alerta' : 'atencao'}>{p.nivel === 'BLOQUEIA' ? 'Bloqueia' : 'Aviso'}</StatusChip>
        <div>
          <div className={e.pendTitulo}>
            {p.documento}
            {p.pessoa ? ` · ${p.pessoa}` : p.alvo === 'empresa' ? ' · Empresa' : ''}
          </div>
          <div className={e.pendTexto}>{p.problema}</div>
          <div className={e.pendRef}>
            {[p.referencia, p.conferenciaHumana ? 'conferência humana' : null, `origem ${p.origem}`].filter(Boolean).join(' · ')}
          </div>
        </div>
      </div>
    );
  }

  const tipoTexto = empresa?.tipo === 'PrestadorPj' ? 'Prestador PJ' : 'Empreiteira';

  return (
    <PainelLateral
      aberto={!!empresa}
      aoFechar={aoFechar}
      largura="lg"
      titulo={empresa?.razaoSocial ?? ''}
      subtitulo={empresa ? `${tipoTexto} · CNPJ ${empresa.cnpj}` : undefined}
      rodape={
        empresa && (
          <div className={e.acoes}>
            {souAdmin && parecer?.parecer === 'NaoApta' && !parecer.liberadaPorExcecao && (
              <Button icon={<LockOpen24Regular />} onClick={() => setExcecaoAberta(true)} disabled={analisando}>
                Liberar por exceção
              </Button>
            )}
            <Button
              appearance="primary"
              icon={parecer && parecer.parecer !== 'NaoAnalisada' ? <ArrowClockwise24Regular /> : <Sparkle24Regular />}
              onClick={() => void analisar(empresa.id)}
              disabled={analisando}
            >
              {parecer && parecer.parecer !== 'NaoAnalisada' ? 'Reanalisar' : 'Analisar com IA'}
            </Button>
          </div>
        )
      }
    >
      <div className={e.bloco}>
        {erro && (
          <FeedbackInline tom="erro" aoFechar={() => setErro(null)}>
            {erro}
          </FeedbackInline>
        )}

        {analisando && (
          <IaLendo titulo="Analista de Documentação analisando" etapa={ETAPAS[etapa]} altura={160} />
        )}

        {!analisando && parecer && (
          <>
            <div
              className={`${e.parecer} ${parecer.parecer === 'Apta' ? e.apta : parecer.parecer === 'NaoApta' ? e.naoApta : e.neutro}`}
              aria-live="polite"
            >
              <span className={e.parecerTitulo}>
                {parecer.parecer === 'Apta' ? 'Apta' : parecer.parecer === 'NaoApta' ? 'Não apta · bloqueada' : 'Ainda não analisada'}
              </span>
              {parecer.resumo && <span className={e.parecerTexto}>{parecer.resumo}</span>}
              {parecer.parecerEm && <span className={e.meta}>Analisada em {dataHora(parecer.parecerEm)}</span>}
              {parecer.parecer === 'NaoAnalisada' && (
                <span className={e.parecerTexto}>
                  Clique em "Analisar com IA" para conferir os documentos da empresa e o ASO de cada pessoa.
                </span>
              )}
            </div>

            {parecer.liberadaPorExcecao && (
              <FeedbackInline tom="aviso">
                Liberada por exceção por {parecer.liberacaoExcecaoPor}
                {parecer.liberacaoExcecaoAte ? ` até ${dataCurta(parecer.liberacaoExcecaoAte)}` : ''}: {parecer.liberacaoExcecaoMotivo}
                {souAdmin && (
                  <>
                    {' '}
                    <Button size="small" appearance="subtle" onClick={() => void cancelarExcecao()}>
                      Cancelar liberação
                    </Button>
                  </>
                )}
              </FeedbackInline>
            )}

            {excecaoAberta && (
              <div className={e.excecao}>
                <Field label="Motivo da liberação" required>
                  <Input value={motivo} onChange={(_, d) => setMotivo(d.value)} />
                </Field>
                <Field label="Liberada até (opcional)">
                  <CampoData value={ate ?? ''} onChange={(_, d) => setAte(d.value || null)} />
                </Field>
                <div className={e.acoes}>
                  <Button onClick={() => setExcecaoAberta(false)}>Cancelar</Button>
                  <Button appearance="primary" onClick={() => void liberar()} disabled={salvando || !motivo.trim()}>
                    Liberar
                  </Button>
                </div>
              </div>
            )}

            {bloqueia.length > 0 && <div className={e.secao}>O que bloqueia ({bloqueia.length})</div>}
            {bloqueia.map((p, i) => (
              <Pendencia key={`b${i}`} p={p} i={i} />
            ))}
            {avisos.length > 0 && <div className={e.secao}>Avisos ({avisos.length})</div>}
            {avisos.map((p, i) => (
              <Pendencia key={`a${i}`} p={p} i={i + bloqueia.length} />
            ))}
          </>
        )}
      </div>
    </PainelLateral>
  );
}
