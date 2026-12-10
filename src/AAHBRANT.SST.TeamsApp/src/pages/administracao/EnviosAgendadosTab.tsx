import { useCallback, useEffect, useState } from 'react';
import { Button, Card, DataTable, FeedbackInline, Legenda, StatusChip, Switch, Text, type Coluna } from '@ui';
import { api, TipoRelatorio, type EnvioAgendado } from '../../lib/api';
import { CampoDataCalendario } from '../../components/CampoDataCalendario';
import { EnviarTesteEnvioBotao } from './EnviarTesteEnvioBotao';

const INFO: Record<number, { nome: string; regra: string; quando: string; recebe: string }> = {
  [TipoRelatorio.ListaPresencaDds]: {
    nome: 'Lista de presença do DDS',
    regra: 'DDS encerrados ainda não informados, com o PDF',
    quando: 'Todo dia · 08:00',
    recebe: 'WhatsApp, sininho e Telegram · aba Destinatários',
  },
  [TipoRelatorio.AvisoDocumentosVencidos]: {
    nome: 'Aviso de documentos a renovar',
    regra: 'Itens das obras que precisam de renovação (Motor de Alertas)',
    quando: 'Segunda a sexta · 08:00',
    recebe: 'E-mail e sininho · responsáveis da obra',
  },
  [TipoRelatorio.AuditoriaAssinaturas]: {
    nome: 'Assinaturas pendentes',
    regra: 'Só sai se houver pendência. Ligue depois que a Meta aprovar o modelo do WhatsApp.',
    quando: 'Todo dia · 08:00',
    recebe: 'WhatsApp · técnico/engenheiro de segurança (só a obra dele) e Administrador (todas)',
  },
};

const br = (d: string | null) => (d ? `${d.slice(8, 10)}/${d.slice(5, 7)}/${d.slice(0, 4)}` : '');
const dataHora = (d: string | null) =>
  d ? new Date(d.endsWith('Z') ? d : `${d}Z`).toLocaleString('pt-BR', { dateStyle: 'short', timeStyle: 'short' }) : '';

// Envios agendados (10/12/2026): o Administrador liga, desliga e pausa (feriado, recesso) cada envio automático.
// As datas são escolhidas no mini calendário. Só Administrador (a API recusa os demais perfis).
export function EnviosAgendadosTab() {
  const [lista, setLista] = useState<EnvioAgendado[]>([]);
  const [carregando, setCarregando] = useState(true);
  const [erro, setErro] = useState<string | null>(null);
  const [aviso, setAviso] = useState<string | null>(null);
  const [recessoDe, setRecessoDe] = useState('');
  const [recessoAte, setRecessoAte] = useState('');
  const [pausando, setPausando] = useState(false);

  const carregar = useCallback(async () => {
    setCarregando(true);
    try {
      setLista(await api.enviosAgendados.listar());
    } catch {
      setErro('Não foi possível carregar os envios. Esta tela é só para o perfil Administrador.');
    } finally {
      setCarregando(false);
    }
  }, []);

  useEffect(() => {
    void carregar();
  }, [carregar]);

  async function salvar(e: EnvioAgendado, ligado: boolean, de: string | null, ate: string | null, mensagem: string) {
    setErro(null);
    try {
      await api.enviosAgendados.salvar(e.tipo, {
        ligado,
        pausadoDe: de,
        pausadoAte: ate,
        horario: e.horario,
        diasSemana: e.diasSemana,
        canais: e.canais,
        avisarFalha: e.avisarFalha,
        opcoes: e.opcoes,
      });
      setAviso(`${INFO[e.tipo]?.nome}: ${mensagem}`);
      await carregar();
    } catch (ex) {
      setErro(ex instanceof Error ? ex.message : 'Não foi possível salvar. Tente de novo.');
    }
  }

  async function pausarTodos() {
    if (!recessoDe || !recessoAte) return;
    setPausando(true);
    setErro(null);
    try {
      await api.enviosAgendados.pausarTodos(recessoDe, recessoAte);
      setAviso(`Todos os envios pausados de ${br(recessoDe)} até ${br(recessoAte)}. Voltam sozinhos no dia seguinte.`);
      await carregar();
    } catch (ex) {
      setErro(ex instanceof Error ? ex.message : 'Não foi possível pausar. Tente de novo.');
    } finally {
      setPausando(false);
    }
  }

  const colunas: Coluna<EnvioAgendado>[] = [
    {
      chave: 'tipo',
      rotulo: 'Envio',
      render: (e) => (
        <div>
          <strong>{INFO[e.tipo]?.nome ?? `Envio ${e.tipo}`}</strong>
          <Legenda>{INFO[e.tipo]?.regra}</Legenda>
          {e.alteradoPorNome && e.alteradoEm && (
            <Legenda>{`Alterado por ${e.alteradoPorNome} em ${dataHora(e.alteradoEm)}`}</Legenda>
          )}
        </div>
      ),
    },
    {
      chave: 'ligado',
      rotulo: 'Ligado',
      render: (e) => (
        <Switch
          checked={e.ligado}
          label={e.ligado ? 'Ligado' : 'Desligado'}
          aria-label={`Ligar ${INFO[e.tipo]?.nome}`}
          onChange={(_, d) =>
            void salvar(e, d.checked, e.pausadoDe, e.pausadoAte, d.checked ? 'ligado.' : 'desligado.')
          }
        />
      ),
    },
    { chave: 'quando', rotulo: 'Quando', render: (e) => INFO[e.tipo]?.quando },
    { chave: 'recebe', rotulo: 'Por onde e quem recebe', render: (e) => <Legenda>{INFO[e.tipo]?.recebe}</Legenda> },
    {
      chave: 'pausa',
      rotulo: 'Pausar até',
      render: (e) =>
        e.pausadoAte ? (
          <div style={{ display: 'grid', gap: 4 }}>
            <StatusChip tom={e.emPausaHoje ? 'atencao' : 'info'}>
              {`Pausado de ${br(e.pausadoDe)} até ${br(e.pausadoAte)}`}
            </StatusChip>
            <Button appearance="subtle" size="small" onClick={() => void salvar(e, e.ligado, null, null, 'pausa retirada.')}>
              Tirar pausa
            </Button>
          </div>
        ) : (
          <CampoDataCalendario
            value=""
            aria-label={`Pausar ${INFO[e.tipo]?.nome} até`}
            onChange={(v) => v && void salvar(e, e.ligado, null, v, `pausado até ${br(v)}.`)}
          />
        ),
    },
    {
      chave: 'ultimo',
      rotulo: 'Último envio',
      render: (e) =>
        e.ultimaExecucaoEm ? (
          <div>
            <Text size={200}>{dataHora(e.ultimaExecucaoEm)}</Text>
            <Legenda>
              {e.ultimaQuantidade ? `${e.ultimaQuantidade} enviado(s)` : 'Rodou, nada para enviar'}
            </Legenda>
          </div>
        ) : (
          <StatusChip tom="neutro">Ainda não rodou</StatusChip>
        ),
    },
    {
      chave: 'teste',
      rotulo: 'Teste',
      render: (e) =>
        e.tipo === TipoRelatorio.AvisoDocumentosVencidos ? (
          <Legenda>Por e-mail</Legenda>
        ) : (
          <EnviarTesteEnvioBotao tipo={e.tipo} nome={INFO[e.tipo]?.nome ?? ''} />
        ),
    },
  ];

  return (
    <div style={{ display: 'grid', gap: 12 }}>
      {erro && <FeedbackInline tom="erro" aoFechar={() => setErro(null)}>{erro}</FeedbackInline>}
      {aviso && <FeedbackInline tom="sucesso" aoFechar={() => setAviso(null)}>{aviso}</FeedbackInline>}
      <Card titulo="Pausar todos os envios (feriado ou recesso)">
        <Legenda>
          Escolha as datas no calendário. Nenhum envio sai nesse período e, no dia seguinte ao fim, tudo volta sozinho.
        </Legenda>
        <div style={{ display: 'flex', gap: 12, alignItems: 'center', flexWrap: 'wrap', marginTop: 8 }}>
          <Text>De</Text>
          <CampoDataCalendario value={recessoDe} aria-label="Início da pausa" onChange={setRecessoDe} />
          <Text>até</Text>
          <CampoDataCalendario value={recessoAte} aria-label="Fim da pausa" onChange={setRecessoAte} />
          <Button appearance="primary" disabled={!recessoDe || !recessoAte || pausando} onClick={() => void pausarTodos()}>
            {pausando ? 'Pausando…' : 'Pausar todos'}
          </Button>
        </div>
      </Card>
      <Card titulo="Envios agendados">
        <Legenda>
          Ligue, desligue ou pause cada envio automático. Quem recebe vem do perfil de cada usuário (WhatsApp com
          autorização LGPD) e da aba Destinatários. Só o Administrador vê e altera esta tela.
        </Legenda>
        <DataTable aria-label="Envios agendados" colunas={colunas} linhas={lista} chaveLinha={(e) => String(e.tipo)} carregando={carregando} />
      </Card>
    </div>
  );
}
