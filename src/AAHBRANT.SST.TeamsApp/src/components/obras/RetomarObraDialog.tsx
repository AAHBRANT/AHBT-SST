// Diálogo "Retomar obra" (20/12): encerra a paralisação em curso. A obra volta ao status anterior.
import { useEffect, useState } from 'react';
import { api, type Obra, type ParalisacaoObra } from '../../lib/api';
import { formatarDiaMes, hojeIso } from '../../lib/paralisacaoObra';
import {
  Button,
  CampoData,
  Dialog,
  DialogActions,
  DialogBody,
  DialogContent,
  DialogSurface,
  DialogTitle,
  FeedbackInline,
  Field,
  Textarea,
} from '@ui';

export interface RetomarObraDialogProps {
  obra: Pick<Obra, 'id' | 'nome'>;
  paralisacao: Pick<ParalisacaoObra, 'dataInicio' | 'motivoDescricao'>;
  aberto: boolean;
  aoFechar: () => void;
  aoConcluir: (p: ParalisacaoObra | null) => void;
}

export function RetomarObraDialog({ obra, paralisacao, aberto, aoFechar, aoConcluir }: RetomarObraDialogProps) {
  const [dataRetorno, setDataRetorno] = useState(hojeIso());
  const [observacao, setObservacao] = useState('');
  const [erro, setErro] = useState<string | null>(null);
  const [salvando, setSalvando] = useState(false);
  const inicio = paralisacao.dataInicio.slice(0, 10);

  useEffect(() => {
    if (aberto) {
      setDataRetorno(hojeIso());
      setObservacao('');
      setErro(null);
    }
  }, [aberto]);

  async function salvar() {
    if (!dataRetorno) return setErro('Informe a data de retorno.');
    if (dataRetorno > hojeIso()) return setErro('A data de retorno não pode ser no futuro. Para agendar, corrija o retorno previsto.');
    if (dataRetorno < inicio) return setErro(`A data de retorno não pode ser antes do início (${formatarDiaMes(inicio)}).`);
    try {
      setSalvando(true);
      setErro(null);
      const r = await api.obras.retomar(obra.id, { dataRetorno, observacao: observacao.trim() || null });
      aoConcluir(r ?? null);
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Não foi possível retomar a obra.');
    } finally {
      setSalvando(false);
    }
  }

  return (
    <Dialog open={aberto} onOpenChange={(_, d) => !d.open && !salvando && aoFechar()}>
      <DialogSurface>
        <DialogBody>
          <DialogTitle>Retomar obra — {obra.nome}</DialogTitle>
          <DialogContent style={{ display: 'flex', flexDirection: 'column', gap: 12 }}>
            <FeedbackInline tom="info">
              Paralisada desde {formatarDiaMes(inicio)} ({paralisacao.motivoDescricao}). A partir do retorno, a obra
              volta a contar nos indicadores de DDS, ranking e alertas.
            </FeedbackInline>
            {erro && <FeedbackInline tom="erro">{erro}</FeedbackInline>}
            <Field label="Retornou em" required hint="Se a data for igual ao início, a paralisação é desconsiderada.">
              <CampoData value={dataRetorno} naoFutura onChange={(_, d) => setDataRetorno(d.value)} />
            </Field>
            <Field label="Observação" hint={`${observacao.length}/500`}>
              <Textarea value={observacao} maxLength={500} resize="vertical" onChange={(_, d) => setObservacao(d.value)} />
            </Field>
          </DialogContent>
          <DialogActions>
            <Button appearance="secondary" onClick={aoFechar} disabled={salvando}>Cancelar</Button>
            <Button appearance="primary" onClick={salvar} disabled={salvando}>
              {salvando ? 'Salvando…' : 'Retomar obra'}
            </Button>
          </DialogActions>
        </DialogBody>
      </DialogSurface>
    </Dialog>
  );
}
