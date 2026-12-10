import { useRef, useState } from 'react';
import { reduzirMovimento, vibrar } from './comum';

const SEGURAR_MS = 1000;

/**
 * Lixeirinha (artefato Microanimações v4, item 3): só o ícone, sem a palavra "Excluir".
 * - Mouse/dedo perto: a tampa abre.
 * - Segurar 1 s: o botão enche de vermelho e exclui (soltou antes = nada). Vibra no celular.
 * - Ao excluir, a linha (o ancestral com [data-linha], <tr> ou <li>) vira pó e voa.
 * - Teclado: Enter/Espaço chama `aoConfirmarTeclado` (abre a confirmação de sempre).
 * `aoExcluir` só roda depois do pó; quem chama cuida do Desfazer/aviso.
 */
export function BotaoLixeira({
  rotulo,
  aoExcluir,
  aoConfirmarTeclado,
  desabilitado,
}: {
  /** Texto para leitor de tela, ex.: "Excluir ação: Isolar área". */
  rotulo: string;
  aoExcluir: () => void;
  /** Teclado não "segura": abre a confirmação. Sem ela, Enter exclui direto. */
  aoConfirmarTeclado?: () => void;
  desabilitado?: boolean;
}) {
  const [segurando, setSegurando] = useState(false);
  const temporizador = useRef<number | undefined>(undefined);
  const botao = useRef<HTMLButtonElement>(null);

  function soltar() {
    window.clearTimeout(temporizador.current);
    setSegurando(false);
  }

  function excluirComPo() {
    vibrar([20, 40, 30]);
    const linha = botao.current?.closest<HTMLElement>('[data-linha], tr, li');
    if (!linha || reduzirMovimento()) {
      aoExcluir();
      return;
    }
    virarPo(linha).then(aoExcluir);
  }

  return (
    <button
      ref={botao}
      type="button"
      className="sst-lixeira"
      data-segurando={segurando || undefined}
      aria-label={rotulo}
      title="Segure para excluir"
      disabled={desabilitado}
      onPointerDown={(e) => {
        if (e.button !== 0) return;
        e.preventDefault();
        setSegurando(true);
        vibrar(8);
        temporizador.current = window.setTimeout(() => {
          setSegurando(false);
          excluirComPo();
        }, SEGURAR_MS);
      }}
      onPointerUp={soltar}
      onPointerLeave={soltar}
      onPointerCancel={soltar}
      onKeyDown={(e) => {
        if (e.key !== 'Enter' && e.key !== ' ') return;
        e.preventDefault();
        if (aoConfirmarTeclado) aoConfirmarTeclado();
        else excluirComPo();
      }}
      onClick={(e) => e.preventDefault()}
    >
      <span className="sst-lixeira__enche" aria-hidden="true" />
      <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" aria-hidden="true">
        <g className="sst-lixeira__tampa">
          <path d="M3 6h18" />
          <path d="M9 6V4h6v2" />
        </g>
        <path d="M5 6l1 14a2 2 0 0 0 2 2h8a2 2 0 0 0 2-2l1-14" />
        <path d="M10 11v6M14 11v6" />
      </svg>
    </button>
  );
}

/**
 * Desintegra um elemento em pó (estilo Codrops Particle Effects Buttons): o elemento some, e
 * pontinhos da borda e do texto voam da esquerda para a direita; depois a altura fecha.
 */
export function virarPo(el: HTMLElement): Promise<void> {
  return new Promise((resolver) => {
    const r = el.getBoundingClientRect();
    const dpr = Math.min(window.devicePixelRatio || 1, 2);
    const c = document.createElement('canvas');
    const folga = 140;
    Object.assign(c.style, {
      position: 'fixed',
      left: `${r.left}px`,
      top: `${r.top - folga / 2}px`,
      width: `${r.width + folga}px`,
      height: `${r.height + folga}px`,
      pointerEvents: 'none',
      zIndex: '9999',
    });
    c.width = (r.width + folga) * dpr;
    c.height = (r.height + folga) * dpr;
    document.body.appendChild(c);
    const ctx = c.getContext('2d');
    if (!ctx) {
      c.remove();
      resolver();
      return;
    }
    ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
    const cor = getComputedStyle(el).color || 'rgb(28,25,23)';
    type P = { x: number; y: number; vx: number; vy: number; atraso: number; a: number; c: string };
    const ps: P[] = [];
    for (let y = 0; y < r.height; y += 3) {
      for (let x = 0; x < r.width; x += 3) {
        const borda = y < 2 || y > r.height - 3 || x < 2 || x > r.width - 3;
        const texto = x > 12 && x < r.width * 0.6 && y > r.height * 0.2 && y < r.height * 0.8 && Math.random() < 0.3;
        if (!borda && !texto && Math.random() > 0.12) continue;
        ps.push({
          x,
          y: y + folga / 2,
          vx: 0,
          vy: 0,
          atraso: (x / r.width) * 30 + Math.random() * 12,
          a: 1,
          c: texto ? cor : borda ? 'rgb(200,190,180)' : 'rgb(235,233,173)',
        });
      }
    }
    el.style.visibility = 'hidden';
    let f = 0;
    const quadro = () => {
      ctx.clearRect(0, 0, c.width, c.height);
      let vivos = 0;
      for (const p of ps) {
        if (f > p.atraso) {
          p.vx += (Math.random() - 0.3) * 0.5 + 0.25;
          p.vy += (Math.random() - 0.6) * 0.45;
          p.x += p.vx;
          p.y += p.vy;
          p.a -= 0.02;
        }
        if (p.a > 0) {
          vivos++;
          ctx.globalAlpha = p.a;
          ctx.fillStyle = p.c;
          ctx.fillRect(p.x, p.y, 2, 2);
        }
      }
      f++;
      if (vivos && f < 120) requestAnimationFrame(quadro);
      else {
        c.remove();
        el.style.visibility = '';
        resolver();
      }
    };
    requestAnimationFrame(quadro);
  });
}
