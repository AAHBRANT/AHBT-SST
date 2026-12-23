import { useEffect, useState } from 'react';
import { useNavigate, useParams } from 'react-router-dom';
import { Button, FeedbackInline, Legenda } from '@ui';
import { api } from '../../lib/api';
import { LoginNavegadorEmAndamentoError } from '../../lib/browserAuth';

// "Sou técnico: entrar" da página pública do QR. A primeira chamada autenticada leva ao login Microsoft; na volta,
// esta mesma rota devolve a pessoa ao item lido.
export function EntrarPeloQrPage() {
  const { uid = '' } = useParams();
  const navigate = useNavigate();
  const [erro, setErro] = useState<string | null>(null);
  const voltar = () => navigate(`/p/${encodeURIComponent(uid)}`, { replace: true });

  useEffect(() => {
    let ativo = true;
    api.usuarios
      .eu()
      .then(() => ativo && navigate(`/p/${encodeURIComponent(uid)}`, { replace: true }))
      .catch((e) => {
        if (ativo && !(e instanceof LoginNavegadorEmAndamentoError)) setErro(e instanceof Error ? e.message : 'Não foi possível entrar.');
      });
    return () => {
      ativo = false;
    };
  }, [uid, navigate]);

  return (
    <div style={{ padding: 24, display: 'flex', flexDirection: 'column', gap: 12, alignItems: 'flex-start' }}>
      {erro ? <FeedbackInline tom="erro">{erro}</FeedbackInline> : <Legenda>Entrando…</Legenda>}
      {erro && <Button onClick={voltar}>Voltar ao item</Button>}
    </div>
  );
}
