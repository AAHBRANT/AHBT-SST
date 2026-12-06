import { API_BASE_URL } from './apiBase';
import { montarHeadersAuth } from './authHeaders';

// "EPI a caminho": pedidos em aberto do G-NESIS, lidos pelo Worker a cada 15 min. Sem preço nem valor de OC/NF.
export type CategoriaACaminho = 'EPI' | 'EPC' | 'UNIFORME' | 'A_CONFIRMAR';

export interface PedidoACaminhoItem {
  pedidoCodigo: string;
  categoria: CategoriaACaminho;
  catalogoId: string | null;
  nome: string;
  tamanho: string | null;
  quantidadePendente: number;
  quantidadePedida: number;
  quantidadeRecebida: number;
  unidade: string;
  prazoEfetivo: string | null;
  prazoOriginal: string | null;
  adiamentos: number;
  atrasado: boolean;
  entregaParcial: boolean;
  fornecedor: string | null;
}

export interface PedidosACaminho {
  obraId: string;
  atualizadoEmUtc: string | null;
  itens: PedidoACaminhoItem[];
}

export const pedidosGNesis = {
  async listarPorObra(obraId: string): Promise<PedidosACaminho> {
    const response = await fetch(`${API_BASE_URL}/api/integracoes/gnesis/pedidos/obra/${obraId}`, {
      headers: { 'Content-Type': 'application/json', ...await montarHeadersAuth() },
    });
    if (!response.ok) {
      const data = await response.json().catch(() => null);
      throw new Error(data?.erro ?? data?.title ?? `Não foi possível carregar os pedidos a caminho (HTTP ${response.status}).`);
    }
    return response.json();
  },
};

const DIA_MS = 24 * 60 * 60 * 1000;

// Dias inteiros entre hoje e a data (negativo = já passou).
export function diasAte(data: string | null, agora = new Date()): number | null {
  if (!data) return null;
  const alvo = new Date(data);
  const hoje = Date.UTC(agora.getFullYear(), agora.getMonth(), agora.getDate());
  const dia = Date.UTC(alvo.getUTCFullYear(), alvo.getUTCMonth(), alvo.getUTCDate());
  return Math.round((dia - hoje) / DIA_MS);
}

// Quantos dias o disponível dura no ritmo dos últimos 90 dias. null = obra sem histórico de entrega.
export function coberturaDias(disponivel: number, consumoUltimos90Dias: number): number | null {
  if (consumoUltimos90Dias <= 0) return null;
  return Math.floor(Math.max(0, disponivel) / (consumoUltimos90Dias / 90));
}
