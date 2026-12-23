import { useId, useState, type ReactNode } from 'react';
import { StatusChip, Textarea } from '@ui';
import { StatusItemChecklist, statusItemChecklistLabel } from '../../lib/api';
import './ItemChecklist.css';

const TRACO: Record<number, string> = {
  [StatusItemChecklist.Conforme]: 'M3 8.5l3.2 3.2L13 4.5',
  [StatusItemChecklist.NaoConforme]: 'M4 4l8 8M12 4l-8 8',
  [StatusItemChecklist.NaoAplicavel]: 'M3.5 8h9',
};

export interface ItemChecklistProps {
  id: string;
  ordem: number;
  descricao: string;
  status: number | null;
  aoResponder: (valor: number) => void;
  somenteLeitura: boolean;
  fotos: ReactNode;
  /** Sem `observacao`, o item não tem o campo (Alojamento). */
  observacao?: string;
  aoObservar?: (texto: string) => void;
  envioPendente?: boolean;
}

// Item do checklist (Temas, Veículos e Alojamento): resposta em três botões com marcação quadrada, fotos maiores que os
// botões e observação que abre ao tocar, ou sozinha em "Não conforme" (aprovado pelo usuário em 23/12/2026).
export function ItemChecklist({ id, ordem, descricao, status, aoResponder, somenteLeitura, fotos, observacao, aoObservar, envioPendente }: ItemChecklistProps) {
  const base = useId();
  const [abriuObs, setAbriuObs] = useState(false);
  const naoConforme = status === StatusItemChecklist.NaoConforme;
  const temObs = observacao !== undefined && !!aoObservar;
  const mostraObs = temObs && (!!observacao || abriuObs || (naoConforme && !somenteLeitura));

  return (
    <section id={`item-${id}`} className="ck-item" data-status={status ?? undefined} aria-labelledby={`${base}-texto`}>
      {envioPendente && <div className="ck-aviso"><StatusChip tom="atencao">Item salvo no tablet — envio pendente</StatusChip></div>}
      <div className="ck-numero" aria-hidden="true">{ordem}</div>
      <p className="ck-texto" id={`${base}-texto`}>{descricao}</p>
      <div className="ck-respostas" role="radiogroup" aria-labelledby={`${base}-texto`}>
        {Object.values(StatusItemChecklist).map((valor) => (
          <label key={valor} className="ck-resposta" data-valor={valor}>
            <input type="radio" name={`${base}-status`} checked={status === valor} disabled={somenteLeitura} onChange={() => aoResponder(valor)} />
            <span className="ck-quadrado" aria-hidden="true"><svg viewBox="0 0 16 16"><path d={TRACO[valor]} /></svg></span>
            {statusItemChecklistLabel[valor]}
          </label>
        ))}
      </div>
      <div className="ck-fotos">{fotos}</div>
      {mostraObs && (
        <div className="ck-obs">
          <label htmlFor={`${base}-obs`}>{naoConforme ? 'O que está errado?' : 'Observação'}</label>
          <Textarea id={`${base}-obs`} value={observacao} onChange={(_, d) => aoObservar(d.value)} disabled={somenteLeitura} rows={2} style={{ width: '100%' }} />
        </div>
      )}
      {temObs && !mostraObs && !somenteLeitura && (
        <div className="ck-obs"><button type="button" className="ck-obs-abrir" onClick={() => setAbriuObs(true)}>Adicionar observação</button></div>
      )}
    </section>
  );
}
