import { useEffect, useState } from 'react';
import { Button, Dialog, DialogActions, DialogBody, DialogContent, DialogSurface, DialogTitle, FeedbackInline, Legenda, StatusChip, Text } from '@ui';
import { api, type AcaoPlano, type EvidenciaDisponivel } from '../../lib/api';

// Selecionar a inspeção ou o DDS que prova a conclusão da ação (08/12/2026, mockup
// docs/mockups/relatorio-registro-ocorrencia-2026-12-08.html). Lista os documentos da obra da ocorrência;
// só os finalizados e assinados podem ser vinculados — os demais aparecem bloqueados, com o motivo.
export function SeletorEvidenciaAcao({
  acao,
  tipo,
  aoFechar,
  aoVincular,
}: {
  acao: AcaoPlano | null;
  tipo: 'Inspecao' | 'Dds';
  aoFechar: () => void;
  aoVincular: () => Promise<void> | void;
}) {
  const [opcoes, setOpcoes] = useState<EvidenciaDisponivel[] | null>(null);
  const [selecionada, setSelecionada] = useState<string | null>(null);
  const [erro, setErro] = useState<string | null>(null);
  const [salvando, setSalvando] = useState(false);
  const rotulo = tipo === 'Dds' ? 'DDS' : 'inspeção';

  useEffect(() => {
    if (!acao) return;
    setOpcoes(null);
    setErro(null);
    setSelecionada(tipo === 'Dds' ? acao.evidenciaDdsId ?? null : acao.evidenciaInspecaoId ?? null);
    api.acidentes
      .evidenciasDisponiveis(acao.id, tipo)
      .then(setOpcoes)
      .catch((e) => setErro(e instanceof Error ? e.message : 'Falha ao carregar a lista.'));
  }, [acao, tipo]);

  async function vincular() {
    if (!acao || !selecionada) return;
    try {
      setSalvando(true);
      setErro(null);
      await api.acidentes.vincularEvidencia(acao.id, tipo === 'Dds' ? { ddsId: selecionada } : { inspecaoId: selecionada });
      await aoVincular();
    } catch (e) {
      setErro(e instanceof Error ? e.message : `Falha ao vincular a ${rotulo}.`);
    } finally {
      setSalvando(false);
    }
  }

  return (
    <Dialog open={!!acao} onOpenChange={(_, d) => { if (!d.open) aoFechar(); }}>
      <DialogSurface style={{ maxWidth: 720 }}>
        <DialogBody>
          <DialogTitle>{tipo === 'Dds' ? 'Selecionar DDS' : 'Selecionar inspeção'}</DialogTitle>
          <DialogContent>
            <div style={{ display: 'grid', gap: 10 }}>
              <Text>"{acao?.descricao}"</Text>
              <Legenda>
                Só {tipo === 'Dds' ? 'DDS encerrado e assinado' : 'inspeção finalizada e assinada'} desta obra pode ser vinculado. Ao vincular, a ação fica
                concluída e o documento sai anexado no PDF da ocorrência.
              </Legenda>
              {erro && <FeedbackInline tom="erro">{erro}</FeedbackInline>}
              {!opcoes && !erro && <Legenda>Carregando...</Legenda>}
              {opcoes && opcoes.length === 0 && <Legenda>Nenhum {rotulo} registrado nesta obra.</Legenda>}
              <div style={{ display: 'grid', gap: 6, maxHeight: 380, overflowY: 'auto' }}>
                {opcoes?.map((o) => {
                  const ativa = selecionada === o.id;
                  return (
                    <button
                      key={o.id}
                      type="button"
                      disabled={!o.selecionavel}
                      onClick={() => setSelecionada(o.id)}
                      style={{
                        display: 'flex',
                        justifyContent: 'space-between',
                        alignItems: 'center',
                        gap: 10,
                        textAlign: 'left',
                        padding: '10px 12px',
                        borderRadius: 8,
                        cursor: o.selecionavel ? 'pointer' : 'not-allowed',
                        opacity: o.selecionavel ? 1 : 0.6,
                        background: ativa ? 'var(--colorBrandBackground2)' : 'var(--colorNeutralBackground1)',
                        border: ativa ? '2px solid var(--colorBrandStroke1)' : '1px solid var(--colorNeutralStroke2)',
                        font: 'inherit',
                      }}
                    >
                      <span>{o.resumo}</span>
                      <StatusChip tom={o.selecionavel ? 'ok' : 'atencao'}>{o.selecionavel ? 'Finalizado e assinado' : o.motivo ?? 'Não pode vincular'}</StatusChip>
                    </button>
                  );
                })}
              </div>
            </div>
          </DialogContent>
          <DialogActions>
            <Button appearance="secondary" onClick={aoFechar} disabled={salvando}>
              Cancelar
            </Button>
            <Button appearance="primary" onClick={() => void vincular()} disabled={salvando || !selecionada}>
              Vincular e concluir
            </Button>
          </DialogActions>
        </DialogBody>
      </DialogSurface>
    </Dialog>
  );
}
