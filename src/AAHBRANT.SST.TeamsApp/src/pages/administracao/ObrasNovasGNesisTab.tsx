import { useCallback, useEffect, useState } from 'react';
import { Button, Card, DataTable, FeedbackInline, Legenda, SeloTexto, useConfirmar, type Coluna } from '@ui';
import { gnesisObras, type ObraGNesis } from '../../lib/gnesisObras';
import { useUsuarioLogado } from '../../lib/UsuarioLogadoContext';

export function ObrasNovasGNesisTab() {
  const { usuario, carregando } = useUsuarioLogado();
  if (carregando) return <Legenda>Carregando permissões…</Legenda>;
  if (!usuario?.ehAdministrador) return <FeedbackInline tom="aviso">A decisão sobre obras do G-NESIS é restrita à administração.</FeedbackInline>;
  return <Painel />;
}

const acoesLinha = { display: 'flex', gap: 8, justifyContent: 'flex-end', flexWrap: 'wrap' } as const;

function situacao(o: ObraGNesis): string {
  if (o.decisao === 'Ativada') {
    const ligada = o.obraCodigo ? ` · ligada a ${o.obraCodigo}` : '';
    return o.arquivadaNoGNesis ? `Obra ativa${ligada} · arquivada no G-NESIS` : `Obra ativa${ligada}`;
  }
  if (!o.decisaoAutomatica) return 'Não é obra';
  return o.statusGNesis === 'ARQUIVADO' ? 'Não é obra (arquivada no G-NESIS)' : 'Não é obra (marcada automaticamente)';
}

function Painel() {
  const [obras, setObras] = useState<ObraGNesis[] | null>(null);
  const [erro, setErro] = useState<string | null>(null);
  const [aviso, setAviso] = useState<string | null>(null);
  const [ocupado, setOcupado] = useState(false);
  const { confirmar, dialogElement } = useConfirmar();

  const carregar = useCallback(async () => {
    try { setObras(await gnesisObras.listar()); }
    catch (e) { setErro(e instanceof Error ? e.message : 'Falha ao carregar as obras do G-NESIS.'); }
  }, []);

  useEffect(() => { void carregar(); }, [carregar]);

  async function executar(acao: () => Promise<unknown>, mensagem: string) {
    setOcupado(true); setErro(null); setAviso(null);
    try { await acao(); setAviso(mensagem); }
    catch (e) { setErro(e instanceof Error ? e.message : 'Não foi possível concluir a operação.'); }
    finally { await carregar(); setOcupado(false); }
  }

  async function ativar(o: ObraGNesis) {
    const ok = await confirmar({
      titulo: 'Ativar como obra',
      mensagem: `A obra ${o.codigo} · ${o.nome} será criada no SST com o código, o nome e o endereço do G-NESIS, e ficará ligada a ele. Essa ligação é permanente.`,
      rotuloConfirmar: 'Ativar como obra', tom: 'neutro',
    });
    if (ok) await executar(() => gnesisObras.ativar(o.id), `Obra ${o.codigo} ativada. Anexe a logomarca no cadastro da obra.`);
  }

  const pendentes = (obras ?? []).filter(o => o.decisao === 'Pendente');
  const decididas = (obras ?? []).filter(o => o.decisao !== 'Pendente');
  const arquivadas = (obras ?? []).filter(o => o.arquivadaNoGNesis);
  const carregando = obras === null && erro === null;

  const colunasPendentes: Coluna<ObraGNesis>[] = [
    { chave: 'codigo', rotulo: 'Código', largura: '110px' },
    { chave: 'nome', rotulo: 'Nome no G-NESIS', render: o => <span>{o.nome}{o.pareceAdministrativa && <> <SeloTexto>parece administrativo</SeloTexto></>}</span> },
    { chave: 'local', rotulo: 'Local', render: o => o.local ?? '—' },
  ];
  const colunasDecididas: Coluna<ObraGNesis>[] = [
    { chave: 'codigo', rotulo: 'Código', largura: '110px' },
    { chave: 'nome', rotulo: 'Nome' },
    { chave: 'decisao', rotulo: 'Situação', render: o => <SeloTexto>{situacao(o)}</SeloTexto> },
  ];

  return <div style={{ display: 'grid', gap: 20 }}>
    {erro && <FeedbackInline tom="erro">{erro}</FeedbackInline>}
    {aviso && <FeedbackInline tom="sucesso">{aviso}</FeedbackInline>}
    {arquivadas.length > 0 && <FeedbackInline tom="aviso">
      {arquivadas.length === 1 ? 'Esta obra ativa foi arquivada' : 'Estas obras ativas foram arquivadas'} no G-NESIS: <b>{arquivadas.map(o => `${o.codigo} · ${o.nome}`).join('; ')}</b>.
      Nada foi desligado no SST. Confirme se a obra terminou e, se for o caso, ajuste o status dela no cadastro de obras.
    </FeedbackInline>}
    <FeedbackInline tom="info">Toda obra nova cadastrada no G-NESIS aparece aqui uma única vez. Você escolhe <b>Ativar como obra</b> (entra no SST já ligada ao G-NESIS) ou <b>Não é obra</b> (some para sempre, sem apagar nada).</FeedbackInline>

    <Card titulo="Aguardando decisão" acoes={<SeloTexto>{pendentes.length}</SeloTexto>}>
      <DataTable aria-label="Obras do G-NESIS aguardando decisão" colunas={colunasPendentes} linhas={pendentes}
        chaveLinha={o => o.id} carregando={carregando}
        vazio={{ titulo: 'Nenhuma obra aguardando decisão', descricao: 'Quando uma obra nova aparecer no G-NESIS, ela será listada aqui em até 15 minutos.' }}
        acoesLinha={o => <div style={acoesLinha}>
          <Button disabled={ocupado} onClick={() => void executar(() => gnesisObras.naoEhObra(o.id), `${o.codigo} marcada como Não é obra.`)}>Não é obra</Button>
          <Button appearance="primary" disabled={ocupado} onClick={() => void ativar(o)}>Ativar como obra</Button>
        </div>} />
      <p><Legenda>Obras arquivadas no G-NESIS e as que têm “teste” no nome já chegam marcadas como Não é obra, e você pode reverter. Matriz e Filiais devem ser marcadas como Não é obra.</Legenda></p>
    </Card>

    <Card titulo="Já decididas" acoes={<SeloTexto>{decididas.length}</SeloTexto>}>
      <DataTable aria-label="Obras do G-NESIS já decididas" colunas={colunasDecididas} linhas={decididas}
        chaveLinha={o => o.id} carregando={carregando}
        vazio={{ titulo: 'Nenhuma decisão registrada ainda' }}
        acoesLinha={o => o.decisao === 'NaoEhObra'
          ? <div style={acoesLinha}><Button disabled={ocupado} onClick={() => void executar(() => gnesisObras.desfazer(o.id), `${o.codigo} voltou para Aguardando decisão.`)}>Desfazer</Button></div>
          : null} />
    </Card>
    <Legenda>A obra ativada leva código, nome e endereço do G-NESIS; o nome do G-NESIS vira o nome oficial. “Não é obra” não aparece em nenhuma lista, filtro ou relatório do SST. O G-NESIS é consultado a cada 15 minutos.</Legenda>
    {dialogElement}
  </div>;
}
