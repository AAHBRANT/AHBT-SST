// Histórico de paralisações da obra (20/12), dentro do painel de edição. Corrigir: quem edita a obra.
// Excluir: só Administrador (o servidor também recusa para os demais).
import { useCallback, useEffect, useState } from 'react';
import { Delete24Regular, Edit24Regular } from '@fluentui/react-icons';
import { api, type Obra, type ParalisacaoObra } from '../../lib/api';
import { formatarDiaMes } from '../../lib/paralisacaoObra';
import { ParalisarObraDialog } from './ParalisarObraDialog';
import { BotaoAcao, DataTable, FeedbackInline, StatusChip, useConfirmar, type Coluna, type Tom } from '@ui';

export interface HistoricoParalisacoesObraProps {
  obra: Pick<Obra, 'id' | 'nome'>;
  podeEditar: boolean;
  souAdmin: boolean;
  /** Muda quando a página paralisa/retoma, para recarregar a lista. */
  versao?: number;
  aoAlterar?: () => void;
}

const situacao: Record<ParalisacaoObra['situacao'], { rotulo: string; tom: Tom }> = {
  Agendada: { rotulo: 'Agendada', tom: 'info' },
  EmCurso: { rotulo: 'Em curso', tom: 'atencao' },
  Encerrada: { rotulo: 'Encerrada', tom: 'neutro' },
};

function periodo(p: ParalisacaoObra): string {
  const ano = (d: string) => d.slice(0, 4);
  const ini = `${formatarDiaMes(p.dataInicio)}/${ano(p.dataInicio)}`;
  if (p.dataRetorno) return `${ini} → ${formatarDiaMes(p.dataRetorno)}/${ano(p.dataRetorno)}`;
  if (p.dataRetornoPrevista)
    return `${ini} → previsto ${formatarDiaMes(p.dataRetornoPrevista)}/${ano(p.dataRetornoPrevista)}`;
  return `${ini} → sem previsão`;
}

export function HistoricoParalisacoesObra({ obra, podeEditar, souAdmin, versao, aoAlterar }: HistoricoParalisacoesObraProps) {
  const [itens, setItens] = useState<ParalisacaoObra[]>([]);
  const [carregando, setCarregando] = useState(true);
  const [erro, setErro] = useState<string | null>(null);
  const [editando, setEditando] = useState<ParalisacaoObra | null>(null);
  const { confirmar, dialogElement } = useConfirmar();

  const carregar = useCallback(async () => {
    try {
      setErro(null);
      setItens((await api.obras.listarParalisacoes(obra.id)) ?? []);
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Não foi possível carregar o histórico de paralisações.');
    } finally {
      setCarregando(false);
    }
  }, [obra.id]);

  useEffect(() => {
    void carregar();
  }, [carregar, versao]);

  async function excluir(p: ParalisacaoObra) {
    const ok = await confirmar({
      titulo: 'Excluir paralisação',
      mensagem: `Excluir a paralisação de ${periodo(p)}? Os dias desse período voltam a contar nos indicadores.`,
      rotuloConfirmar: 'Excluir',
      tom: 'destrutivo',
    });
    if (!ok) return;
    try {
      await api.obras.excluirParalisacao(obra.id, p.id);
      await carregar();
      aoAlterar?.();
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Não foi possível excluir a paralisação.');
    }
  }

  const colunas: Coluna<ParalisacaoObra>[] = [
    { chave: 'periodo', rotulo: 'Período', render: periodo },
    { chave: 'motivo', rotulo: 'Motivo', render: (p) => p.motivoDescricao },
    { chave: 'dias', rotulo: 'Dias', render: (p) => String(p.diasParalisados) },
    {
      chave: 'situacao',
      rotulo: 'Situação',
      render: (p) => <StatusChip tom={situacao[p.situacao]?.tom ?? 'neutro'}>{situacao[p.situacao]?.rotulo ?? p.situacao}</StatusChip>,
    },
    {
      chave: 'quem',
      rotulo: 'Registrada / retomada por',
      render: (p) =>
        [p.registradaPorNome ?? '—', p.retomadaAutomaticamente ? 'Retomada automática' : p.retomadaPorNome]
          .filter(Boolean)
          .join(' · '),
    },
  ];

  return (
    <div>
      {erro && <FeedbackInline tom="erro">{erro}</FeedbackInline>}
      <DataTable
        aria-label="Histórico de paralisações"
        densidade="compacta"
        colunas={colunas}
        linhas={itens}
        chaveLinha={(p) => p.id}
        carregando={carregando}
        vazio={{ titulo: 'Nenhuma paralisação registrada', descricao: 'Quando a obra parar, use "Paralisar obra".' }}
        acoesLinha={
          podeEditar || souAdmin
            ? (p) => (
                <>
                  {podeEditar && (
                    <BotaoAcao tom="ver" icon={<Edit24Regular />} aria-label="Corrigir" onClick={(ev) => { ev.stopPropagation(); setEditando(p); }} />
                  )}
                  {souAdmin && (
                    <BotaoAcao tom="excluir" icon={<Delete24Regular />} aria-label="Excluir" onClick={(ev) => { ev.stopPropagation(); void excluir(p); }} />
                  )}
                </>
              )
            : undefined
        }
      />
      <ParalisarObraDialog
        obra={obra}
        aberto={!!editando}
        paralisacao={editando}
        aoFechar={() => setEditando(null)}
        aoConcluir={async () => {
          setEditando(null);
          await carregar();
          aoAlterar?.();
        }}
      />
      {dialogElement}
    </div>
  );
}
