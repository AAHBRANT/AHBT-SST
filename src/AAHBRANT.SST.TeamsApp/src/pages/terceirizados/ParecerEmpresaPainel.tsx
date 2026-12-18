import { useEffect, useRef, useState } from 'react';
import { Button, Field, Input, CampoData, FeedbackInline, IaLendo, PainelLateral, StatusChip } from '@ui';
import { ArrowClockwise24Regular, LockOpen24Regular, Sparkle24Regular } from '@fluentui/react-icons';
import { api, type Empresa, type ParecerEmpresa, type PendenciaAnalise } from '../../lib/api';
import { useSouAdministrador } from '../../lib/UsuarioLogadoContext';
import './parecerEmpresa.css';

// Painel do Analista de Documentação (mockup aprovado para início em 18/12/2026): parecer da empresa inteira,
// pendências por pessoa e da empresa, reanálise e liberação por exceção (só administrador).

const ETAPAS = [
  'Lendo documentos da empresa',
  'Conferindo o ASO de cada pessoa',
  'Checando treinamentos e integração',
  'Conferindo EPI e ordem de serviço',
  'Montando o parecer',
];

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
      <div className="parecer-pend" style={{ animationDelay: `${i * 60}ms` }}>
        <StatusChip tom={p.nivel === 'BLOQUEIA' ? 'alerta' : 'atencao'}>{p.nivel === 'BLOQUEIA' ? 'Bloqueia' : 'Aviso'}</StatusChip>
        <div>
          <div className="parecer-pend-titulo">
            {p.documento}
            {p.pessoa ? ` · ${p.pessoa}` : p.alvo === 'empresa' ? ' · Empresa' : ''}
          </div>
          <div className="parecer-pend-texto">{p.problema}</div>
          <div className="parecer-pend-ref">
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
          <div className="parecer-acoes">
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
      <div className="parecer-bloco">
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
              className={`parecer-cartao ${parecer.parecer === 'Apta' ? 'parecer-apta' : parecer.parecer === 'NaoApta' ? 'parecer-nao-apta' : 'parecer-neutro'}`}
              aria-live="polite"
            >
              <span className="parecer-titulo">
                {parecer.parecer === 'Apta' ? 'Apta' : parecer.parecer === 'NaoApta' ? 'Não apta · bloqueada' : 'Ainda não analisada'}
              </span>
              {parecer.resumo && <span className="parecer-texto">{parecer.resumo}</span>}
              {parecer.parecerEm && <span className="parecer-meta">Analisada em {dataHora(parecer.parecerEm)}</span>}
              {parecer.parecer === 'NaoAnalisada' && (
                <span className="parecer-texto">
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
              <div className="parecer-excecao">
                <Field label="Motivo da liberação" required>
                  <Input value={motivo} onChange={(_, d) => setMotivo(d.value)} />
                </Field>
                <Field label="Liberada até (opcional)">
                  <CampoData value={ate ?? ''} onChange={(_, d) => setAte(d.value || null)} />
                </Field>
                <div className="parecer-acoes">
                  <Button onClick={() => setExcecaoAberta(false)}>Cancelar</Button>
                  <Button appearance="primary" onClick={() => void liberar()} disabled={salvando || !motivo.trim()}>
                    Liberar
                  </Button>
                </div>
              </div>
            )}

            {bloqueia.length > 0 && <div className="parecer-secao">O que bloqueia ({bloqueia.length})</div>}
            {bloqueia.map((p, i) => (
              <Pendencia key={`b${i}`} p={p} i={i} />
            ))}
            {avisos.length > 0 && <div className="parecer-secao">Avisos ({avisos.length})</div>}
            {avisos.map((p, i) => (
              <Pendencia key={`a${i}`} p={p} i={i + bloqueia.length} />
            ))}
          </>
        )}
      </div>
    </PainelLateral>
  );
}
