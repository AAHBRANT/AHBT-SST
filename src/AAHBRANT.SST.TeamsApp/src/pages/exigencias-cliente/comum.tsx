import { useCallback, useEffect, useState } from 'react';
import { FeedbackInline } from '@ui';

// Lista de uma aba: carrega ao trocar de obra e recarrega depois de salvar.
export function useListaExigencia<T>(obraId: string, buscar: (obraId: string) => Promise<T[]>) {
  const [itens, setItens] = useState<T[]>([]);
  const [carregando, setCarregando] = useState(true);
  const [erro, setErro] = useState<string | null>(null);
  const recarregar = useCallback(async () => {
    try {
      setErro(null);
      setItens(await buscar(obraId));
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Falha ao carregar.');
    } finally {
      setCarregando(false);
    }
  }, [obraId, buscar]);
  useEffect(() => { void recarregar(); }, [recarregar]);
  return { itens, carregando, erro, setErro, recarregar };
}

export function ErroInline({ erro, aoFechar }: { erro: string | null; aoFechar: () => void }) {
  return erro ? <FeedbackInline tom="erro" aoFechar={aoFechar}>{erro}</FeedbackInline> : null;
}
