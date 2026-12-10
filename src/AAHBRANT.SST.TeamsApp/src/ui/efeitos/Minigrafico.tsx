import { useEffect, useId, useRef, useState } from 'react';
import { reduzirMovimento } from './comum';

export type MelhorQuando = 'sobe' | 'desce' | 'neutro';

/**
 * Tendência "inteligente" (Início, 10/12/2026): compara a média dos últimos 7 pontos com a dos 7
 * anteriores e diz se a mudança é boa ou ruim conforme `melhorQuando` (ex.: EPI entregue subindo =
 * bom; ocorrência subindo = ruim).
 */
export function calcularTendencia(serie: number[], melhorQuando: MelhorQuando) {
  const meio = Math.floor(serie.length / 2);
  const media = (l: number[]) => (l.length ? l.reduce((s, v) => s + v, 0) / l.length : 0);
  const antes = media(serie.slice(0, meio));
  const depois = media(serie.slice(meio));
  const percentual = antes > 0 ? Math.round(((depois - antes) / antes) * 100) : depois > 0 ? 100 : 0;
  const tipo: 'bom' | 'ruim' | 'neutro' =
    percentual === 0 || melhorQuando === 'neutro'
      ? 'neutro'
      : (percentual > 0) === (melhorQuando === 'sobe')
        ? 'bom'
        : 'ruim';
  return { percentual, tipo, seta: percentual === 0 ? '•' : percentual > 0 ? '▲' : '▼' };
}

const CORES = { bom: '#16a34a', ruim: '#dc2626', neutro: '#670000' } as const;

/**
 * Minigráfico de tendência (sparkline): a linha se desenha ao abrir, a área tem degradê, o último
 * ponto pulsa e, ao passar o mouse, mostra o valor do dia.
 */
export function Minigrafico({
  serie,
  rotulos,
  tipo = 'neutro',
  sufixo = '',
  altura = 44,
  atraso = 0,
}: {
  serie: number[];
  rotulos?: string[];
  tipo?: 'bom' | 'ruim' | 'neutro';
  sufixo?: string;
  altura?: number;
  atraso?: number;
}) {
  const id = useId().replace(/:/g, '');
  const linha = useRef<SVGPathElement>(null);
  const [cursor, setCursor] = useState<number | null>(null);
  const [pronto, setPronto] = useState(false);
  const W = 300;
  const H = 60;
  const pad = 6;
  const max = Math.max(...serie, 0);
  const min = Math.min(...serie, 0);
  const pontos = serie.map((v, i) => [
    (i / Math.max(1, serie.length - 1)) * W,
    max === min ? H / 2 : H - pad - ((v - min) / (max - min)) * (H - pad * 2),
  ]);
  const d = pontos.map((p, i) => `${i ? 'L' : 'M'}${p[0].toFixed(1)} ${p[1].toFixed(1)}`).join(' ');
  const cor = CORES[tipo];
  const ultimo = pontos[pontos.length - 1] ?? [0, 0];

  useEffect(() => {
    const p = linha.current;
    if (!p || reduzirMovimento()) {
      setPronto(true);
      return;
    }
    const L = p.getTotalLength();
    p.style.strokeDasharray = `${L}`;
    p.style.strokeDashoffset = `${L}`;
    p.getBoundingClientRect();
    p.style.transition = `stroke-dashoffset 1s ${0.2 + atraso}s cubic-bezier(.2,0,0,1)`;
    p.style.strokeDashoffset = '0';
    const t = window.setTimeout(() => setPronto(true), 1100 + atraso * 1000);
    return () => window.clearTimeout(t);
  }, [d, atraso]);

  if (serie.length < 2) return null;

  return (
    <div className="sst-minigrafico" style={{ height: altura }}>
      <svg
        viewBox={`0 0 ${W} ${H}`}
        preserveAspectRatio="none"
        aria-hidden="true"
        onPointerMove={(e) => {
          const r = e.currentTarget.getBoundingClientRect();
          setCursor(Math.max(0, Math.min(serie.length - 1, Math.round(((e.clientX - r.left) / r.width) * (serie.length - 1)))));
        }}
        onPointerLeave={() => setCursor(null)}
      >
        <defs>
          <linearGradient id={`mg${id}`} x1="0" y1="0" x2="0" y2="1">
            <stop offset="0" stopColor={cor} stopOpacity=".25" />
            <stop offset="1" stopColor={cor} stopOpacity="0" />
          </linearGradient>
        </defs>
        <path d={`${d} L${W} ${H} L0 ${H}Z`} fill={`url(#mg${id})`} style={{ opacity: pronto ? 1 : 0, transition: 'opacity .5s' }} />
        <path ref={linha} d={d} fill="none" stroke={cor} strokeWidth="2.2" strokeLinecap="round" strokeLinejoin="round" vectorEffect="non-scaling-stroke" />
        {pronto && (
          <>
            <circle cx={ultimo[0]} cy={ultimo[1]} r="3.5" fill={cor} vectorEffect="non-scaling-stroke" />
            <circle className="sst-minigrafico__pulso" cx={ultimo[0]} cy={ultimo[1]} r="3.5" fill="none" stroke={cor} style={{ transformOrigin: `${ultimo[0]}px ${ultimo[1]}px` }} />
          </>
        )}
        {cursor !== null && (
          <line x1={pontos[cursor][0]} x2={pontos[cursor][0]} y1="0" y2={H} stroke={cor} strokeOpacity=".4" strokeDasharray="3 3" vectorEffect="non-scaling-stroke" />
        )}
      </svg>
      {cursor !== null && (
        <span
          className="sst-minigrafico__dica"
          style={{ left: `${(pontos[cursor][0] / W) * 100}%`, top: `${(pontos[cursor][1] / H) * 100}%` }}
        >
          {rotulos?.[cursor] ? `${rotulos[cursor]}: ` : ''}
          {serie[cursor]}
          {sufixo}
        </span>
      )}
    </div>
  );
}

/** Número que conta de 0 até o valor ao aparecer (só para números inteiros). */
export function NumeroContando({ valor, atraso = 0 }: { valor: number; atraso?: number }) {
  const [atual, setAtual] = useState(() => (reduzirMovimento() ? valor : 0));
  useEffect(() => {
    if (reduzirMovimento()) return;
    let raf = 0;
    const t0 = performance.now() + atraso * 1000;
    const quadro = (t: number) => {
      const p = Math.min(1, Math.max(0, (t - t0) / 900));
      setAtual(Math.round(valor * (1 - Math.pow(1 - p, 3))));
      if (p < 1) raf = requestAnimationFrame(quadro);
    };
    raf = requestAnimationFrame(quadro);
    return () => cancelAnimationFrame(raf);
  }, [valor, atraso]);
  return <>{atual}</>;
}
