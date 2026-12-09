// "Como comprovar" uma nova ação do plano da ocorrência (09/12/2026): só três caminhos na criação —
// Inspeção (padrão; a inspeção específica é escolhida depois pelo botão da linha), DDS (agendado para o
// dia seguinte) ou Reunião (a reunião de análise da ocorrência). Treinamento e EPI saíram da criação, mas
// ações antigas desses tipos continuam valendo. Funções puras (sem imports) para rodar em tests-unit/.
export type ComoComprovar = 'Inspecao' | 'Dds' | 'Reuniao';

export const rotuloComoComprovar: Record<ComoComprovar, string> = {
  Inspecao: 'Inspeção',
  Dds: 'DDS',
  Reuniao: 'Reunião',
};

function normalizar(texto: string) {
  return texto.normalize('NFD').replace(/[̀-ͯ]/g, '').toLowerCase();
}

// Radicais: cobrem as flexões (orientar/orientação, conscientizar/conscientização, treinar/treinamento...).
const RADICAIS_DDS = ['orient', 'conscientiz', 'reforc', 'comunic', 'trein'];
const RADICAIS_REUNIAO = ['analisar causa', 'analise de causa', 'analise da causa', 'analise das causa', 'discut', 'alinha', 'gestao', 'cipa'];

// Sugestão pelo texto da descrição. Reunião tem precedência: "alinhar com a gestão e orientar a equipe"
// pede a conversa antes do DDS.
export function sugerirComoComprovar(descricao: string): ComoComprovar {
  const t = normalizar(descricao);
  if (RADICAIS_REUNIAO.some((r) => t.includes(r))) return 'Reuniao';
  if (RADICAIS_DDS.some((r) => t.includes(r))) return 'Dds';
  return 'Inspecao';
}

function isoLocal(d: Date) {
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
}

// Prazo sugerido (editável) em yyyy-MM-dd: DDS = dia seguinte; Inspeção = hoje + 2 dias; Reunião = a data
// da reunião de análise já agendada (sem reunião, fica vazio até o agendamento).
export function prazoSugerido(como: ComoComprovar, hoje: Date, inicioReuniao?: string | null): string {
  if (como === 'Reuniao') return inicioReuniao ? inicioReuniao.slice(0, 10) : '';
  const d = new Date(hoje.getFullYear(), hoje.getMonth(), hoje.getDate());
  d.setDate(d.getDate() + (como === 'Dds' ? 1 : 2));
  return isoLocal(d);
}
