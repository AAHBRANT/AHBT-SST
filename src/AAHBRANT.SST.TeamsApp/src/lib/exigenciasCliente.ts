import { API_BASE_URL } from './apiBase';
import { montarHeadersAuth } from './authHeaders';

// Exigências de SSMA da InterCement (22/12/2026) — só para obra com a opção ligada. Exige conexão: prazo e
// comprovante de envio não entram na fila offline.
export const tipoDocumentoLabel: Record<number, string> = {
  1: 'ART', 2: 'LTCAT', 3: 'PPR', 4: 'PCA', 5: 'Laudo de insalubridade/periculosidade', 6: 'Análise ergonômica (AET)',
  9: 'Plano de demolição', 10: 'Termo de compromisso', 99: 'Outro',
};
export const situacaoBancoDocLabel: Record<number, string> = { 1: 'Não enviado', 2: 'Enviado', 3: 'Aprovado', 4: 'Reprovado' };
export const nivelDesvioLabel: Record<number, string> = { 1: 'Leve', 2: 'Média', 3: 'Grave', 4: 'Gravíssima' };
export const resultadoDesvioLabel: Record<number, string> = { 1: 'Em análise', 2: 'Penalidade mantida', 3: 'Penalidade cancelada' };
export const Origem = { Notificacao: 1, Autodeclaracao: 2 } as const;

export interface DocumentoExigencia {
  id: string; tipo: number; titulo: string; numero?: string | null; responsavelTecnico?: string | null;
  dataEmissao?: string | null; dataValidade?: string | null; situacao: number; dataEnvio?: string | null;
  motivoReprovacao?: string | null; observacoes?: string | null; arquivoNome?: string | null;
}
export interface CompetenciaExigencia {
  ano: number; mes: number; abertura: string; prazo: string; situacao: number; dataEnvio?: string | null;
  motivoReprovacao?: string | null; observacoes?: string | null; diasAtraso: number; mesesSeguidosEmAtraso: number;
  multaPercentual: number; consequencia?: string | null; pendente: boolean; enviadoAntesDaAbertura: boolean;
}
export interface InfracaoCliente { codigo: string; nivel?: number | null; descricao: string; textoCompleto: string }
export interface DesvioExigencia {
  id: string; origem: number; codigo: string; infracao?: string | null; nivel: number; dataConstatacao: string; local?: string | null;
  descricao: string; medidaImediata?: string | null; dataNotificacao?: string | null; prazoDefesa?: string | null; dataDefesa?: string | null;
  defesa?: string | null; resultado: number; dataComunicacao?: string | null; comunicadoA?: string | null; evidenciaNome?: string | null;
  reincidencia: number; salariosMinimos: number; consequencia?: string | null; riscoBloqueioCadastral: boolean; isento: boolean; pendenciasIsencao: string[];
}
export type CamposFormulario = Record<string, string | number | File | null | undefined>;

export const criarChamada = (base: string) => async (caminho: string, init: RequestInit = {}): Promise<Response> => {
  const headers: Record<string, string> = { ...(await montarHeadersAuth()) as Record<string, string> };
  if (typeof init.body === 'string') headers['Content-Type'] = 'application/json';
  const r = await fetch(`${API_BASE_URL}${base}${caminho}`, { ...init, headers });
  if (!r.ok) {
    const c = await r.json().catch(() => null);
    const validacao = c?.errors ? Object.values(c.errors as Record<string, string[]>).flat().join(' ') : null;
    throw new Error(validacao || c?.erro || c?.detail || c?.title || `Não foi possível concluir (HTTP ${r.status}).`);
  }
  return r;
};
const chamar = criarChamada('/api/exigencias-cliente');
const ler = async <T>(caminho: string) => (await chamar(caminho)).json() as Promise<T>;
function formulario(campos: CamposFormulario) {
  const f = new FormData();
  for (const [k, v] of Object.entries(campos)) if (v !== null && v !== undefined && v !== '') f.append(k, v instanceof File ? v : String(v));
  return f;
}
const salvar = (tipo: 'documentos' | 'desvios') => async (obraId: string, id: string | null, campos: CamposFormulario) => {
  await chamar(`/obras/${obraId}/${tipo}${id ? `/${id}` : ''}`, { method: id ? 'PUT' : 'POST', body: formulario(campos) });
};

export const exigenciasCliente = {
  definirAtivacao: (obraId: string, ativa: boolean, desde: string | null) =>
    chamar(`/obras/${obraId}/ativacao`, { method: 'PUT', body: JSON.stringify({ ativa, desde }) }),
  infracoes: () => ler<InfracaoCliente[]>('/infracoes'),
  documentos: (obraId: string) => ler<DocumentoExigencia[]>(`/obras/${obraId}/documentos`),
  salvarDocumento: salvar('documentos'),
  excluirDocumento: (id: string) => chamar(`/documentos/${id}`, { method: 'DELETE' }),
  baixarDocumento: async (id: string) => (await chamar(`/documentos/${id}/arquivo`)).blob(),
  competencias: (obraId: string) => ler<CompetenciaExigencia[]>(`/obras/${obraId}/competencias`),
  atualizarCompetencia: (obraId: string, ano: number, mes: number, d: { situacao: number; dataEnvio: string | null; motivoReprovacao: string | null; observacoes: string | null }) =>
    chamar(`/obras/${obraId}/competencias/${ano}/${mes}`, { method: 'PUT', body: JSON.stringify(d) }),
  desvios: (obraId: string) => ler<DesvioExigencia[]>(`/obras/${obraId}/desvios`),
  salvarDesvio: salvar('desvios'),
  excluirDesvio: (id: string) => chamar(`/desvios/${id}`, { method: 'DELETE' }),
  baixarEvidencia: async (id: string) => (await chamar(`/desvios/${id}/evidencia`)).blob(),
};

export const dataBr = (iso?: string | null) => (iso ? iso.slice(0, 10).split('-').reverse().join('/') : '—');

export function diasAte(iso: string) {
  const [a, m, d] = iso.slice(0, 10).split('-').map(Number);
  const hoje = new Date();
  return Math.round((Date.UTC(a, m - 1, d) - Date.UTC(hoje.getFullYear(), hoje.getMonth(), hoje.getDate())) / 86400000);
}
