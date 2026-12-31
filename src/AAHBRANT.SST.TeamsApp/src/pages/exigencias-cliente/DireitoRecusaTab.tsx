import { useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { BotaoAcao, Button, Card, DataTable, FeedbackInline, FormRodape, FormSection, PainelCriacaoInline, StatusChip, useConfirmar, type Coluna } from '@ui';
import { Delete24Regular, HandRight24Regular } from '@fluentui/react-icons';
import { recusaApi, Situacao, situacaoLabel, type DireitoRecusaResumo, type RegistroRecusa } from '../../lib/direitoRecusa';
import { dataBr } from '../../lib/exigenciasCliente';
import { usePodeNaObra, useSouAdministrador } from '../../lib/UsuarioLogadoContext';
import { ErroInline, useListaExigencia } from './comum';
import { FormRegistroRecusa, registroCompleto, registroVazio } from './FormRegistroRecusa';

export const tomSituacao = (s: number) => (s === Situacao.Encerrado ? 'ok' : s === Situacao.GestaoRever ? 'alerta' : 'atencao') as 'ok' | 'alerta' | 'atencao';

export function DireitoRecusaTab({ obraId }: { obraId: string }) {
  const navigate = useNavigate();
  const { itens, carregando, erro, setErro, recarregar } = useListaExigencia(obraId, recusaApi.listar);
  const [form, setForm] = useState<RegistroRecusa | null>(null);
  const [salvando, setSalvando] = useState(false);
  const podeCriar = usePodeNaObra()('apr:criar', obraId);
  const souAdmin = useSouAdministrador();
  const { confirmar, dialogElement } = useConfirmar();
  const abrir = (id: string) => navigate(`/gestao-sst/direito-recusa/${id}`);
  const abertos = itens.filter((r) => r.situacao !== Situacao.Encerrado).length;
  const ano = new Date().getFullYear();
  const noAno = itens.filter((r) => r.data.startsWith(String(ano))).length;

  async function registrar() {
    if (!form) return;
    try {
      setSalvando(true);
      setErro(null);
      abrir((await recusaApi.registrar(obraId, form)).id);
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Falha ao registrar.');
      setSalvando(false);
    }
  }
  async function excluir(r: DireitoRecusaResumo) {
    if (!(await confirmar(`Excluir ${r.numero}?`))) return;
    try { await recusaApi.excluir(r.id); await recarregar(); } catch (e) { setErro(e instanceof Error ? e.message : 'Falha ao excluir.'); }
  }

  const colunas: Coluna<DireitoRecusaResumo>[] = [
    { chave: 'numero', rotulo: 'Número' },
    { chave: 'data', rotulo: 'Data', render: (r) => dataBr(r.data) },
    { chave: 'local', rotulo: 'Local ou equipamento' },
    { chave: 'empresa', rotulo: 'Empresa' },
    { chave: 'riscoProcede', rotulo: 'Risco procede', render: (r) => (r.riscoProcede == null ? '—' : r.riscoProcede ? 'Sim' : 'Não') },
    { chave: 'situacao', rotulo: 'Situação', render: (r) => <StatusChip tom={tomSituacao(r.situacao)}>{situacaoLabel[r.situacao]}</StatusChip> },
  ];

  return (
    <>
      {dialogElement}
      <ErroInline erro={erro} aoFechar={() => setErro(null)} />
      {abertos > 0 && (
        <FeedbackInline tom="aviso">{abertos === 1 ? '1 atividade parada' : `${abertos} atividades paradas`} por Direito de Recusa. Ninguém pode executar até o encerramento.</FeedbackInline>
      )}
      {podeCriar && !form && <div><Button appearance="primary" icon={<HandRight24Regular />} onClick={() => setForm(registroVazio())}>Registrar recusa</Button></div>}
      <PainelCriacaoInline aberto={form !== null} titulo="Registrar Direito de Recusa">
        {form && (
          <FormSection titulo="O que foi observado" primeira>
            <FormRegistroRecusa obraId={obraId} valor={form} aoMudar={setForm} />
            <FormRodape info="Pare a atividade agora. O registro não pode gerar punição a quem recusou.">
              <Button onClick={() => setForm(null)}>Cancelar</Button>
              <Button appearance="primary" disabled={salvando || !registroCompleto(form)} onClick={registrar}>Registrar</Button>
            </FormRodape>
          </FormSection>
        )}
      </PainelCriacaoInline>
      <Card titulo={`Registros em ${ano}: ${noAno}`}>
        <DataTable aria-label="Direitos de Recusa da obra" colunas={colunas} linhas={itens} chaveLinha={(r) => r.id} carregando={carregando} aoClicarLinha={(r) => abrir(r.id)}
          vazio={{ titulo: 'Nenhum Direito de Recusa nesta obra.', descricao: 'Registre quando alguém parar uma atividade por risco grave e iminente.' }}
          acoesLinha={(r) => souAdmin && <BotaoAcao tom="excluir" icon={<Delete24Regular />} aria-label={`Excluir ${r.numero}`} onClick={(e) => { e.stopPropagation(); void excluir(r); }} />} />
      </Card>
    </>
  );
}
