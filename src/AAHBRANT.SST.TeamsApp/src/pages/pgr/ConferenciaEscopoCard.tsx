import { useState } from 'react';
import { Button, Card, FeedbackInline, StatusChip, Text } from '@ui';
import { EnvioPdfComIa } from '../../components/leitura-ia/EnvioPdfComIa';
import type { EstruturaGeracaoPgr, LacunaEscopo } from '../../lib/api';

const LIMITE = 20 * 1024 * 1024;

// Conferência de escopo do passo 2 (22/12/2026): o que a EAP não trouxe vira pergunta. O técnico responde cada uma; o
// servidor cria ou retira o item da estrutura ao salvar.
export function ConferenciaEscopoCard({ e, editavel, ocupado, conferir, responder }: {
  e: EstruturaGeracaoPgr; editavel: boolean; ocupado: boolean;
  conferir: (arquivo: File) => Promise<boolean>;
  responder: (ids: string[], decisao: LacunaEscopo['decisao']) => void;
}) {
  const [arquivo, setArquivo] = useState<File | null>(null);
  const [lendo, setLendo] = useState(false);
  const [erro, setErro] = useState<string | null>(null);
  const lacunas = e.lacunas ?? [];
  const pendentes = lacunas.filter((l) => l.decisao === 'Pendente');
  const respondidas = lacunas.filter((l) => l.decisao !== 'Pendente');
  const comprovadas = pendentes.filter((l) => l.trechoConfirmado);
  const fora = e.foraDoEscopo ?? [];
  const noGhe = new Set(e.ghes.flatMap((g) => g.atividades.map((a) => a.codigoEap)));
  const periodica = e.revisao?.tipo === 'Periodica';

  function escolher(f: File) {
    if (f.size > LIMITE) { setErro('O arquivo passa de 20 MB.'); return; }
    setErro(null);
    setArquivo(f);
  }

  async function enviar() {
    if (!arquivo) return;
    setLendo(true);
    try {
      if (await conferir(arquivo)) setArquivo(null);
    } finally {
      setLendo(false);
    }
  }

  return (
    <Card titulo={`Falta algo da obra?${pendentes.length ? ` · ${pendentes.length} pergunta(s) para responder` : ''}`}>
      <Text size={200} style={{ display: 'block', marginBottom: 12 }}>
        A EAP nem sempre cita apoio, equipamentos e terceiros. Envie a proposta, o contrato ou o memorial: o sistema compara com a EAP e
        mostra o que falta, com o trecho do documento.
      </Text>
      {erro && <FeedbackInline tom="erro" aoFechar={() => setErro(null)}>{erro}</FeedbackInline>}
      {editavel && !periodica && (
        <>
          <EnvioPdfComIa
            arquivo={arquivo} lendo={lendo} lido={false} aoEscolher={escolher} aoRemover={() => setArquivo(null)}
            aceitar=".xlsx,.xlsm,.docx,.pdf,.csv" rotulo="Proposta, contrato ou memorial da obra"
            dicaSemArquivo="Arraste ou clique · Excel, Word, PDF ou CSV · até 20 MB"
            detalheComArquivo="Pronto para comparar com a EAP. Clique para trocar o arquivo."
            textoLendo="Comparando o documento com a EAP… pode levar até 4 minutos"
          />
          {arquivo && !lendo && (
            <div style={{ display: 'flex', justifyContent: 'flex-end', marginTop: 8 }}>
              <Button appearance="primary" disabled={ocupado} onClick={() => void enviar()}>Comparar com a EAP</Button>
            </div>
          )}
        </>
      )}
      {(e.documentosConferidos ?? []).length > 0 && (
        <Text size={200} style={{ display: 'block', marginTop: 8 }}>Já comparado com: {e.documentosConferidos!.join(', ')}</Text>
      )}

      {pendentes.length > 0 && (
        <div style={{ marginTop: 16 }}>
          <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 8, flexWrap: 'wrap' }}>
            <Text weight="semibold">Isto vai ter na obra?</Text>
            {editavel && comprovadas.length > 1 && (
              <Button size="small" disabled={ocupado} onClick={() => responder(comprovadas.map((l) => l.id), 'Incluida')}>
                Incluir os {comprovadas.length} com trecho no documento
              </Button>
            )}
          </div>
          {pendentes.map((l) => (
            <Linha key={l.id} l={l}>
              {editavel && (
                <>
                  <Button size="small" appearance="primary" disabled={ocupado} onClick={() => responder([l.id], 'Incluida')}>Incluir</Button>
                  <Button size="small" disabled={ocupado} onClick={() => responder([l.id], 'NaoSeAplica')}>Não se aplica</Button>
                </>
              )}
            </Linha>
          ))}
        </div>
      )}

      {respondidas.length > 0 && (
        <details style={{ marginTop: 12 }}>
          <summary style={{ cursor: 'pointer' }}>Respondidas ({respondidas.length})</summary>
          {respondidas.map((l) => {
            const preso = !!l.codigoItem && noGhe.has(l.codigoItem);
            return (
              <Linha key={l.id} l={l}>
                <StatusChip tom={l.decisao === 'Incluida' ? 'ok' : 'neutro'}>{l.decisao === 'Incluida' ? 'Incluída' : 'Não se aplica'}</StatusChip>
                {editavel && (preso
                  ? <Text size={200}>Já está em um GHE</Text>
                  : <Button size="small" disabled={ocupado} onClick={() => responder([l.id], 'Pendente')}>Mudar</Button>)}
              </Linha>
            );
          })}
        </details>
      )}

      {fora.length > 0 && (
        <details style={{ marginTop: 12 }}>
          <summary style={{ cursor: 'pointer' }}>O documento diz que está fora do contrato ({fora.length})</summary>
          {fora.map((x) => (
            <div key={x.nome} style={{ padding: '8px 0', borderBottom: '1px solid var(--colorNeutralStroke2)' }}>
              <Text style={{ display: 'block' }}>{x.nome}</Text>
              <Origem documento={x.documento} trecho={x.trecho} confirmado={x.trechoConfirmado} />
            </div>
          ))}
          <Text size={200} style={{ display: 'block', marginTop: 8 }}>Confirme no contrato assinado antes de deixar de fora do PGR.</Text>
        </details>
      )}
    </Card>
  );
}

function Linha({ l, children }: { l: LacunaEscopo; children: React.ReactNode }) {
  return (
    <div style={{ display: 'flex', gap: 12, alignItems: 'center', flexWrap: 'wrap', padding: '10px 0', borderBottom: '1px solid var(--colorNeutralStroke2)' }}>
      <div style={{ flex: '1 1 320px', minWidth: 0 }}>
        <Text weight="semibold" style={{ display: 'block' }}>{l.nome}</Text>
        <Text size={200} style={{ display: 'block' }}>{l.tipo}{l.motivo ? ` · ${l.motivo}` : ''}</Text>
        <Origem documento={l.documento} trecho={l.trecho} confirmado={l.trechoConfirmado} />
      </div>
      <div style={{ display: 'flex', gap: 8, alignItems: 'center' }}>{children}</div>
    </div>
  );
}

function Origem({ documento, trecho, confirmado }: { documento?: string | null; trecho?: string | null; confirmado: boolean }) {
  if (!trecho) return null;
  return (
    <Text size={200} style={{ display: 'block', color: 'var(--colorNeutralForeground3)', overflowWrap: 'anywhere' }}>
      “{trecho}” — {documento}{!confirmado && <b> · trecho não localizado: confira no documento</b>}
    </Text>
  );
}
