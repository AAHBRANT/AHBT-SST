import { useState } from 'react';
import { Send24Regular } from '@fluentui/react-icons';
import {
  api,
  CanalEnvio,
  CanalPreferidoContato,
  papelContatoObraLabel,
  StatusEnvioDocumento,
  type EnvioDocumento,
  type EnvioOcorrenciaPainel,
} from '../../lib/api';
import { formatarWhatsApp } from '../obras/ContatosObraTab';
import { useSucessoToast } from '../../hooks/useSucessoToast';
import {
  Button,
  Checkbox,
  Dialog,
  DialogActions,
  DialogBody,
  DialogContent,
  DialogSurface,
  DialogTitle,
  FeedbackInline,
  Field,
  Spinner,
  StatusChip,
  Text,
  Textarea,
  Tooltip,
  tokensUi,
  type Tom,
} from '@ui';

// Envio MANUAL da ocorrência concluída aos contatos da obra (09/12/2026): prévia com os contatos que
// recebem ocorrências já marcados, resumo, PDF (o mesmo do botão "PDF") e histórico de envios.

const statusInfo: Record<StatusEnvioDocumento, { rotulo: string; tom: Tom }> = {
  1: { rotulo: 'Pendente', tom: 'neutro' },
  2: { rotulo: 'Enviado', tom: 'ok' },
  3: { rotulo: 'Falhou', tom: 'alerta' },
  4: { rotulo: 'WhatsApp em breve', tom: 'info' },
};

function dataHora(utc: string) {
  const d = new Date(utc.endsWith('Z') ? utc : `${utc}Z`);
  return d.toLocaleString('pt-BR', { day: '2-digit', month: '2-digit', year: 'numeric', hour: '2-digit', minute: '2-digit' });
}

function HistoricoEnvios({ envios }: { envios: EnvioDocumento[] }) {
  if (envios.length === 0)
    return (
      <Text size={200} style={{ color: 'var(--sst-color-neutral-dark)' }}>
        Esta ocorrência ainda não foi enviada.
      </Text>
    );
  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: 6, maxHeight: 220, overflowY: 'auto' }}>
      {envios.map((e) => (
        <div
          key={e.id}
          style={{
            display: 'flex',
            justifyContent: 'space-between',
            gap: tokensUi.espaco.sm,
            borderBottom: `1px solid var(--sst-border-soft)`,
            paddingBottom: 6,
          }}
        >
          <div style={{ minWidth: 0 }}>
            <Text size={200} weight="semibold" block>
              {e.destinatarioNome}
              {e.papel ? ` · ${papelContatoObraLabel[e.papel]}` : ''}
            </Text>
            <Text size={200} block style={{ color: 'var(--sst-color-neutral-dark)' }}>
              {e.canal === CanalEnvio.Email ? 'E-mail' : 'WhatsApp'} · {e.canal === CanalEnvio.WhatsApp ? formatarWhatsApp(e.destino) : e.destino} ·{' '}
              {dataHora(e.enviadoEmUtc)} por {e.enviadoPorNome}
            </Text>
            {e.erro && e.status !== StatusEnvioDocumento.Enviado && (
              <Text size={200} block style={{ color: 'var(--sst-color-neutral-dark)' }}>
                {e.erro}
              </Text>
            )}
          </div>
          <div style={{ flexShrink: 0 }}>
            <StatusChip tom={statusInfo[e.status].tom}>{statusInfo[e.status].rotulo}</StatusChip>
          </div>
        </div>
      ))}
    </div>
  );
}

export function BotaoEnviarOcorrencia({
  acidenteId,
  concluida,
  aoVerPdf,
}: {
  acidenteId: string;
  concluida: boolean;
  aoVerPdf: () => void;
}) {
  const [aberto, setAberto] = useState(false);
  const [painel, setPainel] = useState<EnvioOcorrenciaPainel | null>(null);
  const [selecionados, setSelecionados] = useState<string[]>([]);
  const [mensagem, setMensagem] = useState('');
  const [carregando, setCarregando] = useState(false);
  const [enviando, setEnviando] = useState(false);
  const [erro, setErro] = useState<string | null>(null);
  const [resultado, setResultado] = useState<EnvioDocumento[] | null>(null);
  const sucessoToast = useSucessoToast();

  async function abrir() {
    setAberto(true);
    setCarregando(true);
    setErro(null);
    setResultado(null);
    setMensagem('');
    try {
      const p = await api.enviosOcorrencia.obter(acidenteId);
      setPainel(p);
      setSelecionados(p.contatos.map((c) => c.id));
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Falha ao carregar os contatos da obra.');
    } finally {
      setCarregando(false);
    }
  }

  async function enviar() {
    setEnviando(true);
    setErro(null);
    try {
      const envios = await api.enviosOcorrencia.enviar(acidenteId, selecionados, mensagem.trim() || null);
      setResultado(envios);
      const ok = envios.filter((e) => e.status === StatusEnvioDocumento.Enviado).length;
      if (ok > 0) sucessoToast(`Ocorrência enviada (${ok} ${ok === 1 ? 'e-mail' : 'e-mails'}).`);
      setPainel(await api.enviosOcorrencia.obter(acidenteId));
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Falha ao enviar a ocorrência.');
    } finally {
      setEnviando(false);
    }
  }

  function alternar(id: string, marcado: boolean) {
    setSelecionados((s) => (marcado ? [...s, id] : s.filter((x) => x !== id)));
  }

  const botao = (
    <Button appearance="primary" icon={<Send24Regular />} onClick={abrir} disabled={!concluida}>
      Enviar ocorrência
    </Button>
  );

  return (
    <>
      {concluida ? botao : <Tooltip content="Conclua a ocorrência para enviá-la aos contatos da obra." relationship="description">{botao}</Tooltip>}
      <Dialog open={aberto} onOpenChange={(_, d) => !d.open && setAberto(false)}>
        <DialogSurface style={{ maxWidth: 680 }}>
          <DialogBody>
            <DialogTitle>Enviar ocorrência aos contatos da obra</DialogTitle>
            <DialogContent>
              {carregando || !painel ? (
                erro ? <FeedbackInline tom="erro">{erro}</FeedbackInline> : <Spinner label="Carregando…" />
              ) : (
                <div style={{ display: 'flex', flexDirection: 'column', gap: tokensUi.espaco.lg }}>
                  {erro && (
                    <FeedbackInline tom="erro" aoFechar={() => setErro(null)}>
                      {erro}
                    </FeedbackInline>
                  )}
                  {painel.motivoBloqueio && <FeedbackInline tom="aviso">{painel.motivoBloqueio}</FeedbackInline>}

                  <div
                    style={{
                      background: 'var(--sst-color-page-background)',
                      borderRadius: tokensUi.raio.md,
                      padding: tokensUi.espaco.md,
                    }}
                  >
                    <Text size={200} weight="semibold" block style={{ color: 'var(--sst-color-primary)' }}>
                      Obra {painel.obraNome}
                    </Text>
                    <Text size={300} block style={{ textAlign: 'justify', marginTop: 4 }}>
                      {painel.resumo}
                    </Text>
                    <Button appearance="subtle" size="small" onClick={aoVerPdf} style={{ marginTop: 6, paddingLeft: 0 }}>
                      Ver o PDF que será anexado
                    </Button>
                  </div>

                  <div>
                    <Text weight="semibold" block style={{ marginBottom: 6 }}>
                      Destinatários
                    </Text>
                    {painel.contatos.length === 0 ? (
                      <FeedbackInline tom="aviso">
                        Nenhum contato desta obra recebe ocorrências. Cadastre em Administração › Obras › Editar › Contatos e
                        envios.
                      </FeedbackInline>
                    ) : (
                      painel.contatos.map((c) => {
                        const canais =
                          c.canalPreferido === CanalPreferidoContato.Ambos
                            ? 'E-mail e WhatsApp (em breve)'
                            : c.canalPreferido === CanalPreferidoContato.WhatsApp
                              ? 'WhatsApp (em breve)'
                              : 'E-mail';
                        const destino =
                          c.canalPreferido === CanalPreferidoContato.WhatsApp ? formatarWhatsApp(c.whatsApp) : (c.email ?? '');
                        return (
                          <Checkbox
                            key={c.id}
                            checked={selecionados.includes(c.id)}
                            onChange={(_, d) => alternar(c.id, !!d.checked)}
                            label={
                              <span>
                                <strong>{c.nome}</strong> · {papelContatoObraLabel[c.papel]}
                                <br />
                                <span style={{ color: 'var(--sst-color-neutral-dark)', fontSize: 12 }}>
                                  {canais} · {destino}
                                </span>
                              </span>
                            }
                          />
                        );
                      })
                    )}
                  </div>

                  <Field label="Mensagem (opcional)">
                    <Textarea value={mensagem} maxLength={2000} rows={2} onChange={(_, d) => setMensagem(d.value)} />
                  </Field>

                  {resultado && (
                    <FeedbackInline tom="sucesso" aoFechar={() => setResultado(null)}>
                      Envio registrado: {resultado.filter((e) => e.status === StatusEnvioDocumento.Enviado).length} enviado(s),{' '}
                      {resultado.filter((e) => e.status === StatusEnvioDocumento.Falhou).length} com falha,{' '}
                      {resultado.filter((e) => e.status === StatusEnvioDocumento.Indisponivel).length} aguardando WhatsApp.
                    </FeedbackInline>
                  )}

                  <div>
                    <Text weight="semibold" block style={{ marginBottom: 6 }}>
                      Histórico de envios
                    </Text>
                    <HistoricoEnvios envios={painel.envios} />
                  </div>
                </div>
              )}
            </DialogContent>
            <DialogActions>
              <Button appearance="secondary" onClick={() => setAberto(false)}>
                Fechar
              </Button>
              <Button
                appearance="primary"
                icon={<Send24Regular />}
                onClick={enviar}
                disabled={enviando || !painel?.podeEnviar || selecionados.length === 0}
              >
                {enviando ? 'Enviando…' : `Enviar para ${selecionados.length}`}
              </Button>
            </DialogActions>
          </DialogBody>
        </DialogSurface>
      </Dialog>
    </>
  );
}
