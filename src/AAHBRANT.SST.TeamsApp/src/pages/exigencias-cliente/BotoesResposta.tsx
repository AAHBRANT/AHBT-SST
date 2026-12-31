import { useId } from 'react';
import '../../components/inspecoes/ItemChecklist.css';

// Mesmos botões do checklist de inspeção (aprovados em 23/12/2026): quadrados, coloridos, e os outros se apagam ao escolher.
const CERTO = 'M3 8.5l3.2 3.2L13 4.8';
const ERRADO = 'M4 4l8 8M12 4l-8 8';
const VERDE = 1;
const LARANJA = 2;
const AZUL = 3;

function Botao({ tipo, nome, cor, traco = CERTO, rotulo, marcado, travado, aoMudar }: {
  tipo: 'radio' | 'checkbox'; nome: string; cor: number; traco?: string; rotulo: string; marcado: boolean; travado?: boolean; aoMudar: () => void;
}) {
  return (
    <label className="ck-resposta" data-valor={cor} style={{ whiteSpace: 'normal', textAlign: 'center' }}>
      <input type={tipo} name={nome} checked={marcado} disabled={travado} onChange={aoMudar} />
      <span className="ck-quadrado" aria-hidden="true"><svg viewBox="0 0 16 16"><path d={traco} /></svg></span>
      {rotulo}
    </label>
  );
}

const grade = (min: number) => ({ gridArea: 'auto', gridTemplateColumns: `repeat(auto-fit, minmax(${min}px, 1fr))` });

/** Sim ou Não. `simEhBom` define a cor: na pergunta "ainda existe risco?", o Sim é o ruim. */
export function SimNao({ pergunta, valor, simEhBom = true, travado, aoMudar }: {
  pergunta: string; valor: boolean | null | undefined; simEhBom?: boolean; travado?: boolean; aoMudar: (v: boolean) => void;
}) {
  const id = useId();
  return (
    <div style={{ marginBottom: 16 }}>
      <p id={id} style={{ margin: '0 0 8px', fontWeight: 600 }}>{pergunta}</p>
      <div className="ck-respostas" role="radiogroup" aria-labelledby={id} style={{ gridArea: 'auto', gridTemplateColumns: 'repeat(2, minmax(0, 168px))' }}>
        {[true, false].map((v) => (
          <Botao key={String(v)} tipo="radio" nome={id} cor={v === simEhBom ? VERDE : LARANJA} traco={v ? CERTO : ERRADO} rotulo={v ? 'Sim' : 'Não'}
            marcado={valor === v} travado={travado} aoMudar={() => aoMudar(v)} />
        ))}
      </div>
    </div>
  );
}

export function Escolha({ titulo, opcoes, marcados, varios, travado, aoMudar }: {
  titulo: string; opcoes: { valor: number; rotulo: string }[]; marcados: number; varios?: boolean; travado?: boolean; aoMudar: (v: number) => void;
}) {
  const id = useId();
  return (
    <div style={{ marginBottom: 16 }}>
      <p id={id} style={{ margin: '0 0 8px', fontWeight: 600 }}>{titulo}</p>
      <div className="ck-respostas" role={varios ? 'group' : 'radiogroup'} aria-labelledby={id} style={grade(130)}>
        {opcoes.map((o) => {
          const marcado = varios ? (marcados & o.valor) !== 0 : marcados === o.valor;
          return <Botao key={o.valor} tipo={varios ? 'checkbox' : 'radio'} nome={id} cor={AZUL} rotulo={o.rotulo} marcado={marcado} travado={travado} aoMudar={() => aoMudar(varios ? marcados ^ o.valor : o.valor)} />;
        })}
      </div>
    </div>
  );
}
