import { useEffect, useState } from 'react';
import { useNavigate, useParams } from 'react-router-dom';
import { Button, FeedbackInline, Legenda } from '@ui';
import { api } from '../../lib/api';
import { useObraAtiva } from '../../lib/ObraAtivaContext';

// Destino do QR Code colado no item (/#/item/{id}): escolhe a obra dele e abre o tema já no item lido.
export function AbrirItemPage() {
  const { itemId = '' } = useParams();
  const navigate = useNavigate();
  const { definirObraAtiva } = useObraAtiva();
  const [erro, setErro] = useState<string | null>(null);

  useEffect(() => {
    let ativo = true;
    api.temasInspecao
      .obterItem(itemId)
      .then((i) => {
        if (!ativo) return;
        definirObraAtiva(i.obraId);
        navigate(`/operacao?secao=inspecoes&cartao=tema:${i.temaInspecaoId}&item=${i.id}`, { replace: true });
      })
      .catch(() => ativo && setErro('Este item não foi encontrado. Ele pode ter sido excluído ou ser de uma obra fora do seu acesso.'));
    return () => {
      ativo = false;
    };
  }, [itemId, navigate, definirObraAtiva]);

  if (!erro) return <Legenda>Abrindo o item da etiqueta…</Legenda>;
  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: 12, alignItems: 'flex-start' }}>
      <FeedbackInline tom="erro">{erro}</FeedbackInline>
      <Button onClick={() => navigate('/operacao?secao=inspecoes')}>Ir para Inspeções</Button>
    </div>
  );
}
