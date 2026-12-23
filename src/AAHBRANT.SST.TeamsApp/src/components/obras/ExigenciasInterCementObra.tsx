import { useState } from 'react';
import { Campo, CampoData, Field, FeedbackInline, FormGrid, Switch, useConfirmar } from '@ui';
import type { Obra } from '../../lib/api';
import { exigenciasCliente } from '../../lib/exigenciasCliente';

// Liga as exigências da InterCement só na obra escolhida. Grava na hora, como as paralisações.
export function ExigenciasInterCementObra({ obra, podeEditar, aoAlterar }: { obra: Obra; podeEditar: boolean; aoAlterar: () => Promise<void> }) {
  const [erro, setErro] = useState<string | null>(null);
  const [salvando, setSalvando] = useState(false);
  const { confirmar, dialogElement } = useConfirmar();
  const desde = obra.exigenciasInterCementDesde?.slice(0, 10) ?? '';

  async function gravar(ativa: boolean, data: string | null) {
    if (!ativa && !(await confirmar({ titulo: 'Desligar as exigências da InterCement?', mensagem: 'Os registros desta obra ficam guardados, mas os prazos param de avisar.', rotuloConfirmar: 'Desligar', tom: 'neutro' }))) return;
    try {
      setSalvando(true);
      setErro(null);
      await exigenciasCliente.definirAtivacao(obra.id, ativa, data);
      await aoAlterar();
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Falha ao gravar a opção.');
    } finally {
      setSalvando(false);
    }
  }

  return (
    <>
      {dialogElement}
      {erro && <FeedbackInline tom="erro" aoFechar={() => setErro(null)}>{erro}</FeedbackInline>}
      <Switch
        checked={!!desde}
        disabled={!podeEditar || salvando}
        onChange={(_, d) => void gravar(d.checked, null)}
        label="Seguir as exigências da InterCement nesta obra"
      />
      {desde && (
        <FormGrid>
          <Campo span={4}>
            <Field label="Valem desde" hint="Também define o primeiro mês do envio ao BancoDoc.">
              <CampoData value={desde} disabled={!podeEditar || salvando} onChange={(_, d) => { if (d.value && d.value !== desde) void gravar(true, d.value); }} />
            </Field>
          </Campo>
        </FormGrid>
      )}
    </>
  );
}
