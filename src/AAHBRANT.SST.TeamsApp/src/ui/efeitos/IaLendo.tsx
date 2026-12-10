import { useEffect, useRef } from 'react';
import { ajustarCanvas, reduzirMovimento } from './comum';

/**
 * "IA lendo" (artefato Microanimações v4, item 2): um documento com linha de leitura solta partículas
 * que são puxadas em espiral por um orbe (bege, vinho e verde) que pulsa. Algumas partículas são
 * faíscas verdes ("achados"). Fica rodando enquanto o componente estiver na tela; o texto da etapa
 * vem por fora, com brilho correndo. Com "reduzir movimento", mostra a cena parada.
 */
export function IaLendo({
  titulo,
  etapa,
  percentual,
  altura = 170,
}: {
  titulo: string;
  etapa?: string | null;
  /** 0–100 quando dá para medir; omitido = indeterminado. */
  percentual?: number;
  altura?: number;
}) {
  const canvas = useRef<HTMLCanvasElement>(null);

  useEffect(() => {
    const c = canvas.current;
    if (!c) return;
    const a = ajustarCanvas(c);
    if (!a) return;
    const { ctx, w, h } = a;
    const parado = reduzirMovimento();
    const ox = w * 0.66;
    const oy = h * 0.46;
    const dx = Math.max(60, w * 0.22);
    const dy = h * 0.46;
    type P = { x: number; y: number; vx: number; vy: number; verde: boolean; vida: number };
    let ps: P[] = [];
    const t0 = performance.now();
    let raf = 0;

    function quadro(agora: number) {
      const t = (agora - t0) / 1000;
      ctx.clearRect(0, 0, w, h);

      // Documento com linhas e a faixa de leitura descendo.
      ctx.save();
      ctx.translate(dx, dy);
      ctx.rotate(-0.06);
      ctx.fillStyle = 'rgba(255,255,255,.95)';
      ctx.fillRect(-30, -40, 60, 80);
      ctx.fillStyle = '#d6d0c6';
      for (let i = 0; i < 8; i++) ctx.fillRect(-23, -31 + i * 9, i % 3 ? 40 : 26, 3);
      const sy = -40 + ((t * 55) % 80);
      const g = ctx.createLinearGradient(0, sy - 8, 0, sy + 2);
      g.addColorStop(0, 'rgba(22,163,74,0)');
      g.addColorStop(1, 'rgba(22,163,74,.85)');
      ctx.fillStyle = g;
      ctx.fillRect(-30, sy - 8, 60, 10);
      ctx.restore();

      if (Math.random() < 0.55) {
        ps.push({
          x: dx + (Math.random() - 0.5) * 46,
          y: dy + (Math.random() - 0.5) * 64,
          vx: 1 + Math.random() * 2,
          vy: (Math.random() - 0.5) * 2,
          verde: Math.random() < 0.18,
          vida: 0,
        });
      }
      for (const p of ps) {
        const ax = ox - p.x;
        const ay = oy - p.y;
        const d = Math.hypot(ax, ay) || 1;
        p.vx += (ax / d) * 0.25 - (ay / d) * 0.12;
        p.vy += (ay / d) * 0.25 + (ax / d) * 0.12;
        p.vx *= 0.96;
        p.vy *= 0.96;
        p.x += p.vx;
        p.y += p.vy;
        p.vida++;
        ctx.fillStyle = p.verde ? 'rgba(74,222,128,.95)' : 'rgba(235,233,173,.75)';
        ctx.beginPath();
        ctx.arc(p.x, p.y, p.verde ? 2.3 : 1.4, 0, Math.PI * 2);
        ctx.fill();
        if (p.verde) {
          ctx.strokeStyle = 'rgba(74,222,128,.35)';
          ctx.beginPath();
          ctx.moveTo(p.x, p.y);
          ctx.lineTo(p.x - p.vx * 4, p.y - p.vy * 4);
          ctx.stroke();
        }
      }
      ps = ps.filter((p) => p.vida < 300 && Math.hypot(ox - p.x, oy - p.y) > 18);

      // Orbe: três camadas girando em sentidos opostos.
      const R = 30 * (1 + Math.sin(t * 6) * 0.06);
      const cores = ['#ebe9ad', '#d6503c', '#16a34a'];
      ctx.save();
      ctx.globalCompositeOperation = 'lighter';
      for (let k = 0; k < 3; k++) {
        ctx.save();
        ctx.translate(ox, oy);
        ctx.rotate(t * (0.6 + k * 0.4) * (k % 2 ? -1 : 1));
        const rr = R + k * 4;
        const og = ctx.createRadialGradient(6, -4, 2, 0, 0, rr);
        og.addColorStop(0, k === 0 ? '#fff7d6' : 'rgba(255,255,255,0)');
        og.addColorStop(0.4, cores[k] + 'cc');
        og.addColorStop(1, 'rgba(103,0,0,0)');
        ctx.fillStyle = og;
        ctx.beginPath();
        ctx.ellipse(0, 0, rr, rr * (0.8 + 0.2 * Math.sin(t * 3 + k)), 0, 0, Math.PI * 2);
        ctx.fill();
        ctx.restore();
      }
      ctx.restore();

      if (!parado) raf = requestAnimationFrame(quadro);
    }
    raf = requestAnimationFrame(quadro);
    return () => cancelAnimationFrame(raf);
  }, [altura]);

  return (
    <div className="sst-ia-lendo" role="status" aria-live="polite">
      <canvas ref={canvas} aria-hidden="true" style={{ height: altura }} />
      <div className="sst-ia-lendo__texto">
        <span className="sst-brilho">{titulo}</span>
        {etapa && <small>{etapa}</small>}
      </div>
      {percentual !== undefined && (
        <div className="sst-ia-lendo__barra" aria-label={`${Math.round(percentual)}%`}>
          <i style={{ width: `${Math.max(3, Math.min(100, percentual))}%` }} />
        </div>
      )}
    </div>
  );
}
