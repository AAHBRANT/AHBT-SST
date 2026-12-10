import { useEffect, useRef, useState } from 'react';
import { ajustarCanvas, reduzirMovimento, vibrar } from './comum';

/**
 * Arrastar para enviar (item 4): como "deslizar para atender" do iPhone. Confirma ao passar de 90%,
 * vibra, e o avião decola. Alternativa sem arrastar (WCAG 2.5.7): Enter no botão ou o link abaixo.
 */
export function ArrastarParaEnviar({
  texto = 'Arraste para enviar',
  aoEnviar,
  desabilitado,
  cor = '#25d366',
}: {
  texto?: string;
  aoEnviar: () => void | Promise<void>;
  desabilitado?: boolean;
  cor?: string;
}) {
  const trilho = useRef<HTMLDivElement>(null);
  const [x, setX] = useState(0);
  const [arrastando, setArrastando] = useState(false);
  const [enviado, setEnviado] = useState(false);
  const inicio = useRef(0);
  const passou = useRef(false);

  const max = () => (trilho.current ? trilho.current.clientWidth - 56 : 0);

  async function confirmar() {
    if (desabilitado || enviado) return;
    setX(max());
    setEnviado(true);
    vibrar([30, 50, 30]);
    try {
      await aoEnviar();
    } finally {
      window.setTimeout(() => {
        setEnviado(false);
        setX(0);
      }, 1400);
    }
  }

  return (
    <div className="sst-arrastar">
      <div
        ref={trilho}
        className="sst-arrastar__trilho"
        data-enviado={enviado || undefined}
        aria-disabled={desabilitado || undefined}
        style={{ ['--cor' as string]: cor }}
      >
        <div className="sst-arrastar__rastro" style={{ width: 56 + x, transition: arrastando ? 'none' : undefined }} />
        <span className="sst-arrastar__texto">
          <span className="sst-brilho-verde">{enviado ? 'Enviado ✓' : `${texto} →`}</span>
        </span>
        <button
          type="button"
          className="sst-arrastar__botao"
          aria-label={`${texto} (Enter envia)`}
          disabled={desabilitado}
          style={{ transform: `translateX(${x}px)`, transition: arrastando ? 'none' : undefined }}
          onPointerDown={(e) => {
            if (desabilitado || enviado) return;
            setArrastando(true);
            passou.current = false;
            inicio.current = e.clientX - x;
            e.currentTarget.setPointerCapture(e.pointerId);
          }}
          onPointerMove={(e) => {
            if (!arrastando) return;
            const v = Math.max(0, Math.min(max(), e.clientX - inicio.current));
            if (v >= max() * 0.9 && !passou.current) {
              passou.current = true;
              vibrar(10);
            }
            setX(v);
          }}
          onPointerUp={() => {
            setArrastando(false);
            if (x >= max() * 0.9) void confirmar();
            else setX(0);
          }}
          onKeyDown={(e) => {
            if (e.key === 'Enter') void confirmar();
          }}
        >
          <svg viewBox="0 0 24 24" width="22" height="22" fill="currentColor" aria-hidden="true">
            <path d="M2.5 21.5 22 12 2.5 2.5l.01 7.4L16 12 2.51 14.1z" />
          </svg>
        </button>
      </div>
      <button type="button" className="sst-arrastar__alternativa" disabled={desabilitado || enviado} onClick={() => void confirmar()}>
        Enviar sem arrastar
      </button>
    </div>
  );
}

/** Botão principal com feixe de luz na borda + brilho passando (Border Beam / Shimmer do Magic UI). Um por tela. */
export function BotaoFeixe({
  children,
  onClick,
  disabled,
  icone,
}: {
  children: React.ReactNode;
  onClick?: () => void;
  disabled?: boolean;
  icone?: React.ReactNode;
}) {
  return (
    <button type="button" className="sst-feixe" onClick={onClick} disabled={disabled}>
      <span className="sst-feixe__passada" aria-hidden="true" />
      {icone}
      <span>{children}</span>
    </button>
  );
}

/**
 * Baixar PDF com líquido (item 6): a água verde sobe ondulando enquanto o download acontece.
 * `aoBaixar` recebe `progresso(0–1)` para o percentual real; sem chamar, o enchimento é estimado
 * e completa quando a promessa termina.
 */
export function BotaoBaixarPdf({
  rotulo = 'Baixar PDF',
  aoBaixar,
  disabled,
}: {
  rotulo?: string;
  aoBaixar: (progresso: (v: number) => void) => Promise<void>;
  disabled?: boolean;
}) {
  const canvas = useRef<HTMLCanvasElement>(null);
  const [estado, setEstado] = useState<'parado' | 'baixando' | 'pronto'>('parado');
  const [pct, setPct] = useState(0);
  const real = useRef<number | null>(null);
  const fim = useRef(false);

  useEffect(() => {
    if (estado !== 'baixando') return;
    const c = canvas.current;
    if (!c) return;
    const a = ajustarCanvas(c);
    if (!a) return;
    const { ctx, w, h } = a;
    const parado = reduzirMovimento();
    let p = 0;
    let raf = 0;
    const t0 = performance.now();
    const quadro = (agora: number) => {
      const t = (agora - t0) / 1000;
      const alvo = fim.current ? 1 : (real.current ?? Math.min(0.9, p + 0.006));
      p += (alvo - p) * 0.12;
      if (fim.current && p > 0.995) p = 1;
      ctx.clearRect(0, 0, w, h);
      const nivel = h - (h + 8) * p;
      const camadas: [string, number, number][] = [
        ['rgba(22,163,74,.45)', 1.3, 0],
        ['#16a34a', 1, 2],
      ];
      for (const [cor, f, fase] of camadas) {
        ctx.fillStyle = cor;
        ctx.beginPath();
        ctx.moveTo(0, h);
        for (let i = 0; i <= w; i += 4) ctx.lineTo(i, nivel + Math.sin(i * 0.04 * f + t * 6 + fase) * 4 * (1 - p * 0.6));
        ctx.lineTo(w, h);
        ctx.fill();
      }
      setPct(Math.round(p * 100));
      if (p >= 1) {
        setEstado('pronto');
        vibrar(15);
        window.setTimeout(() => setEstado('parado'), 2000);
        return;
      }
      if (!parado || fim.current) raf = requestAnimationFrame(quadro);
    };
    raf = requestAnimationFrame(quadro);
    return () => cancelAnimationFrame(raf);
  }, [estado]);

  async function clicar() {
    if (estado !== 'parado') return;
    real.current = null;
    fim.current = false;
    setPct(0);
    setEstado('baixando');
    try {
      await aoBaixar((v) => {
        real.current = Math.max(0, Math.min(1, v));
      });
      fim.current = true;
    } catch {
      setEstado('parado');
    }
  }

  return (
    <button type="button" className="sst-baixar" data-estado={estado} onClick={() => void clicar()} disabled={disabled}>
      <canvas ref={canvas} aria-hidden="true" />
      <span className="sst-baixar__rotulo" data-cheio={pct > 55 || estado === 'pronto' || undefined}>
        {estado === 'parado' && (
          <>
            <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2.2" strokeLinecap="round" aria-hidden="true">
              <path d="M12 4v11M7 10l5 5 5-5M5 20h14" />
            </svg>
            {rotulo}
          </>
        )}
        {estado === 'baixando' && `Baixando ${pct}%`}
        {estado === 'pronto' && '✓ Baixado'}
      </span>
    </button>
  );
}

/** Conteúdo de botão "Salvar → texto brilhando → ✓ desenhado" (ConteudoSalvar do Comunicados). */
export function ConteudoSalvar({
  estado,
  rotulo = 'Salvar',
  rotuloSalvando = 'Salvando…',
  rotuloSalvo = 'Salvo',
}: {
  estado: 'parado' | 'salvando' | 'salvo';
  rotulo?: string;
  rotuloSalvando?: string;
  rotuloSalvo?: string;
}) {
  if (estado === 'salvando') return <span className="sst-brilho-claro">{rotuloSalvando}</span>;
  if (estado === 'salvo')
    return (
      <span className="sst-salvo">
        <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="3" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
          <path d="M4 12.5l5 5L20 6.5" />
        </svg>
        {rotuloSalvo}
      </span>
    );
  return <>{rotulo}</>;
}

/** Confete com gravidade e giro, nas cores da marca (item 8). Só para conquistas. */
export function soltarConfete(origem?: HTMLElement | null): void {
  vibrar([15, 30, 15]);
  if (reduzirMovimento()) return;
  const r = origem?.getBoundingClientRect();
  const ox = r ? r.left + r.width / 2 : window.innerWidth / 2;
  const oy = r ? r.top + r.height / 2 : window.innerHeight / 2;
  const c = document.createElement('canvas');
  Object.assign(c.style, { position: 'fixed', inset: '0', width: '100vw', height: '100vh', pointerEvents: 'none', zIndex: '9999' });
  document.body.appendChild(c);
  const a = ajustarCanvas(c);
  if (!a) {
    c.remove();
    return;
  }
  const { ctx, w, h } = a;
  const cores = ['#16a34a', '#4ade80', '#ebe9ad', '#670000', '#ffffff'];
  const ps = Array.from({ length: 120 }, () => {
    const ang = -Math.PI / 2 + (Math.random() - 0.5) * 1.6;
    const v = 6 + Math.random() * 7;
    return {
      x: ox,
      y: oy,
      vx: Math.cos(ang) * v,
      vy: Math.sin(ang) * v,
      r: Math.random() * 6.3,
      vr: (Math.random() - 0.5) * 0.4,
      s: 4 + Math.random() * 5,
      c: cores[Math.floor(Math.random() * cores.length)],
      fase: Math.random() * 6.3,
    };
  });
  let f = 0;
  const quadro = () => {
    ctx.clearRect(0, 0, w, h);
    for (const p of ps) {
      p.vy += 0.22;
      p.vx *= 0.985;
      p.vy *= 0.985;
      p.x += p.vx + Math.sin(f * 0.1 + p.fase);
      p.y += p.vy;
      p.r += p.vr;
      ctx.save();
      ctx.translate(p.x, p.y);
      ctx.rotate(p.r);
      ctx.scale(1, Math.cos(f * 0.15 + p.fase));
      ctx.fillStyle = p.c;
      ctx.fillRect(-p.s / 2, -p.s / 4, p.s, p.s / 2);
      ctx.restore();
    }
    f++;
    if (f < 160) requestAnimationFrame(quadro);
    else c.remove();
  };
  requestAnimationFrame(quadro);
}

/** Assinatura desenhada como caneta (item 9), para a confirmação de assinatura. */
export function AssinaturaDesenhada({ largura = 220 }: { largura?: number }) {
  const caminho = useRef<SVGPathElement>(null);
  useEffect(() => {
    const p = caminho.current;
    if (!p) return;
    const L = p.getTotalLength();
    p.style.strokeDasharray = `${L}`;
    p.style.strokeDashoffset = `${L}`;
    p.getBoundingClientRect();
    p.style.transition = reduzirMovimento() ? 'none' : 'stroke-dashoffset 1.6s cubic-bezier(.45,.05,.35,1)';
    p.style.strokeDashoffset = '0';
  }, []);
  return (
    <svg className="sst-assinatura" viewBox="0 0 280 110" width={largura} aria-hidden="true">
      <path
        ref={caminho}
        d="M14 76c18-40 30-52 36-44s-14 52-4 50 22-46 30-40-6 34 4 34 16-26 24-24 2 22 12 20 14-18 22-16-4 18 8 16c18-4 30-20 44-22s10 16 24 12 22-10 46-8"
      />
    </svg>
  );
}

/**
 * Leitura de digital (Microanimações, 10/12/2026): a digital vai ficando verde de baixo para cima
 * enquanto o leitor captura; `conferindo` faz uma linha de leitura passar por ela.
 */
export function LeituraDigital({ texto, conferindo }: { texto: string; conferindo?: boolean }) {
  return (
    <div className="sst-leitura-digital" role="status" aria-live="polite">
      <span className="sst-leitura-digital__dedo" data-conferindo={conferindo || undefined}>
        <svg viewBox="0 0 24 24" width="44" height="44" fill="none" stroke="currentColor" strokeWidth="1.4" strokeLinecap="round" aria-hidden="true">
          <path d="M12 3a8 8 0 0 0-8 8v2" />
          <path d="M20 13v-2a8 8 0 0 0-3-6.2" />
          <path d="M8 21c-1-2-1.5-4-1.5-7a5.5 5.5 0 0 1 11 0v1" />
          <path d="M12 21c-1-2.2-1.5-4.5-1.5-7a1.5 1.5 0 0 1 3 0c0 2.6.6 4.7 1.6 6.4" />
          <path d="M17.5 18.5c.3-1 .5-2.1.5-3.5" />
        </svg>
        {conferindo && <span className="sst-varredura" />}
      </span>
      <span>{texto}</span>
    </div>
  );
}
