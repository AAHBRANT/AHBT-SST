import { Button, Text, designTokens, tokensUi } from '@ui';
import { Sparkle20Regular, Sparkle24Filled } from '@fluentui/react-icons';
import type { ResumoCertificadosSemNumero } from '../../lib/api';
import { usePodeNaObra } from '../../lib/UsuarioLogadoContext';

// Aviso no topo de Treinamentos (mockup aprovado em 18/12/2026): quantos certificados estão sem número e quantos
// têm arquivo para a IA ler. O número vai para a Ficha de EPI (NR-06) e para o dossiê.
export function AvisoCertificadosSemNumero({
  resumo,
  aoVerLista,
  aoLerComIa,
}: {
  resumo: ResumoCertificadosSemNumero;
  aoVerLista: () => void;
  aoLerComIa: () => void;
}) {
  const pode = usePodeNaObra();
  const { semNumero, paraLerComIa } = resumo;
  return (
    <div
      role="status"
      style={{
        display: 'flex',
        flexWrap: 'wrap',
        gap: tokensUi.espaco.md,
        alignItems: 'center',
        padding: `${tokensUi.espaco.md} ${tokensUi.espaco.lg}`,
        marginBottom: tokensUi.espaco.lg,
        borderRadius: tokensUi.raio.lg,
        border: `1px solid ${designTokens.colorCardBorder}`,
        background: `linear-gradient(90deg, ${designTokens.colorSurface} 60%, ${tokensUi.status.alerta.fundo})`,
        boxShadow: designTokens.cardShadow,
      }}
    >
      <span
        aria-hidden
        style={{
          width: 40,
          height: 40,
          borderRadius: tokensUi.raio.md,
          background: designTokens.colorPrimary,
          color: designTokens.colorWhite,
          display: 'grid',
          placeItems: 'center',
          flex: 'none',
        }}
      >
        <Sparkle24Filled />
      </span>
      <div style={{ flex: '1 1 280px' }}>
        <Text weight="bold" size={400} block>
          {semNumero === 1 ? '1 certificado está sem número' : `${semNumero} certificados estão sem número`}
        </Text>
        <Text size={300} style={{ color: designTokens.colorNeutralMedium }}>
          Esse número vai para a Ficha de EPI (NR-06) e para o dossiê.
          {paraLerComIa > 0 &&
            (paraLerComIa === 1
              ? ' 1 tem arquivo anexado: a IA pode ler e sugerir o número.'
              : ` ${paraLerComIa} têm arquivo anexado: a IA pode ler e sugerir o número.`)}
        </Text>
      </div>
      <div style={{ display: 'flex', gap: tokensUi.espaco.sm, flexWrap: 'wrap' }}>
        <Button onClick={aoVerLista}>Ver lista</Button>
        {paraLerComIa > 0 && pode('treinamento:editar') && (
          <Button appearance="primary" icon={<Sparkle20Regular />} onClick={aoLerComIa}>
            Ler com IA ({paraLerComIa})
          </Button>
        )}
      </div>
    </div>
  );
}
