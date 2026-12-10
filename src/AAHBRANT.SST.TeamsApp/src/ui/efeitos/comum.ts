// Utilitários das microanimações (Fase 1 do design system, 09/12/2026 — artefato "Microanimações v4").
// Tudo em canvas/CSS, sem pacote novo. Respeita "reduzir movimento" do sistema.

export function reduzirMovimento(): boolean {
  return typeof window !== 'undefined' && window.matchMedia('(prefers-reduced-motion: reduce)').matches;
}

/** Vibração curta no celular (Android). iPhone e desktop ignoram sem erro. */
export function vibrar(padrao: number | number[]): void {
  try {
    navigator.vibrate?.(padrao);
  } catch {
    /* sem suporte */
  }
}

/** Ajusta o canvas à densidade da tela e devolve o contexto já escalado. */
export function ajustarCanvas(canvas: HTMLCanvasElement): { ctx: CanvasRenderingContext2D; w: number; h: number } | null {
  const r = canvas.getBoundingClientRect();
  const dpr = Math.min(window.devicePixelRatio || 1, 2);
  canvas.width = Math.max(1, Math.round(r.width * dpr));
  canvas.height = Math.max(1, Math.round(r.height * dpr));
  const ctx = canvas.getContext('2d');
  if (!ctx) return null;
  ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
  return { ctx, w: r.width, h: r.height };
}

export const CORES_EFEITO = {
  vinho: '#670000',
  verde: '#16a34a',
  verdeClaro: '#4ade80',
  bege: '#ebe9ad',
  vermelho: '#dc2626',
} as const;

// Linha que pediu a exclusão (Microanimações, 10/12/2026): o botão Excluir marca a linha e a
// confirmação de exclusão, ao confirmar, desfaz essa linha em pó. Vale por 60 s.
let alvoExclusao: { el: HTMLElement; em: number } | null = null;
export function marcarAlvoExclusao(botao: HTMLElement | null): void {
  const el = botao?.closest<HTMLElement>('[data-linha], tr, li, [role="row"]');
  alvoExclusao = el ? { el, em: Date.now() } : null;
}
export function consumirAlvoExclusao(): HTMLElement | null {
  const a = alvoExclusao;
  alvoExclusao = null;
  return a && Date.now() - a.em < 60_000 && document.contains(a.el) ? a.el : null;
}
