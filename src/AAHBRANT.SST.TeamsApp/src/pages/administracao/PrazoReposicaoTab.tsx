import { useCallback, useEffect, useState } from 'react';
import { Button, Card, DataTable, FeedbackInline, KpiCard, Legenda, StatusChip, type Coluna } from '@ui';
import { prazoReposicaoEpi, type PrazoReposicaoConfiguracao, type PrazoReposicaoObra } from '../../lib/prazoReposicaoEpi';
import { useUsuarioLogado } from '../../lib/UsuarioLogadoContext';

// Administração > Integrações > Prazo de reposição (mockup aprovado em 06/12/2026).
// Um único campo: o prazo padrão das obras sem histórico de pedidos no G-NESIS.
export function PrazoReposicaoTab() {
  const { usuario, carregando } = useUsuarioLogado();
  if (carregando) return <Legenda>Carregando permissões…</Legenda>;
  if (!usuario?.ehAdministrador) return <FeedbackInline tom="aviso">O prazo de reposição padrão é ajustado só pela administração.</FeedbackInline>;
  return <Painel />;
}

const MIN = 1;
const MAX = 120;

const estilos = {
  linha: { display: 'flex', alignItems: 'center', gap: 16, flexWrap: 'wrap' },
  numero: { display: 'flex', alignItems: 'center', height: 44, border: '1px solid var(--sst-border-soft)', borderRadius: 10, overflow: 'hidden' },
  botaoNum: { width: 40, height: '100%', border: 'none', background: 'var(--sst-status-neutro-fundo)', fontSize: 18, cursor: 'pointer', color: 'inherit' },
  input: { width: 64, height: '100%', border: 'none', textAlign: 'center', fontSize: 20, fontWeight: 700, fontFamily: 'inherit', background: 'transparent', color: 'inherit' },
  passos: { display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(220px, 1fr))', gap: 12 },
  passo: { border: '1px solid var(--sst-border-soft)', borderRadius: 12, padding: '12px 14px', fontSize: 13, lineHeight: 1.45 },
  numPasso: { display: 'inline-grid', placeItems: 'center', width: 20, height: 20, borderRadius: '50%', background: '#670000', color: '#fff', fontSize: 11, marginRight: 6 },
  kpis: { display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(200px, 1fr))', gap: 12, marginBottom: 12 },
} as const;

function dataHora(iso: string | null): string {
  if (!iso) return '';
  return new Date(iso.endsWith('Z') ? iso : `${iso}Z`).toLocaleString('pt-BR', { dateStyle: 'short', timeStyle: 'short' });
}

function Painel() {
  const [dados, setDados] = useState<PrazoReposicaoConfiguracao | null>(null);
  const [dias, setDias] = useState<number>(15);
  const [erro, setErro] = useState<string | null>(null);
  const [aviso, setAviso] = useState<string | null>(null);
  const [salvando, setSalvando] = useState(false);

  const carregar = useCallback(async () => {
    try {
      const d = await prazoReposicaoEpi.obter();
      setDados(d);
      setDias(d.padraoDias);
    } catch (e) { setErro(e instanceof Error ? e.message : 'Falha ao carregar o prazo de reposição.'); }
  }, []);

  useEffect(() => { void carregar(); }, [carregar]);

  const valido = Number.isInteger(dias) && dias >= MIN && dias <= MAX;
  const mudou = dados !== null && dias !== dados.padraoDias;

  async function salvar() {
    if (!valido) return;
    setSalvando(true); setErro(null); setAviso(null);
    try {
      await prazoReposicaoEpi.definirPadrao(dias);
      setAviso(`Prazo padrão salvo: ${dias} dias. Já vale para as obras sem histórico.`);
      await carregar();
    } catch (e) { setErro(e instanceof Error ? e.message : 'Não foi possível salvar o prazo padrão.'); }
    finally { setSalvando(false); }
  }

  const ajustar = (delta: number) => setDias(d => Math.min(MAX, Math.max(MIN, (Number.isFinite(d) ? d : MIN) + delta)));

  const obras = dados?.obras ?? [];
  const calculadas = obras.filter(o => o.calculado).length;
  const colunas: Coluna<PrazoReposicaoObra>[] = [
    { chave: 'obraNome', rotulo: 'Obra' },
    { chave: 'dias', rotulo: 'Prazo', largura: '110px', render: o => <b style={{ fontVariantNumeric: 'tabular-nums' }}>{o.dias} {o.dias === 1 ? 'dia' : 'dias'}</b> },
    { chave: 'calculado', rotulo: 'Origem', largura: '150px', render: o => o.calculado
      ? <StatusChip tom="ok">Calculado</StatusChip>
      : <StatusChip tom="neutro">Padrão</StatusChip> },
    { chave: 'pedidosMedidos', rotulo: 'Pedidos medidos', largura: '150px', render: o => o.pedidosMedidos },
  ];

  return <div style={{ display: 'grid', gap: 16 }}>
    {erro && <FeedbackInline tom="erro">{erro}</FeedbackInline>}
    {aviso && <FeedbackInline tom="sucesso">{aviso}</FeedbackInline>}

    <Card titulo="Prazo de reposição padrão"
      subtitulo="Usado no mínimo sugerido de EPI das obras que ainda não têm histórico de entregas no G-NESIS. Vale para todas as obras.">
      <div style={estilos.linha}>
        <div style={estilos.numero}>
          <button type="button" style={estilos.botaoNum} aria-label="Diminuir um dia" onClick={() => ajustar(-1)} disabled={salvando || dias <= MIN}>−</button>
          <input style={estilos.input} aria-label="Prazo padrão em dias" inputMode="numeric" value={Number.isFinite(dias) ? dias : ''}
            onChange={e => setDias(parseInt(e.target.value.replace(/\D/g, ''), 10))} disabled={salvando} />
          <button type="button" style={estilos.botaoNum} aria-label="Aumentar um dia" onClick={() => ajustar(1)} disabled={salvando || dias >= MAX}>+</button>
        </div>
        <b>dias</b>
        <Button appearance="primary" onClick={() => void salvar()} disabled={!valido || !mudou || salvando}>{salvando ? 'Salvando…' : 'Salvar'}</Button>
        {dados?.alteradoEmUtc && <Legenda>Último ajuste: {dataHora(dados.alteradoEmUtc)}{dados.alteradoPor ? ` por ${dados.alteradoPor}` : ''}</Legenda>}
        {dados && !dados.alteradoEmUtc && <Legenda>Valor inicial do sistema, ainda não ajustado.</Legenda>}
      </div>
      {!valido && <div style={{ marginTop: 8 }}><FeedbackInline tom="aviso">Use um valor entre {MIN} e {MAX} dias.</FeedbackInline></div>}
    </Card>

    <Card titulo="Como o sistema decide o prazo de cada obra" subtitulo="Ninguém precisa digitar o prazo na obra. O sistema escolhe sozinho:">
      <div style={estilos.passos}>
        <div style={estilos.passo}><b style={{ display: 'block', marginBottom: 4 }}><span style={estilos.numPasso}>1</span>Com histórico</b>
          Com 3 ou mais pedidos recebidos nos últimos 180 dias: usa o tempo real entre a ordem de compra e o recebimento (o valor do meio).</div>
        <div style={estilos.passo}><b style={{ display: 'block', marginBottom: 4 }}><span style={estilos.numPasso}>2</span>Sem histórico</b>
          Usa o prazo padrão acima. Quando a obra juntar 3 pedidos recebidos, passa a usar o cálculo dela.</div>
        <div style={estilos.passo}><b style={{ display: 'block', marginBottom: 4 }}><span style={estilos.numPasso}>3</span>Atualização</b>
          O cálculo é refeito a cada 15 minutos, junto com a leitura dos pedidos do G-NESIS.</div>
      </div>
    </Card>

    <Card titulo="Prazo de cada obra hoje" subtitulo="Somente consulta. Obras concluídas e encerradas não aparecem.">
      <div style={estilos.kpis}>
        <KpiCard rotulo="obras com prazo calculado" valor={calculadas} tom="ok" carregando={dados === null && !erro} />
        <KpiCard rotulo="obras no padrão" valor={obras.length - calculadas} tom="neutro" indice={1} carregando={dados === null && !erro} />
      </div>
      <DataTable aria-label="Prazo de reposição de cada obra" colunas={colunas} linhas={obras}
        chaveLinha={o => o.obraId} carregando={dados === null && !erro} vazio={{ titulo: 'Nenhuma obra ativa.' }} />
    </Card>

    <FeedbackInline tom="info"><b>Quem pode alterar:</b> só o perfil Administrador. A mudança do padrão vale na hora para as obras sem histórico e fica registrada na trilha de auditoria.</FeedbackInline>
  </div>;
}
