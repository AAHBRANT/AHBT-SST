import { Campo, Field, Input, StatusChip, type Tom } from '@ui';
import type { DadosItemInspecionavel } from '../../lib/api';
import { dataBr } from '../../lib/datas';

export const TIPOS_EXTINTOR = ['Água', 'Espuma', 'Pó químico ABC', 'Pó químico BC', 'CO₂'];

export type DadosEmEdicao = Record<keyof DadosItemInspecionavel, string>;

export const dadosVazios: DadosEmEdicao = {
  setor: '', local: '', numeroCilindro: '', tipoExtintor: '', capacidade: '', validadeCarga: '', validadeTesteHidrostatico: '',
};

export function dadosParaEdicao(d?: DadosItemInspecionavel | null): DadosEmEdicao {
  const r = { ...dadosVazios };
  for (const k of Object.keys(r) as (keyof DadosEmEdicao)[]) r[k] = d?.[k] ?? '';
  r.validadeCarga = r.validadeCarga.slice(0, 10);
  r.validadeTesteHidrostatico = r.validadeTesteHidrostatico.slice(0, 10);
  return r;
}

export function dadosParaEnvio(d: DadosEmEdicao): DadosItemInspecionavel {
  return Object.fromEntries(Object.entries(d).map(([k, v]) => [k, v.trim() || null]));
}

export function CamposDadosItem({ valor, aoMudar, setores, extintor }: {
  valor: DadosEmEdicao;
  aoMudar: (v: DadosEmEdicao) => void;
  setores: string[];
  extintor: boolean;
}) {
  const mudar = (d: Partial<DadosEmEdicao>) => aoMudar({ ...valor, ...d });
  return (
    <>
      <Campo span={6}>
        <Field label="Setor" hint="Área da obra. Aparecem os setores já usados nela.">
          <Input value={valor.setor} maxLength={100} list="item-tema-setores" placeholder="Ex.: Almoxarifado" onChange={(_, d) => mudar({ setor: d.value })} />
        </Field>
        <datalist id="item-tema-setores">{setores.map((s) => <option key={s} value={s} />)}</datalist>
      </Campo>
      <Campo span={6}>
        <Field label="Sala ou local">
          <Input value={valor.local} maxLength={100} placeholder="Ex.: Sala 2, ao lado da porta" onChange={(_, d) => mudar({ local: d.value })} />
        </Field>
      </Campo>
      {extintor && (
        <>
          <Campo span={4}>
            <Field label="Número do cilindro">
              <Input value={valor.numeroCilindro} maxLength={50} onChange={(_, d) => mudar({ numeroCilindro: d.value })} />
            </Field>
          </Campo>
          <Campo span={4}>
            <Field label="Tipo">
              <Input value={valor.tipoExtintor} maxLength={50} list="item-tema-tipos" placeholder="Ex.: Pó químico ABC" onChange={(_, d) => mudar({ tipoExtintor: d.value })} />
            </Field>
            <datalist id="item-tema-tipos">{TIPOS_EXTINTOR.map((t) => <option key={t} value={t} />)}</datalist>
          </Campo>
          <Campo span={4}>
            <Field label="Capacidade">
              <Input value={valor.capacidade} maxLength={30} placeholder="Ex.: 6 kg" onChange={(_, d) => mudar({ capacidade: d.value })} />
            </Field>
          </Campo>
          <Campo span={6}>
            <Field label="Validade da carga" hint="O responsável é avisado antes de vencer.">
              <Input type="date" value={valor.validadeCarga} onChange={(_, d) => mudar({ validadeCarga: d.value })} />
            </Field>
          </Campo>
          <Campo span={6}>
            <Field label="Validade do teste hidrostático">
              <Input type="date" value={valor.validadeTesteHidrostatico} onChange={(_, d) => mudar({ validadeTesteHidrostatico: d.value })} />
            </Field>
          </Campo>
        </>
      )}
    </>
  );
}

const DIAS_AVISO = 30;

function seloValidade(rotulo: string, data?: string | null) {
  if (!data) return null;
  const hoje = new Date();
  const dias = Math.round((new Date(`${data.slice(0, 10)}T00:00:00`).getTime() - new Date(hoje.getFullYear(), hoje.getMonth(), hoje.getDate()).getTime()) / 86_400_000);
  const tom: Tom = dias < 0 ? 'alerta' : dias <= DIAS_AVISO ? 'atencao' : 'ok';
  return <StatusChip key={rotulo} tom={tom}>{`${rotulo} ${dias < 0 ? 'venceu em' : 'até'} ${dataBr(data.slice(0, 10))}`}</StatusChip>;
}

// Local, tipo e validades no card do item.
export function ResumoDadosItem({ dados, extintor }: { dados?: DadosItemInspecionavel | null; extintor: boolean }) {
  if (!dados) return null;
  const ficha = [
    [dados.tipoExtintor, dados.capacidade].filter(Boolean).join(' '),
    dados.numeroCilindro ? `cilindro ${dados.numeroCilindro}` : '',
  ].filter(Boolean).join(' · ');
  const selos = extintor ? [seloValidade('Carga', dados.validadeCarga), seloValidade('Teste hidrostático', dados.validadeTesteHidrostatico)].filter(Boolean) : [];
  return (
    <>
      {dados.local && <div style={{ fontSize: 12, fontWeight: 600 }}>{dados.local}</div>}
      {extintor && ficha && <div style={{ fontSize: 12 }}>{ficha}</div>}
      {selos.length > 0 && <div style={{ display: 'flex', gap: 6, flexWrap: 'wrap', marginTop: 6 }}>{selos}</div>}
    </>
  );
}
