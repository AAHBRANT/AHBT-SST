import { Campo, CampoData, Field, Input, Select } from '@ui';
import { situacaoBancoDocLabel } from '../../lib/exigenciasCliente';

export interface ValorBancoDoc { situacao: number; dataEnvio: string; motivoReprovacao: string }

// Situação no BancoDoc: a mesma no envio mensal e em cada documento.
export function CamposBancoDoc({ valor, aoMudar }: { valor: ValorBancoDoc; aoMudar: (v: Partial<ValorBancoDoc>) => void }) {
  return (
    <>
      <Campo span={4}>
        <Field label="Situação no BancoDoc" required>
          <Select value={String(valor.situacao)} onChange={(_, d) => aoMudar({ situacao: Number(d.value) })}>
            {Object.entries(situacaoBancoDocLabel).map(([v, r]) => <option key={v} value={v}>{r}</option>)}
          </Select>
        </Field>
      </Campo>
      {valor.situacao !== 1 && (
        <Campo span={4}>
          <Field label="Data do envio" required>
            <CampoData value={valor.dataEnvio} naoFutura onChange={(_, d) => aoMudar({ dataEnvio: d.value })} />
          </Field>
        </Campo>
      )}
      {valor.situacao === 4 && (
        <Campo span={12}>
          <Field label="Motivo da reprovação" required>
            <Input value={valor.motivoReprovacao} maxLength={500} onChange={(_, d) => aoMudar({ motivoReprovacao: d.value })} />
          </Field>
        </Campo>
      )}
    </>
  );
}
