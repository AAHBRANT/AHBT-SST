import { useEffect, useMemo, useState } from 'react';
import { Campo, CampoData, Field, FormGrid, Input, Textarea } from '@ui';
import { api, type Trabalhador } from '../../lib/api';
import { hojeIso, ORIGENS, RISCOS, RISCO_OUTRO, type RegistroRecusa } from '../../lib/direitoRecusa';
import { Escolha } from './BotoesResposta';

export const registroVazio = (): RegistroRecusa => ({
  data: hojeIso(), empresa: 'AAHBRANT', gestorImediato: '', nomeIdentificou: '', pessoasEnvolvidas: 1, local: '', origemAtividade: 0, descricao: '', riscos: 0, outroRisco: '',
});
export const registroCompleto = (r: RegistroRecusa) => !!(r.data && r.empresa.trim() && r.gestorImediato.trim() && r.nomeIdentificou.trim() && r.pessoasEnvolvidas > 0
  && r.local.trim() && r.origemAtividade && r.descricao.trim() && r.riscos && (!(r.riscos & RISCO_OUTRO) || r.outroRisco?.trim()));

// Parte 1 do formulário BR-ST-RE-028. Os nomes podem ser escolhidos da obra ou escritos: quem recusa pode ser de outra empresa.
export function FormRegistroRecusa({ obraId, valor, travado, aoMudar }: { obraId: string; valor: RegistroRecusa; travado?: boolean; aoMudar: (v: RegistroRecusa) => void }) {
  const [pessoas, setPessoas] = useState<Trabalhador[]>([]);
  useEffect(() => { if (!travado) api.trabalhadores.listar(obraId).then(setPessoas).catch(() => setPessoas([])); }, [obraId, travado]);
  const nomes = useMemo(() => [...new Set(pessoas.map((t) => t.nome))].sort((a, b) => a.localeCompare(b, 'pt-BR')), [pessoas]);
  const mudar = (v: Partial<RegistroRecusa>) => aoMudar({ ...valor, ...v });
  const texto = (chave: 'empresa' | 'gestorImediato' | 'nomeIdentificou' | 'local', rotulo: string, lista?: boolean, hint?: string) => (
    <Field dica="" label={rotulo} hint={travado ? undefined : hint} required={!travado}>
      <Input value={valor[chave]} maxLength={200} readOnly={travado} list={lista ? 'recusa-pessoas' : undefined} onChange={(_, d) => mudar({ [chave]: d.value })} />
    </Field>
  );
  return (
    <>
      <datalist id="recusa-pessoas">{nomes.map((n) => <option key={n} value={n} />)}</datalist>
      <FormGrid>
        <Campo span={6}>{texto('nomeIdentificou', 'Quem identificou o risco', true, 'Escolha da lista ou escreva o nome.')}</Campo>
        <Campo span={6}>{texto('gestorImediato', 'Gestor imediato ou responsável InterCement', true)}</Campo>
        <Campo span={6}>{texto('local', 'Local ou equipamento')}</Campo>
        <Campo span={6}>{texto('empresa', 'Empresa')}</Campo>
        <Campo span={6}><Field dica="" label="Data" required={!travado}><CampoData value={valor.data.slice(0, 10)} readOnly={travado} naoFutura onChange={(_, d) => mudar({ data: d.value })} /></Field></Campo>
        <Campo span={6}>
          <Field dica="" label="Pessoas envolvidas na atividade" required={!travado}>
            <Input type="number" min={1} readOnly={travado} value={valor.pessoasEnvolvidas ? String(valor.pessoasEnvolvidas) : ''} onChange={(_, d) => mudar({ pessoasEnvolvidas: Math.max(0, Math.trunc(Number(d.value) || 0)) })} />
          </Field>
        </Campo>
        <Campo span={12}>
          <Field dica="" label="Condição observada" required={!travado} hint={travado ? undefined : 'Descreva o risco. Não escreva nomes nem diagnóstico de saúde: este texto também vai para a versão do DDS.'}>
            <Textarea value={valor.descricao} rows={3} maxLength={1500} resize="vertical" readOnly={travado} onChange={(_, d) => mudar({ descricao: d.value })} />
          </Field>
        </Campo>
      </FormGrid>
      <div style={{ marginTop: 16 }}>
        <Escolha titulo="A atividade é relacionada a" opcoes={ORIGENS} marcados={valor.origemAtividade} travado={travado} aoMudar={(v) => mudar({ origemAtividade: v })} />
        <Escolha titulo="O risco é relacionado a (pode marcar mais de um)" varios opcoes={RISCOS} marcados={valor.riscos} travado={travado} aoMudar={(v) => mudar({ riscos: v })} />
        {(valor.riscos & RISCO_OUTRO) !== 0 && (
          <Field dica="" label="Qual é o outro risco" required={!travado}><Input value={valor.outroRisco ?? ''} maxLength={120} readOnly={travado} onChange={(_, d) => mudar({ outroRisco: d.value })} /></Field>
        )}
      </div>
    </>
  );
}
