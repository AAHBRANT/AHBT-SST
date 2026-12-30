import { criarChamada } from './exigenciasCliente';

// PFACS da InterCement (30/12/2026), formulário BR-ST-RE-058 V.8. Exige conexão, como as demais exigências.
export interface RiscoPfacs { perigo: string; medidas: string }
export interface EtapaPfacs { titulo: string; passos: string; nota: string; riscos: RiscoPfacs[] }
export interface AssinantePfacs { nome: string; cargo: string }
export interface ExecutantePfacs { trabalhadorId?: string | null; nome: string; areaEmpresa: string }
export interface ConteudoPfacs {
  empresaContratada: string;
  atividadesCriticas: string[];
  participantes: { nome: string; empresa: string }[];
  escopo: string;
  turnos: string;
  recursosHumanos: { cargo: string; quantidade: number; empresa: string; horario: string }[];
  responsaveis: { nome: string; cargo: string; empresa: string; turno: string }[];
  semTerceiros: boolean;
  terceiros: { nome: string; especialidade: string; comprovacao: string }[];
  premissas: string;
  riscosPremissas: RiscoPfacs[];
  etapas: EtapaPfacs[];
  ferramentasManuais: string;
  ferramentasEletricas: string;
  equipamentosEspeciais: string;
  equipamentosResgate: string;
  epcs: string;
  epis: string;
  normas: string;
  planoEmergencia: string;
  liderancas: { momento: string; nomes: string; frequencia: string }[];
  comentarios: string;
  elaborador: AssinantePfacs;
  aprovador: AssinantePfacs;
  aprovadorSst: AssinantePfacs;
  cienciaArea: AssinantePfacs;
  cienciaSst: AssinantePfacs;
  executantes: ExecutantePfacs[];
}
export interface Pfacs {
  id: string; obraId: string; obraNome: string; numero: string; revisao: number; atividadeId?: string | null; atividadeNome: string;
  area?: string | null; equipamento?: string | null; rotineira: boolean; dataElaboracao: string; dataVencimento?: string | null;
  conteudo: ConteudoPfacs;
  anexos: { id: string; tipo: number; arquivoNome: string }[];
  atividades: { codigo: string; texto: string; marcada: boolean }[];
  anexosExigidos: { tipo: number; rotulo: string; enviado: boolean }[];
  pendencias: { passo: number; texto: string }[];
  versao: string;
}
export interface PfacsResumo {
  id: string; numero: string; revisao: number; atividadeNome: string; area?: string | null; dataElaboracao: string;
  dataVencimento?: string | null; atividadesCriticas: string[]; pendencias: number;
}
export const ANEXO_OUTRO = 99;

const chamar = criarChamada('/api/pfacs');
const ler = async <T>(caminho: string, init?: RequestInit) => (await chamar(caminho, init)).json() as Promise<T>;
const corpo = (method: string, d: unknown): RequestInit => ({ method, body: JSON.stringify(d) });

export const pfacsApi = {
  listar: (obraId: string) => ler<PfacsResumo[]>(`/obras/${obraId}`),
  criar: (obraId: string, d: { atividadeId?: string | null; atividadeNome?: string | null; copiarDeId?: string | null }) =>
    ler<{ id: string }>(`/obras/${obraId}`, corpo('POST', d)),
  obter: (id: string) => ler<Pfacs>(`/${id}`),
  salvar: (p: Pfacs) => chamar(`/${p.id}`, corpo('PUT', {
    atividadeNome: p.atividadeNome, area: p.area, equipamento: p.equipamento, rotineira: p.rotineira, revisao: p.revisao,
    dataElaboracao: p.dataElaboracao, dataVencimento: p.dataVencimento || null, conteudo: p.conteudo, versao: p.versao,
  })),
  sugerir: (id: string, trabalhadorIds: string[], atividadesCriticas: string[]) =>
    ler<{ conteudo: ConteudoPfacs; avisos: string[] }>(`/${id}/sugestao`, corpo('POST', { trabalhadorIds, atividadesCriticas })),
  excluir: (id: string) => chamar(`/${id}`, { method: 'DELETE' }),
  anexar: (id: string, tipo: number, arquivo: File) => {
    const f = new FormData();
    f.append('tipo', String(tipo));
    f.append('arquivo', arquivo);
    return chamar(`/${id}/anexos`, { method: 'POST', body: f });
  },
  removerAnexo: (id: string, anexoId: string) => chamar(`/${id}/anexos/${anexoId}`, { method: 'DELETE' }),
  baixarAnexo: async (id: string, anexoId: string) => (await chamar(`/${id}/anexos/${anexoId}`)).blob(),
  pdf: async (id: string) => (await chamar(`/${id}/pdf`)).blob(),
};

const vazio = (v: unknown) => v === null || v === undefined || (typeof v === 'string' ? v.trim() === '' : Array.isArray(v) && v.length === 0);

const rotulos: Partial<Record<keyof ConteudoPfacs, string>> = {
  escopo: 'escopo', recursosHumanos: 'recursos humanos', responsaveis: 'responsáveis', terceiros: 'terceiros', etapas: 'etapas e riscos',
  ferramentasManuais: 'ferramentas manuais', ferramentasEletricas: 'ferramentas elétricas', equipamentosEspeciais: 'equipamentos especiais',
  epcs: 'EPC', epis: 'EPI', normas: 'normas', planoEmergencia: 'contatos de emergência',
};

/** Completa só o que está em branco: nada que a pessoa escreveu é trocado. */
export function completarVazios(atual: ConteudoPfacs, sugestao: ConteudoPfacs) {
  const novo = { ...atual };
  const preenchidos: string[] = [];
  for (const [chave, rotulo] of Object.entries(rotulos) as [keyof ConteudoPfacs, string][]) {
    if (chave === 'terceiros' && atual.semTerceiros) continue;
    if (!vazio(atual[chave]) || vazio(sugestao[chave])) continue;
    Object.assign(novo, { [chave]: sugestao[chave] });
    preenchidos.push(rotulo);
  }
  return { novo, preenchidos };
}
