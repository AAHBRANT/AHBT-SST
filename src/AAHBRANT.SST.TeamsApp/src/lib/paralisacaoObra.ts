// Regras puras de paralisação de obra (sem dependências de runtime — só `import type`),
// para que os indicadores (DDS do dia, tendência, ranking) não contem obra parada como falta.
// Datas no formato "yyyy-MM-dd" (aceita também ISO completo; usa só os 10 primeiros caracteres).
// Rodar testes: node --test tests-unit/paralisacaoObra.test.ts
import type { Obra, ParalisacaoObra, PeriodoParalisacao } from './api';

export const rotulosMotivoParalisacao: Record<number, string> = {
  1: 'Recesso/férias coletivas',
  2: 'Chuva/clima',
  3: 'Embargo/interdição',
  4: 'Falta de material',
  5: 'Decisão do cliente',
  6: 'Outro',
};

export function rotuloMotivoParalisacao(motivo: number | null | undefined): string {
  if (motivo == null) return 'Motivo não informado';
  return rotulosMotivoParalisacao[motivo] ?? 'Outro';
}

function dia(valor: string): string {
  return valor.slice(0, 10);
}

/** Período [inicio, retorno) — o dia do retorno já conta como operando. */
export function periodoCobreDia(periodo: PeriodoParalisacao, data: string): boolean {
  const d = dia(data);
  if (dia(periodo.inicio) > d) return false;
  return periodo.retorno == null || d < dia(periodo.retorno);
}

type ObraComPeriodos = Pick<Obra, 'periodosParalisacao'>;

export function obraParalisadaNoDia(obra: ObraComPeriodos, data: string): boolean {
  return (obra.periodosParalisacao ?? []).some((p) => periodoCobreDia(p, data));
}

export function obrasOperandoNoDia<T extends ObraComPeriodos>(obras: readonly T[], data: string): T[] {
  return obras.filter((o) => !obraParalisadaNoDia(o, data));
}

/** Quantos dias de [inicio, fim] (inclusivo) a obra ficou paralisada. */
export function diasParalisadosEntre(obra: ObraComPeriodos, inicio: string, fim: string): number {
  const ini = new Date(`${dia(inicio)}T12:00:00Z`);
  const end = new Date(`${dia(fim)}T12:00:00Z`);
  let total = 0;
  for (let d = ini; d <= end; d = new Date(d.getTime() + 86_400_000)) {
    if (obraParalisadaNoDia(obra, d.toISOString().slice(0, 10))) total++;
  }
  return total;
}

export function formatarDiaMes(data: string): string {
  const [, m, d] = dia(data).split('-');
  return `${d}/${m}`;
}

/** Texto do selo/banner. `hoje` define se a paralisação já começou ou está agendada. */
export function textoSeloParalisacao(
  p: Pick<ParalisacaoObra, 'dataInicio' | 'dataRetornoPrevista' | 'motivo' | 'motivoDescricao'>,
  hoje: string,
): string {
  const motivo = p.motivoDescricao || rotuloMotivoParalisacao(p.motivo);
  const agendada = dia(p.dataInicio) > dia(hoje);
  const partes = [
    agendada
      ? `Paralisação agendada para ${formatarDiaMes(p.dataInicio)}`
      : `Obra paralisada desde ${formatarDiaMes(p.dataInicio)}`,
    motivo,
  ];
  if (p.dataRetornoPrevista) partes.push(`retorno previsto ${formatarDiaMes(p.dataRetornoPrevista)}`);
  return partes.join(' — ');
}

/** Data de hoje (fuso local do navegador) em "yyyy-MM-dd". */
export function hojeIso(agora: Date = new Date()): string {
  const y = agora.getFullYear();
  const m = String(agora.getMonth() + 1).padStart(2, '0');
  const d = String(agora.getDate()).padStart(2, '0');
  return `${y}-${m}-${d}`;
}
