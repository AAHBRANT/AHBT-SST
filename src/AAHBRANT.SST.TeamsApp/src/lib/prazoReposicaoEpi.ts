import { API_BASE_URL } from './apiBase';
import { montarHeadersAuth } from './authHeaders';

export interface PrazoReposicaoObra {
  obraId: string;
  obraNome: string;
  dias: number;
  calculado: boolean;
  pedidosMedidos: number;
  calculadoEmUtc: string | null;
}

export interface PrazoReposicaoConfiguracao {
  padraoDias: number;
  alteradoEmUtc: string | null;
  alteradoPor: string | null;
  obras: PrazoReposicaoObra[];
}

async function request<T>(path: string, method = 'GET', body?: unknown): Promise<T> {
  const response = await fetch(`${API_BASE_URL}/api/administracao/prazo-reposicao-epi${path}`, {
    method,
    headers: { 'Content-Type': 'application/json', ...await montarHeadersAuth() },
    body: body === undefined ? undefined : JSON.stringify(body),
  });
  if (!response.ok) {
    const data = await response.json().catch(() => null);
    const validacao = data?.errors ? Object.values(data.errors as Record<string, string[]>).flat()[0] : null;
    throw new Error(validacao ?? data?.erro ?? data?.detail ?? data?.title ?? `Não foi possível acessar o prazo de reposição (HTTP ${response.status}).`);
  }
  if (response.status === 204) return undefined as T;
  return response.json() as Promise<T>;
}

export const prazoReposicaoEpi = {
  obter: () => request<PrazoReposicaoConfiguracao>(''),
  definirPadrao: (dias: number) => request<void>('/padrao', 'PUT', { dias }),
};
