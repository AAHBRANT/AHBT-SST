import { HaloVoz, OndasVoz } from '@ui';
import { formatarTempoGravacao } from './useGravacaoVoz';

// "Gravando 00:23" com o halo de voz do Comunicados (microfone com brilho e barrinhas em volta) e
// ondas no estilo Siri reagindo à fala (Microanimações v4, 09/12/2026). Usado em todo "Relatar por
// voz": Ocorrências, Suporte IA e SST IA.
export function IndicadorGravacao({ segundos, niveis }: { segundos: number; niveis: number[] }) {
  return (
    <div className="sst-gravando" role="status">
      <HaloVoz ativo niveis={niveis} tamanho={34}>
        <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" aria-hidden="true">
          <rect x="9" y="3" width="6" height="11" rx="3" />
          <path d="M5 11a7 7 0 0 0 14 0M12 18v3" />
        </svg>
      </HaloVoz>
      <span className="sst-gravando__info">
        <b>{formatarTempoGravacao(segundos)}</b>
        <span>Ouvindo…</span>
      </span>
      <OndasVoz niveis={niveis} altura={44} />
    </div>
  );
}
