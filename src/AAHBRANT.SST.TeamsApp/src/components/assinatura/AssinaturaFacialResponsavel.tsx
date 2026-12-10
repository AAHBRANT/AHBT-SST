import { useState } from 'react';
import { FeedbackInline } from '@ui';
import { api, type DocumentoSignatario } from '../../lib/api';
import { tocarBipeAssinaturaAceita } from '../../lib/bipeAssinatura';
import { classificarErroAssinatura } from '../../lib/erroAssinatura';
import { SeletorFotoCamera } from '../SeletorFotoCamera';
import { ErroFacialDialog } from './ErroFacialDialog';

// Fim da assinatura por login (10/12/2026): o técnico ou engenheiro de segurança assina por reconhecimento facial
// no lugar do antigo "assinar com meu login". O servidor confere que o rosto é de alguém com função de segurança.
// papelDdsSemanal: 1 = Responsável/Treinador pelo DDS, 2 = Responsável da Obra/SST (só no DDS semanal).
export function AssinaturaFacialResponsavel({
  documentoIds,
  rotulo = 'Assinar com facial',
  papelDdsSemanal,
  prepararDocumentoId,
  desabilitado,
  aoAssinar,
}: {
  // Vários documentos (lote de EPI): uma foto só, enviada para cada um.
  documentoIds: string[];
  rotulo?: string;
  papelDdsSemanal?: 1 | 2;
  // Quando o documento ainda não existe: cria na hora da foto (ex.: ocorrência).
  prepararDocumentoId?: () => Promise<string | null>;
  desabilitado?: boolean;
  aoAssinar?: (s: DocumentoSignatario) => void | Promise<void>;
}) {
  const [enviando, setEnviando] = useState(false);
  const [aviso, setAviso] = useState<string | null>(null);
  const [erroFacial, setErroFacial] = useState<string | null>(null);

  async function facial(foto: File) {
    if (documentoIds.length === 0 && !prepararDocumentoId) return;
    try {
      setEnviando(true);
      setAviso(null);
      const ids = documentoIds.length > 0 ? documentoIds : [await prepararDocumentoId!()].filter((x): x is string => !!x);
      let ultima: DocumentoSignatario | null = null;
      for (const id of ids) ultima = await api.assinatura.assinarResponsavelFacial(id, foto, papelDdsSemanal);
      tocarBipeAssinaturaAceita();
      if (ultima) await aoAssinar?.(ultima);
    } catch (e) {
      const { tipo, texto } = classificarErroAssinatura(e, 'os');
      if (tipo === 'ja_assinou') setAviso(texto);
      else setErroFacial(texto);
    } finally {
      setEnviando(false);
    }
  }

  return (
    <div>
      <SeletorFotoCamera
        aoSelecionarArquivo={facial}
        aoErroValidacao={setErroFacial}
        rotulo={enviando ? 'Conferindo o rosto…' : rotulo}
        desabilitado={enviando || !!desabilitado || (documentoIds.length === 0 && !prepararDocumentoId)}
        tamanho="medium"
        variante="facialAzure"
        modoCamera="user"
        modoCaptura="assinatura"
        exigirCamera
      />
      {aviso && (
        <div style={{ marginTop: 8 }}>
          <FeedbackInline tom="info">{aviso}</FeedbackInline>
        </div>
      )}
      <ErroFacialDialog mensagem={erroFacial} aoFechar={() => setErroFacial(null)} />
    </div>
  );
}
