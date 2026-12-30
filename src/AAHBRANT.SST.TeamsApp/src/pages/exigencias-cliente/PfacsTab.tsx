import { useEffect, useMemo, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import {
  BotaoAcao, Button, Campo, Card, DataTable, Field, FormGrid, FormRodape, FormSection, Input, PainelCriacaoInline, SeletorPesquisavel, StatusChip,
  useConfirmar, type Coluna,
} from '@ui';
import { Add24Regular, Copy24Regular, Delete24Regular } from '@fluentui/react-icons';
import { api, type Atividade } from '../../lib/api';
import { dataBr, diasAte } from '../../lib/exigenciasCliente';
import { pfacsApi, type PfacsResumo } from '../../lib/pfacs';
import { usePodeNaObra, useSouAdministrador } from '../../lib/UsuarioLogadoContext';
import { ErroInline, useListaExigencia } from './comum';

const novo = () => ({ atividadeId: '', atividadeNome: '', copiarDe: null as PfacsResumo | null });

export function PfacsTab({ obraId }: { obraId: string }) {
  const navigate = useNavigate();
  const { itens, carregando, erro, setErro, recarregar } = useListaExigencia(obraId, pfacsApi.listar);
  const [form, setForm] = useState<ReturnType<typeof novo> | null>(null);
  const [atividades, setAtividades] = useState<Atividade[]>([]);
  const [criando, setCriando] = useState(false);
  const podeNaObra = usePodeNaObra();
  const souAdmin = useSouAdministrador();
  const { confirmar, dialogElement } = useConfirmar();
  const podeCriar = podeNaObra('apr:criar', obraId);

  useEffect(() => { api.atividades.listar(obraId).then(setAtividades).catch(() => setAtividades([])); }, [obraId]);
  const opcoes = useMemo(() => atividades.map((a) => ({ id: a.id, rotulo: a.nome, descricao: a.gheSetor ?? undefined })), [atividades]);
  const abrir = (id: string) => navigate(`/gestao-sst/pfacs/${id}`);

  async function criar() {
    if (!form) return;
    try {
      setCriando(true);
      setErro(null);
      const { id } = await pfacsApi.criar(obraId, {
        atividadeId: form.atividadeId || null, atividadeNome: form.atividadeNome.trim() || null, copiarDeId: form.copiarDe?.id ?? null,
      });
      abrir(id);
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Falha ao criar o PFACS.');
      setCriando(false);
    }
  }

  async function excluir(p: PfacsResumo) {
    if (!(await confirmar(`Excluir ${p.numero}?`))) return;
    try { await pfacsApi.excluir(p.id); await recarregar(); } catch (e) { setErro(e instanceof Error ? e.message : 'Falha ao excluir.'); }
  }

  const colunas: Coluna<PfacsResumo>[] = [
    { chave: 'numero', rotulo: 'Número', render: (p) => `${p.numero} · rev. ${String(p.revisao).padStart(2, '0')}` },
    { chave: 'atividadeNome', rotulo: 'Atividade' },
    { chave: 'area', rotulo: 'UGB / área', render: (p) => p.area || '—' },
    { chave: 'dataVencimento', rotulo: 'Vencimento', render: (p) => {
      if (!p.dataVencimento) return '—';
      const dias = diasAte(p.dataVencimento);
      return <StatusChip tom={dias < 0 ? 'alerta' : dias <= 7 ? 'atencao' : 'neutro'}>{dias < 0 ? `Vencido ${dataBr(p.dataVencimento)}` : dataBr(p.dataVencimento)}</StatusChip>;
    } },
    { chave: 'pendencias', rotulo: 'Preenchimento', render: (p) => (
      <StatusChip tom={p.pendencias === 0 ? 'ok' : 'atencao'}>{p.pendencias === 0 ? 'Completo' : `${p.pendencias} ${p.pendencias === 1 ? 'pendência' : 'pendências'}`}</StatusChip>
    ) },
  ];

  return (
    <>
      {dialogElement}
      <ErroInline erro={erro} aoFechar={() => setErro(null)} />
      {podeCriar && !form && <div><Button appearance="primary" icon={<Add24Regular />} onClick={() => setForm(novo())}>Novo PFACS</Button></div>}
      <PainelCriacaoInline aberto={form !== null} titulo={form?.copiarDe ? `Copiar ${form.copiarDe.numero}` : 'Novo PFACS'}>
        {form && (
          <FormSection titulo="Qual atividade será planejada" primeira>
            <FormGrid>
              {opcoes.length > 0 && (
                <Campo span={6}>
                  <Field label="Atividade do PGR" hint="Traz o escopo, os riscos e as medidas já aprovados.">
                    <SeletorPesquisavel opcoes={opcoes} valor={form.atividadeId} aoMudar={(id) => setForm({ ...form, atividadeId: id, atividadeNome: '' })} placeholder="Buscar atividade" opcaoVazia="Nenhuma" />
                  </Field>
                </Campo>
              )}
              <Campo span={opcoes.length > 0 ? 6 : 12}>
                <Field label={opcoes.length > 0 ? 'Ou escreva a atividade' : 'Atividade'} hint={form.copiarDe ? 'Deixe em branco para manter a atividade copiada.' : opcoes.length === 0 ? 'A obra ainda não tem atividades no PGR.' : undefined}>
                  <Input value={form.atividadeNome} maxLength={300} disabled={form.atividadeId !== ''} onChange={(_, d) => setForm({ ...form, atividadeNome: d.value })} />
                </Field>
              </Campo>
            </FormGrid>
            <FormRodape info={form.copiarDe ? 'Vencimento, anexos e equipe não são copiados.' : undefined}>
              <Button onClick={() => setForm(null)}>Cancelar</Button>
              <Button appearance="primary" disabled={criando || (!form.copiarDe && !form.atividadeId && !form.atividadeNome.trim())} onClick={criar}>Criar e preencher</Button>
            </FormRodape>
          </FormSection>
        )}
      </PainelCriacaoInline>
      <Card>
        <DataTable
          aria-label="PFACS da obra"
          colunas={colunas}
          linhas={itens}
          chaveLinha={(p) => p.id}
          carregando={carregando}
          aoClicarLinha={(p) => abrir(p.id)}
          vazio={{ titulo: 'Nenhum PFACS nesta obra.', descricao: 'Crie um para cada atividade crítica: escavação acima de 1,20 m, içamento, andaime, demolição e outras.' }}
          acoesLinha={(p) => (
            <div style={{ display: 'flex', gap: 6 }}>
              {podeCriar && <BotaoAcao tom="ver" icon={<Copy24Regular />} aria-label="Copiar" onClick={(e) => { e.stopPropagation(); setForm({ ...novo(), copiarDe: p }); }} />}
              {souAdmin && <BotaoAcao tom="excluir" icon={<Delete24Regular />} aria-label="Excluir" onClick={(e) => { e.stopPropagation(); void excluir(p); }} />}
            </div>
          )}
        />
      </Card>
    </>
  );
}
