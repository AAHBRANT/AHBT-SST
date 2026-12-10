import { useEffect, useState } from 'react';
import { Edit24Regular, History24Regular } from '@fluentui/react-icons';
import {
  BotaoAcao,
  Button,
  Dialog,
  DialogActions,
  DialogBody,
  DialogContent,
  DialogSurface,
  DialogTitle,
  FeedbackInline,
  Field,
  Input,
  Legenda,
  Textarea,
} from '@ui';
import { api, type RevisaoRegistroAcidente } from '../../lib/api';
import { useSouAdministrador } from '../../lib/UsuarioLogadoContext';

// "Revisar registro" (mockup aprovado em 09/12/2026, docs/mockups/ocorrencia-revisar-registro-2026-12-09.html).
// Regra do usuário: corrigir a redação só ANTES da assinatura; depois de assinado, nunca. Data, hora, local
// e envolvidos não aparecem aqui. Cada revisão guarda o texto anterior e o motivo na trilha de auditoria.

const rotuloAcao: Record<string, string> = {
  'Acidente.Revisado': 'Revisão do registro',
  'Assinatura.Registrada': 'Assinatura',
  'Documento.Finalizado': 'Documento finalizado',
  'Documento.Cancelado': 'Assinatura cancelada',
  'Acidente.DocumentoAnexado': 'Documento anexado',
  'Acidente.DocumentoRemovido': 'Documento removido',
};

function dataHora(iso: string) {
  return new Date(iso).toLocaleString('pt-BR', { day: '2-digit', month: '2-digit', year: 'numeric', hour: '2-digit', minute: '2-digit' });
}

export function useHistoricoRegistro(acidenteId: string) {
  const [historico, setHistorico] = useState<RevisaoRegistroAcidente[]>([]);
  const recarregar = async () => { if (!acidenteId) return; await api.acidentes.historicoRegistro(acidenteId).then(setHistorico).catch(() => setHistorico([])); };
  useEffect(() => { void recarregar(); }, [acidenteId]); // eslint-disable-line react-hooks/exhaustive-deps
  return { historico, recarregar };
}

export function AvisoRevisaoRegistro({ historico, aoVerHistorico }: { historico: RevisaoRegistroAcidente[]; aoVerHistorico: () => void }) {
  const revisoes = historico.filter(h => h.acao === 'Acidente.Revisado');
  const ultima = revisoes.at(-1);
  if (!ultima) return null;
  return (
    <FeedbackInline tom="info">
      Registro revisado {revisoes.length > 1 ? `${revisoes.length} vezes; a última ` : ''}em {dataHora(ultima.quando)}
      {ultima.usuario ? ` por ${ultima.usuario}` : ''}. Motivo: “{ultima.motivo}”.{' '}
      <Button appearance="transparent" size="small" onClick={aoVerHistorico}>Ver histórico</Button>
    </FeedbackInline>
  );
}

interface Props {
  acidenteId: string;
  descricao: string;
  conclusao: string | null | undefined;
  assinada: boolean;
  historico: RevisaoRegistroAcidente[];
  historicoAberto: boolean;
  aoAbrirHistorico: (aberto: boolean) => void;
  aoSalvar: () => Promise<void>;
}

export function RevisarRegistroOcorrencia({ acidenteId, descricao, conclusao, assinada, historico, historicoAberto, aoAbrirHistorico, aoSalvar }: Props) {
  const souAdministrador = useSouAdministrador();
  const [aberto, setAberto] = useState(false);
  const [texto, setTexto] = useState('');
  const [textoConclusao, setTextoConclusao] = useState('');
  const [motivo, setMotivo] = useState('');
  const [salvando, setSalvando] = useState(false);
  const [erro, setErro] = useState<string | null>(null);

  function abrir() {
    setTexto(descricao);
    setTextoConclusao(conclusao ?? '');
    setMotivo('');
    setErro(null);
    setAberto(true);
  }

  const descricaoMudou = texto.trim() !== descricao.trim();
  const conclusaoMudou = textoConclusao.trim() !== (conclusao ?? '').trim();
  const pendencia = !descricaoMudou && !conclusaoMudou ? 'Altere a descrição ou a conclusão.'
    : !texto.trim() ? 'A descrição não pode ficar vazia.'
    : motivo.trim().length < 10 ? 'Informe o motivo da revisão (mínimo de 10 caracteres).' : null;

  async function salvar() {
    if (pendencia) return setErro(pendencia);
    try {
      setSalvando(true);
      setErro(null);
      await api.acidentes.revisarRegistro(acidenteId, { descricao: texto.trim(), conclusaoInvestigacao: textoConclusao.trim() || null, motivo: motivo.trim() });
      setAberto(false);
      await aoSalvar();
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Não foi possível salvar a revisão.');
    } finally {
      setSalvando(false);
    }
  }

  const borda = (mudou: boolean) => (mudou ? { outline: '2px solid #f59e0b', borderRadius: 4 } : undefined);

  return (
    <>
      {historico.length > 0 && (
        <BotaoAcao tom="ver" icon={<History24Regular />} onClick={() => aoAbrirHistorico(true)} aria-label="Ver o histórico do registro">
          Histórico
        </BotaoAcao>
      )}
      {souAdministrador && !assinada && (
        <BotaoAcao tom="atencao" icon={<Edit24Regular />} onClick={abrir} aria-label="Revisar o registro da ocorrência"
          title="Corrigir a redação antes da assinatura. Depois de assinado, não é mais possível.">
          Revisar registro
        </BotaoAcao>
      )}

      <Dialog open={aberto} onOpenChange={(_, d) => { if (!d.open && !salvando) setAberto(false); }}>
        <DialogSurface style={{ maxWidth: 900 }}>
          <DialogBody>
            <DialogTitle>Revisar registro da ocorrência</DialogTitle>
            <DialogContent style={{ display: 'flex', flexDirection: 'column', gap: 14 }}>
              <FeedbackInline tom="aviso">
                Use para corrigir a redação ou acrescentar contexto, antes da assinatura. Data, hora, local e envolvidos não mudam aqui.
                O texto anterior fica guardado no histórico. Informação nova depois da assinatura entra como anexo.
              </FeedbackInline>
              <Field label="Descrição da ocorrência" required hint={descricaoMudou ? 'Alterado · até 2.000 caracteres' : 'Até 2.000 caracteres'}>
                <Textarea value={texto} maxLength={2000} rows={10} resize="vertical" style={borda(descricaoMudou)} onChange={(_, d) => setTexto(d.value)} />
              </Field>
              <Field label="Conclusão da investigação" hint={conclusaoMudou ? 'Alterado' : undefined}>
                <Textarea value={textoConclusao} maxLength={4000} rows={7} resize="vertical" style={borda(conclusaoMudou)} onChange={(_, d) => setTextoConclusao(d.value)} />
              </Field>
              <Field label="Motivo da revisão" required hint="Aparece no histórico do registro.">
                <Input value={motivo} maxLength={500} placeholder="Ex.: Consolidação documental solicitada pela QSMS" onChange={(_, d) => setMotivo(d.value)} />
              </Field>
              {erro && <FeedbackInline tom="erro">{erro}</FeedbackInline>}
            </DialogContent>
            <DialogActions>
              <Button onClick={() => setAberto(false)} disabled={salvando}>Cancelar</Button>
              <Button appearance="primary" onClick={() => void salvar()} disabled={salvando}>{salvando ? 'Salvando…' : 'Salvar revisão'}</Button>
            </DialogActions>
          </DialogBody>
        </DialogSurface>
      </Dialog>

      <Dialog open={historicoAberto} onOpenChange={(_, d) => { if (!d.open) aoAbrirHistorico(false); }}>
        <DialogSurface style={{ maxWidth: 960 }}>
          <DialogBody>
            <DialogTitle>Histórico do registro</DialogTitle>
            <DialogContent style={{ display: 'flex', flexDirection: 'column', gap: 12 }}>
              {historico.length === 0 && <Legenda>Sem eventos registrados.</Legenda>}
              {historico.map((h, i) => (
                <div key={i} style={{ borderBottom: '1px solid var(--colorNeutralStroke2)', paddingBottom: 10 }}>
                  <div><b>{dataHora(h.quando)}</b> · {rotuloAcao[h.acao] ?? h.acao} · {h.usuario ?? '—'}</div>
                  {h.arquivo && <Legenda>Arquivo: {h.arquivo}</Legenda>}
                  {h.motivo && <Legenda>Motivo: {h.motivo}</Legenda>}
                  {h.acao === 'Acidente.Revisado' && (
                    <>
                      {h.descricaoAntes !== h.descricaoDepois && <Comparacao titulo="Descrição" antes={h.descricaoAntes} depois={h.descricaoDepois} />}
                      {h.conclusaoAntes !== h.conclusaoDepois && <Comparacao titulo="Conclusão" antes={h.conclusaoAntes} depois={h.conclusaoDepois} />}
                    </>
                  )}
                </div>
              ))}
            </DialogContent>
            <DialogActions>
              <Button onClick={() => aoAbrirHistorico(false)}>Fechar</Button>
            </DialogActions>
          </DialogBody>
        </DialogSurface>
      </Dialog>
    </>
  );
}

function Comparacao({ titulo, antes, depois }: { titulo: string; antes?: string | null; depois?: string | null }) {
  const caixa = { whiteSpace: 'pre-wrap' as const, fontSize: 12, padding: 8, borderRadius: 6, border: '1px solid var(--colorNeutralStroke2)', maxHeight: 240, overflow: 'auto' };
  return (
    <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr', gap: 10, marginTop: 8 }}>
      <div><Legenda>{titulo} – antes</Legenda><div style={{ ...caixa, background: 'rgba(220,38,38,.08)' }}>{antes || '—'}</div></div>
      <div><Legenda>{titulo} – depois</Legenda><div style={{ ...caixa, background: 'rgba(31,157,85,.10)' }}>{depois || '—'}</div></div>
    </div>
  );
}
