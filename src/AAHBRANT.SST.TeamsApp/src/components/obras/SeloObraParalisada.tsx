// Selo de obra paralisada (20/12): chip na lista e banner no topo do painel/dashboard. Cor de marca
// (vinho) via token — obra parada não é erro, é uma situação informada pela gestão.
import { makeStyles } from '@fluentui/react-components';
import { PauseCircle20Regular } from '@fluentui/react-icons';
import type { ReactNode } from 'react';
import type { ParalisacaoObra } from '../../lib/api';
import { hojeIso, textoSeloParalisacao } from '../../lib/paralisacaoObra';
import { designTokens, StatusChip, tokensUi } from '@ui';

const useStyles = makeStyles({
  banner: {
    display: 'flex', alignItems: 'center', gap: tokensUi.espaco.md, flexWrap: 'wrap',
    padding: `${tokensUi.espaco.md} ${tokensUi.espaco.lg}`, marginBottom: tokensUi.espaco.lg,
    borderRadius: tokensUi.raio.md, backgroundColor: designTokens.colorSurface,
    border: `1px solid ${tokensUi.bordaSuave}`, borderLeft: `4px solid ${designTokens.colorPrimary}`,
    boxShadow: designTokens.cardShadow,
  },
  icone: { color: designTokens.colorPrimary, flexShrink: 0, display: 'inline-flex' },
  texto: { flex: '1 1 240px', display: 'flex', flexDirection: 'column', gap: '2px' },
  titulo: { fontWeight: 700, color: designTokens.colorPrimary, fontSize: '14px' },
  detalhe: { fontSize: '12px', color: designTokens.colorNeutralMedium },
  acoes: { display: 'flex', gap: tokensUi.espaco.sm, flexShrink: 0 },
});

type DadosSelo = Pick<ParalisacaoObra, 'dataInicio' | 'dataRetornoPrevista' | 'motivo' | 'motivoDescricao'>;

export interface SeloObraParalisadaProps {
  paralisacao: DadosSelo;
  variante?: 'chip' | 'banner';
  hoje?: string;
  /** Linha complementar do banner (ex.: "Fora da contagem de DDS e ranking"). */
  detalhe?: ReactNode;
  acoes?: ReactNode;
}

export function SeloObraParalisada({ paralisacao, variante = 'chip', hoje = hojeIso(), detalhe, acoes }: SeloObraParalisadaProps) {
  const e = useStyles();
  const texto = textoSeloParalisacao(paralisacao, hoje);
  const agendada = paralisacao.dataInicio.slice(0, 10) > hoje;
  if (variante === 'chip') {
    return (
      <span title={texto}>
        <StatusChip tom={agendada ? 'info' : 'atencao'} pulsar={undefined}>
          {agendada ? 'Paralisação agendada' : 'Paralisada'}
        </StatusChip>
      </span>
    );
  }
  return (
    <div className={e.banner} role="status">
      <span className={e.icone} aria-hidden="true"><PauseCircle20Regular /></span>
      <div className={e.texto}>
        <span className={e.titulo}>{texto}</span>
        <span className={e.detalhe}>
          {detalhe ?? 'Enquanto estiver paralisada, a obra fica fora da contagem de DDS, do ranking e dos alertas de rotina.'}
        </span>
      </div>
      {acoes && <div className={e.acoes}>{acoes}</div>}
    </div>
  );
}
