import { API_BASE_URL } from './apiBase';
import { montarHeadersAuth } from './authHeaders';

export type DecisaoObraGNesis = 'Pendente' | 'Ativada' | 'NaoEhObra';

export interface ObraGNesis {
  id: string;
  codigo: string;
  nome: string;
  nomeCompleto: string | null;
  statusGNesis: string;
  local: string | null;
  decisao: DecisaoObraGNesis;
  decisaoAutomatica: boolean;
  obraId: string | null;
  obraCodigo: string | null;
  decididaEmUtc: string | null;
  pareceAdministrativa: boolean;
  arquivadaNoGNesis: boolean;
}

// Decisão administrativa exige conexão; não enfileirar/reexecutar em sincronização offline.
async function request<T>(path: string, method = 'GET'): Promise<T> {
  const response = await fetch(`${API_BASE_URL}/api/integracoes/gnesis/obras${path}`, {
    method, headers: { 'Content-Type': 'application/json', ...await montarHeadersAuth() },
  });
  if (!response.ok) {
    const data = await response.json().catch(() => null);
    throw new Error(data?.erro ?? data?.title ?? `Não foi possível acessar as obras do G-NESIS (HTTP ${response.status}).`);
  }
  return response.json();
}

export const gnesisObras = {
  listar: () => request<ObraGNesis[]>(''),
  ativar: (id: string) => request<ObraGNesis>(`/${id}/ativar`, 'POST'),
  naoEhObra: (id: string) => request<ObraGNesis>(`/${id}/nao-e-obra`, 'POST'),
  desfazer: (id: string) => request<ObraGNesis>(`/${id}/desfazer`, 'POST'),
};
