import { useEffect, useLayoutEffect, useRef } from 'react';
import { Link } from 'react-router-dom';
import { makeStyles, mergeClasses } from '@fluentui/react-components';
import { designTokens } from '@ui';

// Subitens (seções ?secao=) do módulo aberto no rail — redesenho de 30/11/2026, mockup
// docs/mockups/sidebar-subitens-2026-11-30.html. Mesmas cores do app:
// - trilho cinza alinhado ao centro do ícone do módulo (item expandido: 8 + 12 + 11 = 31 px);
// - seção ativa em verde (marcador sobre o trilho, texto e fundo clarinho com --sst-acao-marca-*),
//   no lugar da barrinha vinho que destoava do módulo verde;
// - marcador e fundo deslizam com as mesmas molas do indicador principal (usePilulaRail);
// - nome longo quebra em duas linhas em vez de reticências.
const useStyles = makeStyles({
  lista: {
    position: 'relative',
    display: 'flex',
    flexDirection: 'column',
    gap: '2px',
    margin: '4px 8px 8px 8px',
    paddingLeft: '30px',
    flexShrink: 0,
  },
  trilho: {
    position: 'absolute',
    left: '22px',
    top: '4px',
    bottom: '4px',
    width: '1.5px',
    borderRadius: '2px',
    backgroundColor: designTokens.colorRailBorder,
  },
  marcador: {
    position: 'absolute',
    left: '21px',
    top: 0,
    width: '3.5px',
    height: '20px',
    borderRadius: '3px',
    backgroundColor: designTokens.colorRailActiveBackground,
    willChange: 'transform, height',
  },
  fundo: {
    position: 'absolute',
    left: '27px',
    right: 0,
    top: 0,
    height: '32px',
    borderRadius: '7px',
    backgroundColor: 'var(--sst-acao-marca-wash)',
    willChange: 'transform, height',
  },
  subitem: {
    position: 'relative',
    zIndex: 1,
    minHeight: '32px',
    display: 'flex',
    alignItems: 'center',
    padding: '6px 10px',
    borderRadius: '7px',
    fontSize: '13.5px',
    lineHeight: 1.3,
    color: designTokens.colorRailInk,
    opacity: 0.9,
    textDecoration: 'none',
    transition: 'opacity 0.15s ease, color 0.15s ease, background-color 0.15s ease',
    animationName: {
      from: { opacity: 0, transform: 'translateX(-6px)' },
    },
    animationDuration: '0.32s',
    animationTimingFunction: 'cubic-bezier(0.2, 0.9, 0.3, 1.2)',
    animationFillMode: 'both',
    ':hover': {
      opacity: 1,
      backgroundColor: 'color-mix(in srgb, var(--sst-color-primary) 8%, transparent)',
    },
    ':focus-visible': { outline: '2px solid var(--sst-acao-marca-tinta)', outlineOffset: '-2px' },
    '@media (prefers-reduced-motion: reduce)': { animationName: 'none' },
  },
  subitemAtivo: {
    opacity: 1,
    color: 'var(--sst-acao-marca-tinta)',
    fontWeight: 600,
    ':hover': { backgroundColor: 'transparent' },
  },
});

type Mola = { x: number; v: number; alvo: number; k: number; d: number };
const LEAD = { k: 640, d: 38 };
const TRAIL = { k: 190, d: 19 };
const nova = (): Mola => ({ x: 0, v: 0, alvo: 0, ...LEAD });
function passo(m: Mola, dt: number) {
  const sub = Math.max(1, Math.ceil(dt * 120));
  const h = dt / sub;
  for (let i = 0; i < sub; i++) {
    m.v += (-m.k * (m.x - m.alvo) - m.d * m.v) * h;
    m.x += m.v * h;
  }
}
const parada = (m: Mola) => Math.abs(m.x - m.alvo) < 0.05 && Math.abs(m.v) < 0.05;

export type SecaoRail = { valor: string; rotulo: string; rota: string };

export function SubitensRail({
  secoes,
  valorAtivo,
  rotuloModulo,
  aoClicar,
}: {
  secoes: SecaoRail[];
  valorAtivo: string | undefined;
  rotuloModulo: string;
  aoClicar: () => void;
}) {
  const estilos = useStyles();
  const listaRef = useRef<HTMLDivElement>(null);
  const marcadorRef = useRef<HTMLDivElement>(null);
  const fundoRef = useRef<HTMLDivElement>(null);
  const est = useRef({ mt: nova(), mb: nova(), ft: nova(), fb: nova(), raf: 0, ultimo: 0, iniciado: false });

  function desenhar() {
    const s = est.current;
    const m = marcadorRef.current;
    const f = fundoRef.current;
    if (!m || !f) return;
    m.style.transform = `translateY(${s.mt.x}px)`;
    m.style.height = `${Math.max(8, s.mb.x - s.mt.x)}px`;
    f.style.transform = `translateY(${s.ft.x}px)`;
    f.style.height = `${Math.max(16, s.fb.x - s.ft.x)}px`;
  }

  function animar(agora: number) {
    const s = est.current;
    const dt = Math.min(0.05, (agora - (s.ultimo || agora)) / 1000);
    s.ultimo = agora;
    const molas = [s.mt, s.mb, s.ft, s.fb];
    molas.forEach((m) => passo(m, dt));
    desenhar();
    if (molas.every(parada)) {
      molas.forEach((m) => { m.x = m.alvo; m.v = 0; });
      desenhar();
      s.raf = 0;
      return;
    }
    s.raf = requestAnimationFrame(animar);
  }

  function posicionar(animado: boolean) {
    const s = est.current;
    const lista = listaRef.current;
    const m = marcadorRef.current;
    const f = fundoRef.current;
    if (!lista || !m || !f) return;
    const el = lista.querySelector<HTMLElement>('[aria-current="page"]');
    m.style.opacity = f.style.opacity = el ? '1' : '0';
    if (!el) return;
    const y = el.offsetTop;
    const h = el.offsetHeight;
    const cy = y + h / 2;
    const alvos: Array<[Mola, Mola, number, number]> = [
      [s.mt, s.mb, cy - 10, cy + 10],
      [s.ft, s.fb, y, y + h],
    ];
    const reduz = window.matchMedia?.('(prefers-reduced-motion: reduce)').matches;
    if (!animado || !s.iniciado || reduz) {
      alvos.forEach(([t, b, a, z]) => {
        t.x = t.alvo = a; b.x = b.alvo = z; t.v = b.v = 0;
      });
      s.iniciado = true;
      desenhar();
      return;
    }
    alvos.forEach(([t, b, a, z]) => {
      const desce = a > t.alvo;
      Object.assign(t, desce ? TRAIL : LEAD, { alvo: a });
      Object.assign(b, desce ? LEAD : TRAIL, { alvo: z });
    });
    if (!s.raf) {
      s.ultimo = 0;
      s.raf = requestAnimationFrame(animar);
    }
    // Aba em segundo plano não roda requestAnimationFrame: salta direto para não ficar preso.
    window.setTimeout(() => {
      if (s.raf && performance.now() - s.ultimo > 200) {
        cancelAnimationFrame(s.raf);
        s.raf = 0;
        [s.mt, s.mb, s.ft, s.fb].forEach((mm) => { mm.x = mm.alvo; mm.v = 0; });
        desenhar();
      }
    }, 600);
  }

  useLayoutEffect(() => {
    posicionar(true);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [valorAtivo]);

  // Fonte carregando ou largura mudando pode trocar a altura dos itens (quebra de linha).
  useEffect(() => {
    const lista = listaRef.current;
    if (!lista || typeof ResizeObserver === 'undefined') return;
    const obs = new ResizeObserver(() => {
      if (!est.current.raf) posicionar(false);
    });
    obs.observe(lista);
    return () => {
      obs.disconnect();
      if (est.current.raf) cancelAnimationFrame(est.current.raf);
    };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  return (
    <div ref={listaRef} className={estilos.lista} role="group" aria-label={`Seções de ${rotuloModulo}`}>
      <div className={estilos.trilho} aria-hidden="true" />
      <div ref={fundoRef} className={estilos.fundo} aria-hidden="true" />
      <div ref={marcadorRef} className={estilos.marcador} aria-hidden="true" />
      {secoes.map((secao, i) => {
        const ativa = valorAtivo === secao.valor;
        return (
          <Link
            key={secao.valor}
            to={secao.rota}
            aria-current={ativa ? 'page' : undefined}
            onClick={aoClicar}
            className={mergeClasses(estilos.subitem, ativa && estilos.subitemAtivo)}
            style={{ animationDelay: `${i * 35}ms` }}
          >
            {secao.rotulo}
          </Link>
        );
      })}
    </div>
  );
}
