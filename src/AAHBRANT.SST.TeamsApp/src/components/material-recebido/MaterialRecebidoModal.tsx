import { useEffect, useMemo, useState } from 'react';
import {
  makeStyles, tokens, Dialog, DialogSurface, DialogTitle, DialogBody, DialogContent, DialogActions,
} from '@fluentui/react-components';
import { Box24Regular } from '@fluentui/react-icons';
import { Button, Field, FeedbackInline, Input, Select } from '@ui';
import {
  confirmacaoMaterial, type CategoriaMaterial, type ConfirmacoesMaterial, type ItemConfirmacaoMaterial,
} from '../../lib/confirmacaoMaterial';

// Pop-up "Material recebido para confirmar" (mockup aprovado em docs/mockups/material-recebido-confirmacao-2026-12-05.html).
// Um material por vez. Confirmar cria o vínculo (permanente) e dá entrada no estoque da obra; "Decidir depois"
// fecha até a próxima entrada no sistema. A lista vem do servidor, já filtrada pelas obras de quem está logado.

// Liga o pop-up à lista "A caminho": mostra o pedido de origem e se chegou antes, no dia ou depois do previsto.
function textoPrevisto(pedido: string, previsto: string, recebido: string) {
  const dia = (d: string) => { const x = new Date(d); return Date.UTC(x.getUTCFullYear(), x.getUTCMonth(), x.getUTCDate()); };
  const diferenca = Math.round((dia(recebido) - dia(previsto)) / 86_400_000);
  const quando = diferenca === 0 ? 'chegou no dia' : diferenca < 0 ? `chegou ${-diferenca} dia(s) antes` : `chegou ${diferenca} dia(s) depois`;
  return `Pedido ${pedido} · previsto para ${new Date(previsto).toLocaleDateString('pt-BR', { timeZone: 'UTC' })}, ${quando}`;
}

const useStyles = makeStyles({
  superficie: { maxWidth: '620px', width: '100%' },
  cabecalho: { display: 'flex', alignItems: 'center', gap: '10px' },
  icone: {
    width: '32px', height: '32px', borderRadius: tokens.borderRadiusMedium, flexShrink: 0,
    backgroundColor: tokens.colorBrandBackground2, color: tokens.colorBrandForeground2,
    display: 'flex', alignItems: 'center', justifyContent: 'center',
  },
  subtitulo: { margin: 0, fontSize: tokens.fontSizeBase200, color: tokens.colorNeutralForeground3 },
  progresso: {
    display: 'flex', alignItems: 'center', gap: '10px', marginTop: '8px',
    fontSize: tokens.fontSizeBase200, color: tokens.colorNeutralForeground3, fontVariantNumeric: 'tabular-nums',
  },
  barra: { flex: 1, height: '6px', borderRadius: '3px', backgroundColor: tokens.colorNeutralBackground5, overflow: 'hidden' },
  barraCheia: { height: '100%', backgroundColor: tokens.colorPaletteGreenBackground3 },
  grupo: {
    display: 'flex', justifyContent: 'space-between', padding: '16px 0 6px',
    fontSize: tokens.fontSizeBase100, fontWeight: tokens.fontWeightSemibold, textTransform: 'uppercase',
    letterSpacing: '0.06em', color: tokens.colorNeutralForeground3,
  },
  linha: {
    display: 'grid', gridTemplateColumns: '36px 1fr auto', alignItems: 'center', gap: '12px', padding: '10px 0',
    borderTop: `1px solid ${tokens.colorNeutralStroke2}`,
  },
  avatar: {
    width: '36px', height: '36px', borderRadius: '50%', display: 'grid', placeItems: 'center',
    backgroundColor: tokens.colorBrandBackground2, color: tokens.colorBrandForeground2,
    fontWeight: tokens.fontWeightSemibold, fontSize: tokens.fontSizeBase200,
  },
  nome: { minWidth: 0 },
  nomeTexto: { display: 'block', fontWeight: tokens.fontWeightSemibold },
  detalhe: { fontSize: tokens.fontSizeBase200, color: tokens.colorNeutralForeground3 },
  quantidade: { fontWeight: tokens.fontWeightSemibold, fontVariantNumeric: 'tabular-nums' },
  grade: { display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(220px, 1fr))', gap: '12px 16px', marginTop: '12px', '> *': { minWidth: 0 } },
  selecao: { minWidth: 0, maxWidth: '100%', width: '100%' },
  conta: { marginTop: '12px', fontSize: tokens.fontSizeBase200, color: tokens.colorNeutralForeground2 },
  acoes: { justifyContent: 'space-between', flexWrap: 'wrap' },
  nota: { fontSize: tokens.fontSizeBase200, color: tokens.colorNeutralForeground3, alignSelf: 'center', maxWidth: '220px' },
  botoes: { display: 'flex', gap: '8px', flexWrap: 'wrap' },
});

interface Props {
  dados: ConfirmacoesMaterial;
  aoFechar: () => void;
}

interface ItemDaFila { obraNome: string; obraCodigo: string; item: ItemConfirmacaoMaterial }

function achatar(dados: ConfirmacoesMaterial): ItemDaFila[] {
  return dados.obras.flatMap(o => o.itens.map(item => ({ obraNome: o.obraNome, obraCodigo: o.obraCodigo, item })));
}

const iniciais = (texto: string) =>
  texto.trim().split(/\s+/).filter(p => p.length > 2).slice(0, 2).map(p => p[0]).join('').toUpperCase() || texto.slice(0, 2).toUpperCase();

const formatarQuantidade = (n: number) => new Intl.NumberFormat('pt-BR', { maximumFractionDigits: 3 }).format(n);

export function MaterialRecebidoModal({ dados, aoFechar }: Props) {
  const estilos = useStyles();
  const [fila, setFila] = useState<ItemDaFila[]>(() => achatar(dados));
  const [total] = useState(() => achatar(dados).length);
  const [categoria, setCategoria] = useState<CategoriaMaterial>('EPI');
  const [catalogoId, setCatalogoId] = useState('');
  const [fator, setFator] = useState('');
  const [tamanho, setTamanho] = useState('');
  const [ocupado, setOcupado] = useState(false);
  const [erro, setErro] = useState<string | null>(null);

  const atual = fila[0];
  const feitos = total - fila.length;

  // Cada material novo começa com a sugestão do servidor (destino e produto), sem apagar o que o técnico ainda não tocou.
  useEffect(() => {
    if (!atual) return;
    setCategoria(atual.item.sugestaoCategoria ?? 'EPI');
    setCatalogoId(atual.item.sugestaoCatalogoId ?? '');
    setFator(atual.item.unidadeComEmbalagem ? '' : '1');
    setTamanho('');
    setErro(null);
  }, [atual?.item.produtoCodigo, atual?.item.unidade, atual?.obraCodigo]); // eslint-disable-line react-hooks/exhaustive-deps

  const opcoes = useMemo(() => dados.catalogos[categoria] ?? [], [dados.catalogos, categoria]);
  const fatorNumero = Number(fator.replace(',', '.'));
  const fatorValido = Number.isFinite(fatorNumero) && fatorNumero > 0;
  const podeConfirmar = !!atual && !ocupado && catalogoId !== '' && fatorValido && (categoria !== 'UNIFORME' || tamanho.trim() !== '');

  async function executar(acao: () => Promise<unknown>) {
    setOcupado(true); setErro(null);
    try {
      await acao();
      const restante = fila.slice(1);
      if (restante.length === 0) aoFechar(); else setFila(restante);
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Não foi possível concluir. Tente de novo.');
    } finally { setOcupado(false); }
  }

  if (!atual) return null;
  const { item } = atual;
  const faixa = item.sugestaoCategoria
    ? item.maisDeUmCandidato
      ? <FeedbackInline tom="aviso">Há mais de um produto parecido com <b>“{item.sugestaoPalavra}”</b>. Escolha o certo.</FeedbackInline>
      : item.sugestaoCatalogoId
        ? <FeedbackInline tom="sucesso">Sugestão automática pela palavra <b>“{item.sugestaoPalavra}”</b>. Confira antes de confirmar.</FeedbackInline>
        : <FeedbackInline tom="aviso">Não encontrei um produto igual no catálogo. Escolha um existente ou peça ao administrador para cadastrar.</FeedbackInline>
    : <FeedbackInline tom="aviso">Não consegui identificar o tipo pelo nome. Escolha o destino e o produto.</FeedbackInline>;

  return (
    <Dialog open modalType="alert">
      <DialogSurface className={estilos.superficie}>
        <DialogBody>
          <DialogTitle>
            <div className={estilos.cabecalho}>
              <span className={estilos.icone}><Box24Regular /></span>
              <span>Chegou material para confirmar na {atual.obraNome}</span>
            </div>
          </DialogTitle>
          <DialogContent>
            <p className={estilos.subtitulo}>
              Confirme o destino antes de o material entrar no estoque da obra. Depois da primeira confirmação, as próximas compras deste produto entram sozinhas.
            </p>
            <div className={estilos.progresso}>
              <div className={estilos.barra}><div className={estilos.barraCheia} style={{ width: `${total > 0 ? (feitos / total) * 100 : 0}%` }} /></div>
              <span>{feitos} de {total} {total === 1 ? 'confirmado' : 'confirmados'}</span>
            </div>

            <div className={estilos.grupo}><span>{atual.obraNome} · {atual.obraCodigo}</span><span>{fila.length} aguardando</span></div>
            <div className={estilos.linha}>
              <span className={estilos.avatar} aria-hidden>{iniciais(item.descricao)}</span>
              <div className={estilos.nome}>
                <span className={estilos.nomeTexto}>{item.descricao}</span>
                <span className={estilos.detalhe}>
                  {item.numeroNota ? `NF ${item.numeroNota} · ` : ''}{new Date(item.recebidoEm).toLocaleDateString('pt-BR')}
                  {item.diasAguardando >= 2 ? ` · aguardando há ${item.diasAguardando} dias` : ''}
                </span>
                {item.pedidoCodigo && item.previstoPara && (
                  <span className={estilos.detalhe}>{textoPrevisto(item.pedidoCodigo, item.previstoPara, item.recebidoEm)}</span>
                )}
              </div>
              <span className={estilos.quantidade}>{formatarQuantidade(item.quantidade)} {item.unidade}</span>
            </div>

            <div style={{ marginTop: 12 }}>{faixa}</div>
            {erro && <FeedbackInline tom="erro">{erro}</FeedbackInline>}

            <div className={estilos.grade}>
              <Field label="Isto é">
                <Select aria-label="Isto é" value={categoria} disabled={ocupado}
                  onChange={(_, d) => { setCategoria(d.value as CategoriaMaterial); setCatalogoId(''); setTamanho(''); }}>
                  <option value="EPI">EPI</option><option value="EPC">EPC</option><option value="UNIFORME">Uniforme</option>
                </Select>
              </Field>
              <Field label="Produto no catálogo">
                <Select className={estilos.selecao} aria-label="Produto no catálogo" value={catalogoId} disabled={ocupado} onChange={(_, d) => setCatalogoId(d.value)}>
                  <option value="">Selecione</option>
                  {opcoes.map(o => <option key={o.id} value={o.id}>{o.nome}</option>)}
                </Select>
              </Field>
              {item.unidadeComEmbalagem && (
                <Field label={`Quantas unidades de estoque vêm em cada ${item.unidade}?`}>
                  <Input aria-label="Unidades de estoque por embalagem" inputMode="decimal" value={fator} disabled={ocupado} onChange={(_, d) => setFator(d.value)} />
                </Field>
              )}
              {categoria === 'UNIFORME' && (
                <Field label="Tamanho deste recebimento">
                  <Input aria-label="Tamanho" maxLength={20} placeholder="Ex.: M, G, 42" value={tamanho} disabled={ocupado} onChange={(_, d) => setTamanho(d.value)} />
                </Field>
              )}
            </div>
            {item.unidadeComEmbalagem && fatorValido && (
              <p className={estilos.conta}>
                {formatarQuantidade(item.quantidade)} {item.unidade} × {formatarQuantidade(fatorNumero)} = <b>{formatarQuantidade(item.quantidade * fatorNumero)}</b> unidades entram no estoque da obra.
              </p>
            )}
          </DialogContent>
          <DialogActions className={estilos.acoes}>
            <span className={estilos.nota}>Este aviso volta enquanto houver material aguardando.</span>
            <div className={estilos.botoes}>
              <Button appearance="subtle" disabled={ocupado} onClick={aoFechar}>Decidir depois</Button>
              <Button disabled={ocupado} onClick={() => void executar(() => confirmacaoMaterial.naoEhSst(item.produtoCodigo, item.unidade))}>Não é do SST</Button>
              <Button appearance="primary" disabled={!podeConfirmar}
                onClick={() => void executar(() => confirmacaoMaterial.confirmar({
                  produtoCodigo: item.produtoCodigo, unidade: item.unidade, categoria, catalogoId: catalogoId || null,
                  tamanho: categoria === 'UNIFORME' ? tamanho.trim() : '', fatorConversao: fatorNumero,
                }))}>Confirmar e dar entrada</Button>
            </div>
          </DialogActions>
        </DialogBody>
      </DialogSurface>
    </Dialog>
  );
}
