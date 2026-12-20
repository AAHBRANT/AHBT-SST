// Diálogo "Paralisar obra" (20/12). Também serve para corrigir uma paralisação existente
// (modo edição, usado pelo histórico): mesmo formulário + data de retorno real.
import { useEffect, useState } from 'react';
import {
  api,
  MotivoParalisacaoObra,
  motivoParalisacaoObraLabel,
  type Obra,
  type ParalisacaoObra,
} from '../../lib/api';
import { hojeIso } from '../../lib/paralisacaoObra';
import {
  Button,
  CampoData,
  Checkbox,
  Dialog,
  DialogActions,
  DialogBody,
  DialogContent,
  DialogSurface,
  DialogTitle,
  FeedbackInline,
  Field,
  Select,
  Textarea,
} from '@ui';

export interface ParalisarObraDialogProps {
  obra: Pick<Obra, 'id' | 'nome'>;
  aberto: boolean;
  /** Quando informado, o diálogo corrige esta paralisação em vez de criar uma nova. */
  paralisacao?: ParalisacaoObra | null;
  aoFechar: () => void;
  aoConcluir: (p: ParalisacaoObra | null) => void;
}

interface Form {
  motivo: number;
  dataInicio: string;
  dataRetornoPrevista: string;
  retomarAutomaticamente: boolean;
  dataRetorno: string;
  observacao: string;
}

function formInicial(p?: ParalisacaoObra | null): Form {
  return {
    motivo: p?.motivo ?? MotivoParalisacaoObra.RecessoFeriasColetivas,
    dataInicio: p?.dataInicio?.slice(0, 10) ?? hojeIso(),
    dataRetornoPrevista: p?.dataRetornoPrevista?.slice(0, 10) ?? '',
    retomarAutomaticamente: p?.retomarAutomaticamente ?? true,
    dataRetorno: p?.dataRetorno?.slice(0, 10) ?? '',
    observacao: p?.observacao ?? '',
  };
}

function validarParalisacao(f: Form): string | null {
  if (!f.dataInicio) return 'Informe a data de início da paralisação.';
  if (f.dataRetornoPrevista && f.dataRetornoPrevista <= f.dataInicio)
    return 'O retorno previsto precisa ser depois da data de início.';
  if (f.retomarAutomaticamente && !f.dataRetornoPrevista)
    return 'Para retomar automaticamente, informe o retorno previsto.';
  if (f.dataRetorno && f.dataRetorno <= f.dataInicio) return 'A data de retorno precisa ser depois do início.';
  if (f.motivo === MotivoParalisacaoObra.Outro && !f.observacao.trim())
    return 'Descreva o motivo na observação quando escolher "Outro".';
  if (f.observacao.length > 500) return 'A observação aceita até 500 caracteres.';
  return null;
}

export function ParalisarObraDialog({ obra, aberto, paralisacao, aoFechar, aoConcluir }: ParalisarObraDialogProps) {
  const edicao = !!paralisacao;
  const [form, setForm] = useState<Form>(() => formInicial(paralisacao));
  const [erro, setErro] = useState<string | null>(null);
  const [salvando, setSalvando] = useState(false);

  useEffect(() => {
    if (aberto) {
      setForm(formInicial(paralisacao));
      setErro(null);
    }
  }, [aberto, paralisacao]);

  async function salvar() {
    const invalido = validarParalisacao(form);
    if (invalido) {
      setErro(invalido);
      return;
    }
    try {
      setSalvando(true);
      setErro(null);
      const observacao = form.observacao.trim() || null;
      const dataRetornoPrevista = form.dataRetornoPrevista || null;
      const resultado = paralisacao
        ? await api.obras.atualizarParalisacao(obra.id, paralisacao.id, {
            motivo: form.motivo,
            dataInicio: form.dataInicio,
            dataRetornoPrevista,
            retomarAutomaticamente: form.retomarAutomaticamente && !!dataRetornoPrevista,
            dataRetorno: form.dataRetorno || null,
            observacao,
          })
        : await api.obras.paralisar(obra.id, {
            motivo: form.motivo,
            dataInicio: form.dataInicio,
            dataRetornoPrevista,
            retomarAutomaticamente: form.retomarAutomaticamente && !!dataRetornoPrevista,
            observacao,
          });
      aoConcluir(resultado ?? null);
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Não foi possível salvar a paralisação.');
    } finally {
      setSalvando(false);
    }
  }

  return (
    <Dialog open={aberto} onOpenChange={(_, d) => !d.open && !salvando && aoFechar()}>
      <DialogSurface>
        <DialogBody>
          <DialogTitle>{edicao ? 'Corrigir paralisação' : `Paralisar obra — ${obra.nome}`}</DialogTitle>
          <DialogContent style={{ display: 'flex', flexDirection: 'column', gap: 12 }}>
            {!edicao && (
              <FeedbackInline tom="info">
                A partir da data de início, a obra sai da contagem de DDS, do ranking de conformidade e dos
                alertas de rotina. Ocorrências e acidentes continuam sendo registrados normalmente.
              </FeedbackInline>
            )}
            {erro && <FeedbackInline tom="erro">{erro}</FeedbackInline>}
            <Field label="Motivo" required>
              <Select value={String(form.motivo)} onChange={(_, d) => setForm({ ...form, motivo: Number(d.value) })}>
                {Object.entries(motivoParalisacaoObraLabel).map(([valor, rotulo]) => (
                  <option key={valor} value={valor}>{rotulo}</option>
                ))}
              </Select>
            </Field>
            <Field label="Paralisada a partir de" required hint="Pode ser hoje, uma data passada ou agendada para os próximos dias.">
              <CampoData value={form.dataInicio} onChange={(_, d) => setForm({ ...form, dataInicio: d.value })} />
            </Field>
            <Field label="Retorno previsto" hint="Opcional. O dia do retorno já conta como dia de trabalho.">
              <CampoData
                value={form.dataRetornoPrevista}
                onChange={(_, d) => setForm({ ...form, dataRetornoPrevista: d.value })}
              />
            </Field>
            <Checkbox
              checked={form.retomarAutomaticamente && !!form.dataRetornoPrevista}
              disabled={!form.dataRetornoPrevista}
              onChange={(_, d) => setForm({ ...form, retomarAutomaticamente: !!d.checked })}
              label="Retomar automaticamente na data prevista"
            />
            {edicao && paralisacao?.situacao === 'Encerrada' && (
              <Field label="Retornou em">
                <CampoData value={form.dataRetorno} naoFutura onChange={(_, d) => setForm({ ...form, dataRetorno: d.value })} />
              </Field>
            )}
            <Field
              label="Observação"
              required={form.motivo === MotivoParalisacaoObra.Outro}
              hint={`${form.observacao.length}/500`}
            >
              <Textarea
                value={form.observacao}
                maxLength={500}
                resize="vertical"
                onChange={(_, d) => setForm({ ...form, observacao: d.value })}
                placeholder="Ex.: recesso de fim de ano combinado com o cliente."
              />
            </Field>
          </DialogContent>
          <DialogActions>
            <Button appearance="secondary" onClick={aoFechar} disabled={salvando}>Cancelar</Button>
            <Button appearance="primary" onClick={salvar} disabled={salvando}>
              {salvando ? 'Salvando…' : edicao ? 'Salvar correção' : 'Paralisar obra'}
            </Button>
          </DialogActions>
        </DialogBody>
      </DialogSurface>
    </Dialog>
  );
}
