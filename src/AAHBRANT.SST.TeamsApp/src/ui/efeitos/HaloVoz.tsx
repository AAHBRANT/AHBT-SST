import { useEffect, useRef } from 'react';
import { ajustarCanvas, reduzirMovimento } from './comum';

/**
 * Halo de voz (mesmo efeito do BotaoVoz do Comunicados, 24/11/2026): brilho bege/vinho e um anel
 * de barrinhas em volta de um círculo, reagindo ao volume da fala. Por dentro, três ondas no estilo
 * Siri. `niveis` vem do useGravacaoVoz (0–1 por faixa); sem níveis, anima num ritmo de fala.
 * Só desenha; o conteúdo do centro (ícone do microfone) vem como children.
 */
export function HaloVoz({
  ativo,
  niveis,
  tamanho = 56,
  children,
}: {
  ativo: boolean;
  niveis?: number[];
  /** Diâmetro do círculo central em px. O halo ocupa 2,2× esse tamanho. */
  tamanho?: number;
  children?: React.ReactNode;
}) {
  const canvas = useRef<HTMLCanvasElement>(null);
  const niveisRef = useRef<number[] | undefined>(niveis);
  useEffect(() => {
    niveisRef.current = niveis;
  }, [niveis]);
  const area = Math.round(tamanho * 2.2);

  useEffect(() => {
    const c = canvas.current;
    if (!c) return;
    const a = ajustarCanvas(c);
    if (!a) return;
    const { ctx, w } = a;
    const parado = reduzirMovimento();
    const cx = w / 2;
    const r = tamanho / 2;
    const t0 = performance.now();
    let nivel = 0;
    let raf = 0;

    function quadro(agora: number) {
      const t = (agora - t0) / 1000;
      const lista = niveisRef.current;
      let alvo = 0;
      if (ativo) {
        if (lista && lista.length) {
          alvo = Math.min(1, (lista.reduce((s, v) => s + v, 0) / lista.length) * 1.8);
        } else {
          alvo = (Math.sin(t * 7) * 0.5 + 0.5) * (Math.sin(t * 1.9) * 0.5 + 0.5) * 0.8 + 0.1;
        }
      }
      // Sobe rápido (cada sílaba) e desce suave.
      nivel += (alvo - nivel) * (alvo > nivel ? 0.55 : 0.14);

      ctx.clearRect(0, 0, w, w);
      if (ativo || nivel > 0.01) {
        const g = ctx.createRadialGradient(cx, cx, r * 0.5, cx, cx, r * (1.7 + nivel * 0.8));
        g.addColorStop(0, `rgba(235,233,173,${0.3 + nivel * 0.4})`);
        g.addColorStop(0.5, `rgba(214,80,60,${0.15 + nivel * 0.25})`);
        g.addColorStop(1, 'rgba(214,80,60,0)');
        ctx.fillStyle = g;
        ctx.fillRect(0, 0, w, w);
        if (!parado) {
          const N = 48;
          ctx.lineCap = 'round';
          ctx.lineWidth = Math.max(1.5, tamanho / 40);
          for (let i = 0; i < N; i++) {
            const ang = (i / N) * Math.PI * 2 - Math.PI / 2;
            const esp = i < N / 2 ? i : N - 1 - i;
            const v =
              lista && lista.length
                ? Math.min(1, (lista[Math.floor((esp / (N / 2)) * lista.length)] ?? 0) * 1.6)
                : (Math.sin(i * 1.7 + t * 6) * 0.5 + 0.5) * (Math.sin(i * 0.6 - t * 3) * 0.5 + 0.5);
            const r1 = r + tamanho * 0.09;
            const r2 = r1 + tamanho * 0.03 + nivel * tamanho * 0.36 * (0.3 + v);
            ctx.strokeStyle = `rgba(235,233,173,${0.35 + nivel * 0.6})`;
            ctx.beginPath();
            ctx.moveTo(cx + Math.cos(ang) * r1, cx + Math.sin(ang) * r1);
            ctx.lineTo(cx + Math.cos(ang) * r2, cx + Math.sin(ang) * r2);
            ctx.stroke();
          }
        }
      }
      if (!parado && (ativo || nivel > 0.01)) raf = requestAnimationFrame(quadro);
    }
    raf = requestAnimationFrame(quadro);
    return () => cancelAnimationFrame(raf);
  }, [ativo, tamanho, area]);

  return (
    <span className="sst-halo-voz" style={{ width: area, height: area }}>
      <canvas ref={canvas} aria-hidden="true" style={{ width: area, height: area }} />
      <span
        className="sst-halo-voz__centro"
        data-ativo={ativo || undefined}
        style={{ width: tamanho, height: tamanho }}
      >
        {children}
      </span>
    </span>
  );
}

/** Três ondas no estilo Siri, em faixa horizontal, reagindo aos níveis da fala. */
export function OndasVoz({ niveis, altura = 40 }: { niveis: number[]; altura?: number }) {
  const canvas = useRef<HTMLCanvasElement>(null);
  const niveisRef = useRef(niveis);
  useEffect(() => {
    niveisRef.current = niveis;
  }, [niveis]);

  useEffect(() => {
    const c = canvas.current;
    if (!c) return;
    const a = ajustarCanvas(c);
    if (!a) return;
    const { ctx, w, h } = a;
    const parado = reduzirMovimento();
    const t0 = performance.now();
    let nivel = 0;
    let raf = 0;
    const ondas: [string, number, number][] = [
      ['103,0,0', 1, 0],
      ['220,38,38', 1.4, 1.7],
      ['22,163,74', 0.8, 3.1],
    ];

    function quadro(agora: number) {
      const t = (agora - t0) / 1000;
      const l = niveisRef.current;
      const alvo = l.length ? Math.min(1, (l.reduce((s, v) => s + v, 0) / l.length) * 2) : 0.2;
      nivel += (alvo - nivel) * (alvo > nivel ? 0.5 : 0.12);
      ctx.clearRect(0, 0, w, h);
      for (const [cor, f, fase] of ondas) {
        ctx.beginPath();
        for (let x = 0; x <= w; x += 2) {
          const k = (x / w) * 2 - 1;
          const env = Math.pow(1 - k * k, 2);
          const y = h / 2 + Math.sin(x * 0.045 * f + t * 5 + fase) * env * (2 + nivel * (h / 2 - 3));
          if (x === 0) ctx.moveTo(x, y);
          else ctx.lineTo(x, y);
        }
        ctx.strokeStyle = `rgba(${cor},${0.35 + nivel * 0.55})`;
        ctx.lineWidth = 2;
        ctx.stroke();
      }
      if (!parado) raf = requestAnimationFrame(quadro);
    }
    raf = requestAnimationFrame(quadro);
    return () => cancelAnimationFrame(raf);
  }, []);

  return <canvas ref={canvas} aria-hidden="true" className="sst-ondas-voz" style={{ height: altura }} />;
}
