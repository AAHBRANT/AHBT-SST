import { API_BASE_URL } from './apiBase';
import { montarHeadersAuth } from './authHeaders';

export type CategoriaMaterial = 'EPI' | 'EPC' | 'UNIFORME';

export interface ItemConfirmacaoMaterial {
  produtoCodigo: string;
  unidade: string;
  descricao: string;
  quantidade: number;
  numeroNota: string | null;
  recebidoEm: string;
  diasAguardando: number;
  unidadeComEmbalagem: boolean;
  sugestaoCategoria: CategoriaMaterial | null;
  sugestaoPalavra: string | null;
  sugestaoCatalogoId: string | null;
  maisDeUmCandidato: boolean;
  // Pedido do G-NESIS de origem e o prazo que estava previsto (lista "A caminho"). Nulos sem pedido conhecido.
  pedidoCodigo?: string | null;
  previstoPara?: string | null;
}

export interface ObraConfirmacaoMaterial {
  obraId: string;
  obraNome: string;
  obraCodigo: string;
  itens: ItemConfirmacaoMaterial[];
}

export interface ConfirmacoesMaterial {
  obras: ObraConfirmacaoMaterial[];
  catalogos: Record<string, { id: string; nome: string }[]>;
}

export interface ResultadoConfirmacaoMaterial {
  recebimentosReprocessados: number;
  recebimentosComPendencia: number;
}

// Decisão de estoque exige conexão com o servidor; não enfileirar nem reexecutar em sincronização offline.
async function request<T>(path: string, method = 'GET', body?: unknown): Promise<T> {
  const response = await fetch(`${API_BASE_URL}/api/integracoes/gsupri/confirmacoes${path}`, {
    method, headers: { 'Content-Type': 'application/json', ...await montarHeadersAuth() },
    body: body === undefined ? undefined : JSON.stringify(body),
  });
  if (!response.ok) {
    const data = await response.json().catch(() => null);
    throw new Error(data?.erro ?? data?.title ?? `Não foi possível concluir (HTTP ${response.status}).`);
  }
  return response.json();
}

export const confirmacaoMaterial = {
  listar: () => request<ConfirmacoesMaterial>(''),
  confirmar: (dados: { produtoCodigo: string; unidade: string; categoria: CategoriaMaterial; catalogoId: string | null; tamanho: string; fatorConversao: number }) =>
    request<ResultadoConfirmacaoMaterial>('/confirmar', 'POST', dados),
  naoEhSst: (produtoCodigo: string, unidade: string) =>
    request<ResultadoConfirmacaoMaterial>('/nao-e-sst', 'POST', { produtoCodigo, unidade }),
};
