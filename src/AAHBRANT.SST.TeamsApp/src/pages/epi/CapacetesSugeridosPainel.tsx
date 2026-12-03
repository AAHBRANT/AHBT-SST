import { useCallback, useEffect, useState } from 'react';
import { makeStyles } from '@fluentui/react-components';
import { Checkmark20Regular, Dismiss20Regular } from '@fluentui/react-icons';
import { Button, Card, FeedbackInline, Text, designTokens, tokensUi } from '@ui';
import { api, type CapaceteSugerido } from '../../lib/api';
import { IconeCapacete } from '../../components/CorCapacete';
import { corCapaceteNome } from '../../lib/corCapacete';

// Capacetes sugeridos pela cor de cada função (pedido do usuário, 03/12/2026). O técnico ou o engenheiro de segurança
// aprova ou recusa: aprovar liga o "Capacete <cor>" do catálogo da obra à função na matriz de EPI; recusar tira da lista.
const useStyles = makeStyles({
  cabeca: { display: 'flex', alignItems: 'center', justifyContent: 'space-between', flexWrap: 'wrap', gap: tokensUi.espaco.md },
  lista: { display: 'grid', gridTemplateColumns: 'repeat(auto-fill, minmax(340px, 1fr))', gap: tokensUi.espaco.md, marginTop: tokensUi.espaco.md },
  cartao: {
    display: 'flex',
    alignItems: 'center',
    flexWrap: 'wrap',
    gap: tokensUi.espaco.md,
    padding: tokensUi.espaco.md,
    borderRadius: tokensUi.raio.md,
    border: `1px solid ${designTokens.colorCardBorder}`,
    backgroundColor: designTokens.colorSurface,
  },
  foto: { width: '64px', display: 'grid', placeItems: 'center', flexShrink: 0 },
  texto: { flexGrow: 1, flexBasis: '140px', minWidth: 0, display: 'flex', flexDirection: 'column', gap: '2px' },
  acoes: { display: 'flex', gap: tokensUi.espaco.sm, flexShrink: 0, marginLeft: 'auto' },
  recusados: { marginTop: tokensUi.espaco.md },
});

export function CapacetesSugeridosPainel({ obraId, aoAprovar }: { obraId: string; aoAprovar?: () => void }) {
  const estilos = useStyles();
  const [itens, setItens] = useState<CapaceteSugerido[]>([]);
  const [erro, setErro] = useState<string | null>(null);
  const [ocupado, setOcupado] = useState(false);
  const [verRecusados, setVerRecusados] = useState(false);

  const carregar = useCallback(async () => {
    try {
      setErro(null);
      setItens(await api.funcoes.listarCapacetesSugeridos(obraId));
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Falha ao carregar os capacetes sugeridos.');
    }
  }, [obraId]);

  useEffect(() => {
    carregar();
  }, [carregar]);

  async function decidir(item: CapaceteSugerido, aprovar: boolean) {
    try {
      setOcupado(true);
      setErro(null);
      if (aprovar) await api.funcoes.aprovarCapaceteSugerido(item.funcaoId, obraId, item.catalogoEpiId);
      else await api.funcoes.recusarCapaceteSugerido(item.funcaoId, obraId, item.catalogoEpiId);
      await carregar();
      if (aprovar) aoAprovar?.();
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Não foi possível registrar a decisão.');
    } finally {
      setOcupado(false);
    }
  }

  async function aprovarTodos() {
    try {
      setOcupado(true);
      setErro(null);
      for (const item of pendentes) await api.funcoes.aprovarCapaceteSugerido(item.funcaoId, obraId, item.catalogoEpiId);
      await carregar();
      aoAprovar?.();
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Não foi possível aprovar todos.');
      await carregar();
    } finally {
      setOcupado(false);
    }
  }

  const pendentes = itens.filter((i) => i.status === 'pendente');
  const recusados = itens.filter((i) => i.status === 'recusado');
  if (!erro && itens.length === 0) return null;

  const cartao = (item: CapaceteSugerido, rotuloAprovar: string) => (
    <div key={`${item.funcaoId}-${item.catalogoEpiId}`} className={estilos.cartao}>
      <div className={estilos.foto}>
        <IconeCapacete cor={item.cor} largura={60} />
      </div>
      <div className={estilos.texto}>
        <Text weight="semibold">{item.funcaoNome}</Text>
        <Text size={200}>{item.epiNome || `Capacete ${corCapaceteNome[item.cor]}`}</Text>
      </div>
      <div className={estilos.acoes}>
        <Button size="small" appearance="primary" icon={<Checkmark20Regular />} disabled={ocupado} onClick={() => decidir(item, true)}>
          {rotuloAprovar}
        </Button>
        {item.status === 'pendente' && (
          <Button size="small" icon={<Dismiss20Regular />} disabled={ocupado} onClick={() => decidir(item, false)} aria-label={`Recusar capacete para ${item.funcaoNome}`}>
            Recusar
          </Button>
        )}
      </div>
    </div>
  );

  return (
    <Card densidade="compacta">
      <div className={estilos.cabeca}>
        <div>
          <Text weight="semibold" size={400}>
            Capacetes sugeridos pelo padrão de cores
          </Text>
          <br />
          <Text size={200}>
            Cada função aponta para o capacete da sua cor no catálogo desta obra. O técnico ou engenheiro de segurança aprova ou recusa.
          </Text>
        </div>
        {pendentes.length > 1 && (
          <Button appearance="primary" disabled={ocupado} onClick={aprovarTodos}>
            Aprovar os {pendentes.length} sugeridos
          </Button>
        )}
      </div>
      {erro && (
        <FeedbackInline tom="erro" aoFechar={() => setErro(null)}>
          {erro}
        </FeedbackInline>
      )}
      {pendentes.length > 0 && <div className={estilos.lista}>{pendentes.map((i) => cartao(i, 'Aprovar'))}</div>}
      {recusados.length > 0 && (
        <div className={estilos.recusados}>
          <Button appearance="subtle" size="small" onClick={() => setVerRecusados((v) => !v)}>
            {verRecusados ? 'Ocultar' : 'Ver'} {recusados.length} recusado{recusados.length > 1 ? 's' : ''}
          </Button>
          {verRecusados && <div className={estilos.lista}>{recusados.map((i) => cartao(i, 'Aprovar mesmo assim'))}</div>}
        </div>
      )}
    </Card>
  );
}
