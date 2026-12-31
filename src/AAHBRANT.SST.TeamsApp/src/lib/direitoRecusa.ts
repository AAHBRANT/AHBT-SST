import { criarChamada } from './exigenciasCliente';

// Direito de Recusa da InterCement (31/12/2026), formulário BR-ST-RE-028 v.06. Exige conexão, como as demais exigências.
export const Situacao = { AguardandoGestao: 1, AguardandoSst: 2, GestaoRever: 3, AguardandoEncerramento: 4, Encerrado: 5 } as const;
export const situacaoLabel: Record<number, string> = {
  1: 'Aguarda a gestão', 2: 'Aguarda a Segurança', 3: 'Gestão deve rever', 4: 'Aguarda encerramento', 5: 'Encerrado',
};
export const ORIGENS = [{ valor: 1, rotulo: 'GP' }, { valor: 2, rotulo: 'Rotina' }, { valor: 3, rotulo: 'Engenharia' }];
export const RISCO_OUTRO = 16;
export const RISCOS = [
  { valor: 1, rotulo: 'Organização e limpeza' }, { valor: 2, rotulo: 'Bloqueio / energia zero' }, { valor: 4, rotulo: 'Queda de altura' },
  { valor: 8, rotulo: 'Partes móveis' }, { valor: RISCO_OUTRO, rotulo: 'Outro' },
];
export const Pdf = { Formulario: 1, Divulgacao: 2, Placa: 3 } as const;

export interface RegistroRecusa {
  data: string; empresa: string; gestorImediato: string; nomeIdentificou: string; pessoasEnvolvidas: number; local: string;
  origemAtividade: number; descricao: string; riscos: number; outroRisco?: string | null;
}
export interface DireitoRecusa extends RegistroRecusa {
  id: string; obraId: string; obraNome: string; numero: string; situacao: number;
  riscoProcede?: boolean | null; possivelControlar?: boolean | null; recomendacoesGestao?: string | null; avaliadorGestao?: string | null; dataAvaliacaoGestao?: string | null;
  acaoAdequada?: boolean | null; comentariosSst?: string | null; avaliadorSst?: string | null; dataAvaliacaoSst?: string | null;
  riscoEliminado?: boolean | null; aindaExisteRisco?: boolean | null; responsavelEncerramento?: string | null; dataEncerramento?: string | null;
  dataDivulgacao?: string | null; formaDivulgacao?: string | null; assinadoNome?: string | null; versao: string;
}
export interface DireitoRecusaResumo { id: string; numero: string; data: string; empresa: string; local: string; situacao: number; riscoProcede?: boolean | null }

const chamar = criarChamada('/api/direito-recusa');
const ler = async <T>(caminho: string, init?: RequestInit) => (await chamar(caminho, init)).json() as Promise<T>;
const put = (caminho: string, d: unknown) => chamar(caminho, { method: 'PUT', body: JSON.stringify(d) });

export const recusaApi = {
  listar: (obraId: string) => ler<DireitoRecusaResumo[]>(`/obras/${obraId}`),
  registrar: (obraId: string, d: RegistroRecusa) => ler<{ id: string }>(`/obras/${obraId}`, { method: 'POST', body: JSON.stringify(d) }),
  obter: (id: string) => ler<DireitoRecusa>(`/${id}`),
  editar: (id: string, registro: RegistroRecusa, versao: string) => put(`/${id}`, { registro, versao }),
  avaliarGestao: (id: string, d: { riscoProcede: boolean | null; possivelControlar: boolean | null; recomendacoes: string; avaliador: string; data: string; versao: string }) => put(`/${id}/gestao`, d),
  avaliarSst: (id: string, d: { acaoAdequada: boolean | null; comentarios: string; avaliador: string; data: string; versao: string }) => put(`/${id}/seguranca`, d),
  encerrar: (id: string, d: { riscoEliminado: boolean | null; aindaExisteRisco: boolean | null; responsavel: string; data: string; versao: string }) => put(`/${id}/encerramento`, d),
  divulgar: (id: string, d: { data: string; forma: string }) => put(`/${id}/divulgacao`, d),
  anexarAssinado: (id: string, arquivo: File) => {
    const f = new FormData();
    f.append('arquivo', arquivo);
    return chamar(`/${id}/assinado`, { method: 'PUT', body: f });
  },
  baixarAssinado: async (id: string) => (await chamar(`/${id}/assinado`)).blob(),
  excluir: (id: string) => chamar(`/${id}`, { method: 'DELETE' }),
  pdf: async (id: string, tipo: number) => (await chamar(`/${id}/pdf/${tipo}`)).blob(),
};

export function hojeIso() {
  const d = new Date();
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
}
