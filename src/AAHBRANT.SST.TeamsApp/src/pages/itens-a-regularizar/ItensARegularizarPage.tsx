import { useEffect, useMemo, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { makeStyles } from '@fluentui/react-components';
import { ArrowDownload24Regular } from '@fluentui/react-icons';
import {
  Button,
  Carregando,
  DataTable,
  designTokens,
  FeedbackInline,
  FiltroRapido,
  KpiCard,
  PageHeader,
  Select,
  tokensUi,
  type Coluna,
} from '@ui';
import { api, type ItemARegularizar, type ItensARegularizar } from '../../lib/api';

// Itens a regularizar (11/12/2026): a lista exata do aviso diário (WhatsApp e e-mail) para quem está logado, só das
// obras dessa pessoa. É a tela que o botão "Ver no SST" do WhatsApp abre. Mais antigo primeiro; cada item abre onde
// se regulariza. No celular vira cartões. Visual aprovado em docs/mockups/whatsapp-itens-a-regularizar-2026-12-11.html.

const TODOS = '';

const useEstilos = makeStyles({
  kpis: {
    display: 'grid',
    gridTemplateColumns: 'repeat(auto-fit, minmax(150px, 1fr))',
    gap: tokensUi.espaco.md,
    marginBottom: tokensUi.espaco.lg,
  },
  filtros: {
    display: 'flex',
    flexWrap: 'wrap',
    gap: tokensUi.espaco.md,
    alignItems: 'center',
    marginBottom: tokensUi.espaco.md,
  },
  obra: { minWidth: '200px' },
  tabela: { '@media (max-width: 700px)': { display: 'none' } },
  cartoes: {
    display: 'none',
    '@media (max-width: 700px)': { display: 'grid', gap: tokensUi.espaco.sm },
  },
  cartao: {
    display: 'flex',
    alignItems: 'center',
    gap: tokensUi.espaco.md,
    padding: '10px 12px',
    borderRadius: tokensUi.raio.md,
    backgroundColor: designTokens.colorSurface,
    boxShadow: tokensUi.sombraLinha,
    border: 'none',
    textAlign: 'left',
    fontFamily: 'inherit',
    cursor: 'pointer',
    width: '100%',
  },
  tipo: {
    fontSize: '10.5px',
    fontWeight: 700,
    textTransform: 'uppercase',
    letterSpacing: '.4px',
    color: designTokens.colorPrimary,
  },
  nome: { fontSize: '13.5px', fontWeight: 600, margin: '2px 0' },
  sub: { fontSize: '12px', color: designTokens.colorNeutralMedium },
  dias: {
    marginLeft: 'auto',
    textAlign: 'right',
    fontSize: '11px',
    whiteSpace: 'nowrap',
    color: tokensUi.status.atencao.tinta,
  },
  diasNumero: { display: 'block', fontSize: '13px', fontWeight: 700 },
  seta: { color: designTokens.colorNeutralMedium, fontSize: '18px' },
  atraso: { fontWeight: 600, color: tokensUi.status.atencao.tinta },
});

function dataBr(iso: string): string {
  const [a, m, d] = iso.slice(0, 10).split('-');
  return `${d}/${m}/${a}`;
}

function rotuloDias(dias: number): string {
  return dias === 1 ? '1 dia' : `${dias} dias`;
}

// CSV com ";" e BOM: abre direto no Excel em português com acentos corretos.
function baixarExcel(itens: ItemARegularizar[]) {
  const celula = (v: string) => `"${v.replace(/"/g, '""')}"`;
  const conteudo = [
    ['Tipo', 'Item', 'Obra', 'Prazo', 'Em aberto há (dias)'].map(celula).join(';'),
    ...itens.map((i) => [i.tipo, i.item, i.obra, dataBr(i.prazo), String(i.dias)].map(celula).join(';')),
  ].join('\r\n');
  const url = URL.createObjectURL(new Blob(['﻿' + conteudo], { type: 'text/csv;charset=utf-8' }));
  const link = document.createElement('a');
  link.href = url;
  const hoje = new Date();
  link.download = `itens-a-regularizar-${hoje.getFullYear()}-${String(hoje.getMonth() + 1).padStart(2, '0')}-${String(hoje.getDate()).padStart(2, '0')}.csv`;
  link.click();
  URL.revokeObjectURL(url);
}

export function ItensARegularizarPage() {
  const e = useEstilos();
  const navegar = useNavigate();
  const [dados, setDados] = useState<ItensARegularizar | null>(null);
  const [erro, setErro] = useState<string | null>(null);
  const [tipo, setTipo] = useState<string>(TODOS);
  const [obra, setObra] = useState<string>(TODOS);

  useEffect(() => {
    let ativo = true;
    api.itensARegularizar
      .listar()
      .then((d) => ativo && setDados(d))
      .catch(() => ativo && setErro('Não foi possível carregar os itens a regularizar.'));
    return () => {
      ativo = false;
    };
  }, []);

  const itens = useMemo(() => dados?.itens ?? [], [dados]);
  const tipos = useMemo(() => contar(itens.map((i) => i.tipo)), [itens]);
  const obras = useMemo(() => contar(itens.map((i) => i.obra)), [itens]);
  const filtrados = useMemo(
    () => itens.filter((i) => (tipo === TODOS || i.tipo === tipo) && (obra === TODOS || i.obra === obra)),
    [itens, tipo, obra],
  );
  const maisAntigo = itens.reduce((max, i) => Math.max(max, i.dias), 0);

  const colunas: Coluna<ItemARegularizar>[] = [
    { chave: 'tipo', rotulo: 'Tipo', largura: '170px', render: (i) => <strong>{i.tipo}</strong> },
    { chave: 'item', rotulo: 'Item' },
    { chave: 'obra', rotulo: 'Obra', largura: '180px' },
    { chave: 'prazo', rotulo: 'Prazo', largura: '110px', render: (i) => dataBr(i.prazo) },
    {
      chave: 'dias',
      rotulo: 'Em aberto há',
      largura: '120px',
      render: (i) => <span className={e.atraso}>{rotuloDias(i.dias)}</span>,
    },
  ];

  const subtitulo =
    dados === null
      ? undefined
      : dados.recebeAviso
        ? 'Das suas obras. É a mesma lista do aviso das 08:00 (WhatsApp e e-mail).'
        : 'Das obras que você acessa. Você não está entre os destinatários do aviso diário.';

  return (
    <div>
      <PageHeader titulo="Itens a regularizar" subtitulo={subtitulo} />

      {erro && <FeedbackInline tom="erro">{erro}</FeedbackInline>}
      {dados === null && !erro && <Carregando variante="lista" linhas={4} />}

      {dados !== null && (
        <>
          <div className={e.kpis}>
            <KpiCard rotulo="Itens" valor={itens.length} tom={itens.length ? 'atencao' : 'ok'} indice={0} />
            <KpiCard rotulo="Obras" valor={obras.length} tom="neutro" indice={1} />
            {tipos.slice(0, 3).map((t, n) => (
              <KpiCard key={t.valor} rotulo={t.valor} valor={t.quantidade} tom="neutro" indice={n + 2} />
            ))}
            <KpiCard rotulo="Dias o mais antigo" valor={maisAntigo} tom={maisAntigo ? 'atencao' : 'ok'} indice={5} />
          </div>

          {itens.length > 0 && (
            <div className={e.filtros}>
              <FiltroRapido
                aria-label="Filtrar por tipo"
                valor={tipo}
                aoMudar={setTipo}
                opcoes={[
                  { valor: TODOS, rotulo: 'Todos', contagem: itens.length },
                  ...tipos.map((t) => ({ valor: t.valor, rotulo: t.valor, contagem: t.quantidade })),
                ]}
              />
              <Select
                className={e.obra}
                aria-label="Filtrar por obra"
                value={obra}
                onChange={(_, d) => setObra(d.value)}
              >
                <option value={TODOS}>Todas as obras</option>
                {obras.map((o) => (
                  <option key={o.valor} value={o.valor}>{`${o.valor} (${o.quantidade})`}</option>
                ))}
              </Select>
              <Button icon={<ArrowDownload24Regular />} onClick={() => baixarExcel(filtrados)}>
                Baixar Excel
              </Button>
            </div>
          )}

          <div className={e.tabela}>
            <DataTable
              colunas={colunas}
              linhas={filtrados}
              chaveLinha={(i) => `${i.tipo}-${i.item}-${i.obra}-${i.prazo}`}
              aoClicarLinha={(i) => navegar(i.caminho)}
              acoesLinha={(i) => (
                <Button size="small" appearance="subtle" onClick={() => navegar(i.caminho)}>
                  Abrir ›
                </Button>
              )}
              vazio={{
                titulo: 'Tudo em dia',
                descricao: 'Nenhum item a regularizar nas suas obras.',
              }}
            />
          </div>

          <div className={e.cartoes}>
            {filtrados.length === 0 && <FeedbackInline tom="sucesso">Tudo em dia: nenhum item a regularizar.</FeedbackInline>}
            {filtrados.map((i) => (
              <button
                type="button"
                key={`${i.tipo}-${i.item}-${i.obra}-${i.prazo}`}
                className={e.cartao}
                onClick={() => navegar(i.caminho)}
              >
                <div>
                  <div className={e.tipo}>{i.tipo}</div>
                  <div className={e.nome}>{i.item}</div>
                  <div className={e.sub}>{`${i.obra} · prazo ${dataBr(i.prazo)}`}</div>
                </div>
                <div className={e.dias}>
                  <span className={e.diasNumero}>{rotuloDias(i.dias)}</span>em aberto
                </div>
                <span className={e.seta} aria-hidden>
                  ›
                </span>
              </button>
            ))}
          </div>
        </>
      )}
    </div>
  );
}

function contar(valores: string[]): { valor: string; quantidade: number }[] {
  const mapa = new Map<string, number>();
  for (const v of valores) mapa.set(v, (mapa.get(v) ?? 0) + 1);
  return [...mapa.entries()]
    .map(([valor, quantidade]) => ({ valor, quantidade }))
    .sort((a, b) => b.quantidade - a.quantidade || a.valor.localeCompare(b.valor, 'pt-BR'));
}
