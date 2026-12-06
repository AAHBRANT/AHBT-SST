import { useMemo, useState, type CSSProperties } from 'react';
import { ErrorCircle20Regular, VehicleTruckProfile20Regular } from '@fluentui/react-icons';
import { Button, Card, DataTable, Legenda, StatusChip, designTokens, tokensUi, type Coluna, type Tom } from '@ui';
import type { EstoqueEpiPainelItem } from '../../lib/api';
import { coberturaDias, diasAte, type CategoriaACaminho, type PedidoACaminhoItem, type PedidosACaminho } from '../../lib/pedidosGNesis';

// "EPI a caminho" (pedidos em aberto do G-NESIS) e o alerta de EPI abaixo do mínimo sem reposição prevista.
// A cobertura em dias usa o mesmo consumo de 90 dias do mínimo sugerido (CalculadoraEstoqueEpi).

type Filtro = 'todos' | 'atrasados' | CategoriaACaminho;

const FILTROS: { chave: Filtro; rotulo: string }[] = [
  { chave: 'todos', rotulo: 'Todos' },
  { chave: 'atrasados', rotulo: 'Atrasados' },
  { chave: 'EPI', rotulo: 'EPI' },
  { chave: 'EPC', rotulo: 'EPC' },
  { chave: 'UNIFORME', rotulo: 'Uniforme' },
  { chave: 'A_CONFIRMAR', rotulo: 'A confirmar' },
];

const ROTULO_CATEGORIA: Record<CategoriaACaminho, string> = { EPI: 'EPI', EPC: 'EPC', UNIFORME: 'Uniforme', A_CONFIRMAR: 'A confirmar na chegada' };

const estilos: Record<string, CSSProperties> = {
  critico: {
    display: 'flex', gap: tokensUi.espaco.md, alignItems: 'flex-start', flexWrap: 'wrap',
    padding: `${tokensUi.espaco.md} ${tokensUi.espaco.lg}`, borderRadius: tokensUi.raio.md,
    background: designTokens.colorSurface, border: `1px solid ${tokensUi.status.alerta.fundo}`,
    borderLeft: `5px solid ${tokensUi.status.alerta.tinta}`,
  },
  criticoTitulo: { fontWeight: 700, color: tokensUi.status.alerta.tinta, fontSize: '14px' },
  criticoLista: { display: 'flex', flexWrap: 'wrap', gap: `4px ${tokensUi.espaco.lg}`, marginTop: '6px', fontSize: '13px' },
  filtros: { display: 'flex', flexWrap: 'wrap', gap: tokensUi.espaco.sm },
  nome: { fontWeight: 600, fontSize: '14px' },
  sub: { display: 'block', fontSize: '12px', color: designTokens.colorNeutralMedium },
  ruim: { display: 'block', fontSize: '11px', fontWeight: 600, color: tokensUi.status.alerta.tinta },
  ok: { display: 'block', fontSize: '11px', color: tokensUi.status.ok.tinta },
  barra: { width: 110, height: 6, borderRadius: 4, background: tokensUi.bordaSuave, overflow: 'hidden', marginTop: 6 },
};

const fmtData = (d: string | null) => (d ? new Date(d).toLocaleDateString('pt-BR', { timeZone: 'UTC' }) : '—');
const fmtQtd = (n: number) => n.toLocaleString('pt-BR', { maximumFractionDigits: 2 });

function textoCobertura(dias: number | null) {
  return dias == null ? 'sem histórico' : `dura ~${dias} dia${dias === 1 ? '' : 's'}`;
}

// Risco: atrasado com cobertura curta primeiro; depois quem acaba antes de chegar; depois pelo prazo.
interface Linha extends PedidoACaminhoItem {
  chave: string;
  saldoTexto: string | null;
  cobertura: number | null;
  faltaAntes: boolean;
  diasPrazo: number | null;
}

export function ACaminhoGNesis({
  pedidos, itensEstoque, erro, aoAvisarCompras,
}: {
  pedidos: PedidosACaminho | null;
  itensEstoque: EstoqueEpiPainelItem[];
  erro: string | null;
  aoAvisarCompras: () => void;
}) {
  const [filtro, setFiltro] = useState<Filtro>('todos');
  const porEpi = useMemo(() => new Map(itensEstoque.map((i) => [i.catalogoEpiId, i])), [itensEstoque]);

  const linhas: Linha[] = useMemo(() => {
    return (pedidos?.itens ?? []).map((p, idx) => {
      const estoque = p.categoria === 'EPI' && p.catalogoId ? porEpi.get(p.catalogoId) : undefined;
      const cobertura = estoque ? coberturaDias(estoque.disponivel, estoque.consumoUltimos90Dias) : null;
      const diasPrazo = diasAte(p.prazoEfetivo);
      // Acaba antes de chegar: cobertura menor que os dias até o prazo (atrasado = já devia ter chegado, uma semana de folga).
      const faltaAntes = cobertura != null && (p.atrasado ? cobertura < 7 : diasPrazo != null && cobertura < diasPrazo);
      return {
        ...p,
        chave: `${p.pedidoCodigo}-${idx}`,
        saldoTexto: estoque ? `${Math.max(0, estoque.disponivel)} un${estoque.situacao === 'abaixoMinimo' || estoque.situacao === 'zerado' ? ' · abaixo do mínimo' : ''}` : null,
        cobertura,
        faltaAntes,
        diasPrazo,
      };
    }).sort((a, b) =>
      Number(b.atrasado && b.faltaAntes) - Number(a.atrasado && a.faltaAntes)
      || Number(b.faltaAntes) - Number(a.faltaAntes)
      || Number(b.atrasado) - Number(a.atrasado)
      || (a.diasPrazo ?? 9999) - (b.diasPrazo ?? 9999)
      || a.nome.localeCompare(b.nome, 'pt-BR'));
  }, [pedidos, porEpi]);

  // EPI abaixo do mínimo (ou zerado) sem nenhum pedido de EPI a caminho para o mesmo item do catálogo.
  const semReposicao = useMemo(() => {
    const aCaminho = new Set((pedidos?.itens ?? []).filter((p) => p.categoria === 'EPI' && p.catalogoId).map((p) => p.catalogoId));
    return itensEstoque
      .filter((i) => (i.situacao === 'abaixoMinimo' || i.situacao === 'zerado') && !aCaminho.has(i.catalogoEpiId))
      .map((i) => ({ item: i, cobertura: coberturaDias(i.disponivel, i.consumoUltimos90Dias) }))
      .sort((a, b) => (a.cobertura ?? 9999) - (b.cobertura ?? 9999));
  }, [pedidos, itensEstoque]);

  const visiveis = linhas.filter((l) => filtro === 'todos' || (filtro === 'atrasados' ? l.atrasado : l.categoria === filtro));
  const pedidosDistintos = new Set(linhas.map((l) => l.pedidoCodigo)).size;
  const atrasados = linhas.filter((l) => l.atrasado).length;
  const atualizado = pedidos?.atualizadoEmUtc ? new Date(pedidos.atualizadoEmUtc + (pedidos.atualizadoEmUtc.endsWith('Z') ? '' : 'Z')) : null;

  const colunas: Coluna<Linha>[] = [
    {
      chave: 'nome', rotulo: 'Item', render: (l) => {
        const pct = l.quantidadePedida > 0 ? Math.min(100, (l.quantidadeRecebida / l.quantidadePedida) * 100) : 0;
        return (
          <div>
            <span style={estilos.nome}>{l.nome}{l.tamanho ? ` — ${l.tamanho}` : ''}</span>
            <span style={estilos.sub}>{ROTULO_CATEGORIA[l.categoria]}</span>
            <div style={estilos.barra} aria-hidden="true"><div style={{ width: `${pct}%`, height: '100%', background: designTokens.colorPrimary }} /></div>
          </div>
        );
      },
    },
    {
      chave: 'quantidadePendente', rotulo: 'Falta chegar', render: (l) => (
        <div>
          <b style={{ fontSize: 16 }}>{fmtQtd(l.quantidadePendente)}</b> {l.unidade}
          {l.quantidadeRecebida > 0 && <span style={estilos.sub}>{fmtQtd(l.quantidadeRecebida)} de {fmtQtd(l.quantidadePedida)} recebidos</span>}
        </div>
      ),
    },
    {
      chave: 'estoque', rotulo: 'Estoque hoje', render: (l) => l.saldoTexto == null ? <span style={estilos.sub}>—</span> : (
        <div>
          <span>{l.saldoTexto}</span>
          <span style={l.faltaAntes ? estilos.ruim : estilos.ok}>
            {textoCobertura(l.cobertura)}{l.faltaAntes ? (l.atrasado ? ' · pode faltar' : ' · falta antes de chegar') : ''}
          </span>
        </div>
      ),
    },
    {
      chave: 'prazoEfetivo', rotulo: 'Prazo', render: (l) => (
        <div>
          {fmtData(l.prazoEfetivo)}
          <span style={estilos.sub}>
            {l.diasPrazo == null ? '' : l.diasPrazo < 0 ? `${-l.diasPrazo} dia(s) de atraso` : l.diasPrazo === 0 ? 'hoje' : `em ${l.diasPrazo} dia(s)`}
            {l.adiamentos > 0 ? ` · adiado ${l.adiamentos}×` : ''}
          </span>
        </div>
      ),
    },
    {
      chave: 'situacao', rotulo: 'Situação', render: (l) => {
        const [tom, texto]: [Tom, string] = l.atrasado ? ['alerta', 'Atrasado'] : l.entregaParcial ? ['atencao', 'Entrega parcial'] : ['ok', 'Em dia'];
        return <StatusChip tom={tom}>{texto}</StatusChip>;
      },
    },
    { chave: 'pedidoCodigo', rotulo: 'Pedido / Fornecedor', render: (l) => <div>{l.pedidoCodigo}<span style={estilos.sub}>{l.fornecedor ?? '—'}</span></div> },
  ];

  return (
    <>
      {semReposicao.length > 0 && (
        <div style={estilos.critico} role="alert">
          <ErrorCircle20Regular style={{ color: tokensUi.status.alerta.tinta, flexShrink: 0, marginTop: 2 }} aria-hidden="true" />
          <div style={{ flex: '1 1 320px' }}>
            <div style={estilos.criticoTitulo}>
              {semReposicao.length} EPI{semReposicao.length === 1 ? '' : 's'} abaixo do mínimo sem reposição prevista
            </div>
            <div style={estilos.criticoLista}>
              {semReposicao.slice(0, 6).map(({ item, cobertura }) => (
                <span key={item.catalogoEpiId}>
                  <b>{item.nome}</b> · {Math.max(0, item.disponivel)} un · {textoCobertura(cobertura)}
                </span>
              ))}
              {semReposicao.length > 6 && <span>e mais {semReposicao.length - 6}</span>}
            </div>
          </div>
          <Button appearance="primary" onClick={aoAvisarCompras}>Avisar compras</Button>
        </div>
      )}

      <Card
        titulo={<span style={{ display: 'inline-flex', alignItems: 'center', gap: 8 }}><VehicleTruckProfile20Regular aria-hidden="true" />A caminho ({linhas.length})</span>}
        subtitulo={erro
          ? erro
          : `${pedidosDistintos} pedido(s) em entrega no G-NESIS${atrasados > 0 ? ` · ${atrasados} item(ns) atrasado(s)` : ''}. Ordenado por risco${atualizado ? ` · atualizado ${atualizado.toLocaleString('pt-BR', { dateStyle: 'short', timeStyle: 'short' })}` : ''}.`}
        densidade="compacta"
      >
        <div style={{ ...estilos.filtros, paddingBottom: tokensUi.espaco.md }} role="group" aria-label="Filtrar itens a caminho">
          {FILTROS.map((f) => (
            <Button key={f.chave} size="small" shape="circular" appearance={filtro === f.chave ? 'primary' : 'outline'} aria-pressed={filtro === f.chave} onClick={() => setFiltro(f.chave)}>
              {f.rotulo}
            </Button>
          ))}
        </div>
        <DataTable
          aria-label="Itens de EPI, EPC e uniforme a caminho"
          densidade="compacta"
          colunas={colunas}
          linhas={visiveis}
          chaveLinha={(l) => l.chave}
          vazio={{ titulo: linhas.length === 0 ? 'Nenhum pedido de EPI, EPC ou uniforme em entrega para esta obra.' : 'Nenhum item com esse filtro.' }}
        />
        <div style={{ paddingTop: tokensUi.espaco.md }}>
          <Legenda>Fonte: pedidos do G-NESIS (sem preços). "Dura" = disponível ÷ consumo médio dos últimos 90 dias. "A confirmar" = item ainda sem vínculo; o técnico confirma quando chegar.</Legenda>
        </div>
      </Card>
    </>
  );
}
