import { useCallback, useState } from 'react';
import { History24Regular } from '@fluentui/react-icons';
import { api, type DestinatarioTrilha, type SituacaoTrilha, type TrilhaAssinatura } from '../../lib/api';
import {
  BotaoAcao,
  Button,
  Carregando,
  Dialog,
  DialogActions,
  DialogBody,
  DialogContent,
  DialogSurface,
  DialogTitle,
  FeedbackInline,
  StatusChip,
  Text,
  tokensUi,
  type Tom,
} from '@ui';

// Trilha de assinatura (09/12/2026, modelo docs/mockups/trilha-assinatura-whatsapp-2026-12-09.html): mostra, para
// cada aviso de assinatura enviado no WhatsApp, Enviado → Entregue → Lido → Abriu o link → Assinou.

const VERDE = '#1b7f3b';
const AZUL = '#1f6fd1';
const VERMELHO = '#c62828';
const APAGADO = '#cfcac4';

const situacao: Record<SituacaoTrilha, { texto: string; tom: Tom }> = {
  assinado: { texto: 'Assinado', tom: 'ok' },
  documento_assinado: { texto: 'Documento já assinado', tom: 'ok' },
  falhou: { texto: 'Não chegou', tom: 'alerta' },
  abriu: { texto: 'Abriu, não assinou', tom: 'atencao' },
  lido: { texto: 'Leu, não abriu', tom: 'atencao' },
  entregue: { texto: 'Entregue, não abriu', tom: 'atencao' },
  enviado: { texto: 'Enviado', tom: 'info' },
};

function dataHora(iso: string | null): string {
  if (!iso) return '—';
  const d = new Date(iso.endsWith('Z') ? iso : `${iso}Z`);
  return d.toLocaleString('pt-BR', { day: '2-digit', month: '2-digit', hour: '2-digit', minute: '2-digit' });
}

function haQuanto(iso: string): string {
  const ms = Date.now() - new Date(iso.endsWith('Z') ? iso : `${iso}Z`).getTime();
  const h = Math.floor(ms / 3_600_000);
  if (h < 1) return 'há menos de 1 h';
  if (h < 24) return `há ${h} h`;
  const d = Math.floor(h / 24);
  return d === 1 ? 'há 1 dia' : `há ${d} dias`;
}

function Passo({ rotulo, em, cor, simbolo }: { rotulo: string; em: string | null; cor: string; simbolo: string }) {
  return (
    <div style={{ display: 'flex', flexDirection: 'column', alignItems: 'center', width: 84, textAlign: 'center' }}>
      <div
        style={{
          width: 26,
          height: 26,
          borderRadius: '50%',
          background: cor,
          color: '#fff',
          display: 'flex',
          alignItems: 'center',
          justifyContent: 'center',
          fontSize: 12,
          fontWeight: 700,
        }}
      >
        {simbolo}
      </div>
      <Text size={100} style={{ marginTop: 4, lineHeight: 1.25, color: 'var(--sst-color-neutral-dark)' }}>
        <b style={{ display: 'block', color: 'var(--sst-color-text, inherit)' }}>{rotulo}</b>
        {dataHora(em)}
      </Text>
    </div>
  );
}

function Liga({ feita }: { feita: boolean }) {
  return <div style={{ flex: 1, minWidth: 8, height: 2, marginBottom: 30, background: feita ? VERDE : '#e0dbd5' }} />;
}

function Trilha({ d }: { d: DestinatarioTrilha }) {
  const e = d.etapas;
  const falhou = !!e.falhouEm;
  return (
    <div style={{ display: 'flex', alignItems: 'center' }}>
      <Passo rotulo="Enviado" em={e.enviadoEm} cor={VERDE} simbolo="✓" />
      <Liga feita={!!e.entregueEm || falhou} />
      {falhou ? (
        <Passo rotulo="Falhou" em={e.falhouEm} cor={VERMELHO} simbolo="!" />
      ) : (
        <Passo rotulo={e.entregueEm ? 'Entregue' : 'Não entregue'} em={e.entregueEm} cor={e.entregueEm ? VERDE : APAGADO} simbolo="✓✓" />
      )}
      <Liga feita={!!e.lidoEm} />
      <Passo rotulo={e.lidoEm ? 'Lido' : 'Não lido'} em={e.lidoEm} cor={e.lidoEm ? AZUL : APAGADO} simbolo="✓✓" />
      <Liga feita={!!e.abriuLinkEm} />
      <Passo rotulo="Abriu o link" em={e.abriuLinkEm} cor={e.abriuLinkEm ? VERDE : APAGADO} simbolo="↗" />
      <Liga feita={!!e.assinouEm} />
      <Passo rotulo="Assinou" em={e.assinouEm} cor={e.assinouEm ? VERDE : APAGADO} simbolo="✍" />
    </div>
  );
}

function Kpi({ valor, rotulo, destaque }: { valor: number; rotulo: string; destaque?: boolean }) {
  return (
    <div
      style={{
        border: `1px solid ${destaque ? 'var(--sst-color-primary)' : 'var(--sst-color-card-border)'}`,
        background: destaque ? 'var(--sst-color-primary)' : 'transparent',
        color: destaque ? '#fff' : undefined,
        borderRadius: tokensUi.raio.md,
        padding: '10px 12px',
      }}
    >
      <Text size={600} weight="semibold" block>
        {valor}
      </Text>
      <Text size={100} style={{ textTransform: 'uppercase', letterSpacing: '.04em', opacity: 0.8 }}>
        {rotulo}
      </Text>
    </div>
  );
}

export function TrilhaAssinaturaBotao({ entidadeTipo, entidadeId }: { entidadeTipo: string; entidadeId: string }) {
  const [aberto, setAberto] = useState(false);
  const [trilha, setTrilha] = useState<TrilhaAssinatura | null>(null);
  const [erro, setErro] = useState<string | null>(null);
  const [aviso, setAviso] = useState<string | null>(null);
  const [reenviando, setReenviando] = useState<string | null>(null);

  const carregar = useCallback(async () => {
    setErro(null);
    try {
      setTrilha(await api.trilhaAssinatura.obter(entidadeTipo, entidadeId));
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Falha ao carregar a trilha de assinatura.');
    }
  }, [entidadeTipo, entidadeId]);

  function abrir() {
    setAberto(true);
    setTrilha(null);
    setAviso(null);
    void carregar();
  }

  async function reenviar(d: DestinatarioTrilha) {
    setReenviando(d.rastreioId);
    setErro(null);
    try {
      await api.trilhaAssinatura.reenviar(d.rastreioId);
      setAviso(`Aviso reenviado para ${d.nome}.`);
      await carregar();
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Falha ao reenviar o aviso.');
    } finally {
      setReenviando(null);
    }
  }

  const ds = trilha?.destinatarios ?? [];
  const assinaram = ds.filter((d) => d.etapas.assinouEm).length;

  return (
    <>
      <BotaoAcao tom="ver" icon={<History24Regular />} onClick={abrir} aria-label="Ver a trilha de assinatura">
        Trilha de assinatura
      </BotaoAcao>
      <Dialog open={aberto} onOpenChange={(_, d) => setAberto(d.open)}>
        <DialogSurface style={{ maxWidth: 1000, width: '96vw' }}>
          <DialogBody>
            <DialogTitle>Trilha de assinatura</DialogTitle>
            <DialogContent>
              <div style={{ display: 'flex', flexDirection: 'column', gap: tokensUi.espaco.md }}>
                {erro && (
                  <FeedbackInline tom="erro" aoFechar={() => setErro(null)}>
                    {erro}
                  </FeedbackInline>
                )}
                {aviso && (
                  <FeedbackInline tom="sucesso" aoFechar={() => setAviso(null)}>
                    {aviso}
                  </FeedbackInline>
                )}
                {!trilha && !erro && <Carregando variante="card" linhas={3} />}
                {trilha && (
                  <>
                    <div style={{ display: 'flex', justifyContent: 'space-between', gap: 12, flexWrap: 'wrap' }}>
                      <Text size={300} style={{ color: 'var(--sst-color-neutral-dark)' }}>
                        {trilha.documento ?? 'Documento'}
                        {trilha.documentoAssinado && trilha.documentoFinalizadoEm
                          ? ` · assinado em ${dataHora(trilha.documentoFinalizadoEm)}`
                          : ''}
                      </Text>
                      <StatusChip tom={trilha.documentoAssinado ? 'ok' : 'atencao'}>
                        {trilha.documentoAssinado ? 'Documento assinado' : 'Aguardando assinatura'}
                      </StatusChip>
                    </div>

                    {ds.length === 0 ? (
                      <Text size={300}>
                        Nenhum aviso de assinatura foi enviado por WhatsApp para este documento. O aviso vai para o Técnico
                        e o Engenheiro de segurança cadastrados nos Contatos da obra, com WhatsApp e autorização.
                      </Text>
                    ) : (
                      <>
                        <div style={{ display: 'grid', gridTemplateColumns: 'repeat(5, 1fr)', gap: 10 }}>
                          <Kpi valor={ds.length} rotulo="Enviados" />
                          <Kpi valor={ds.filter((d) => d.etapas.entregueEm).length} rotulo="Entregues" />
                          <Kpi valor={ds.filter((d) => d.etapas.lidoEm).length} rotulo="Leram" />
                          <Kpi valor={ds.filter((d) => d.etapas.falhouEm).length} rotulo="Falharam" />
                          <Kpi valor={assinaram} rotulo="Assinaram" destaque />
                        </div>
                        <div style={{ overflowX: 'auto' }}>
                          <table style={{ width: '100%', borderCollapse: 'collapse', fontSize: 13 }}>
                            <thead>
                              <tr>
                                {['Quem recebeu', 'Trilha', 'Situação'].map((h) => (
                                  <th
                                    key={h}
                                    style={{
                                      textAlign: 'left',
                                      fontSize: 11,
                                      textTransform: 'uppercase',
                                      letterSpacing: '.05em',
                                      color: 'var(--sst-color-neutral-dark)',
                                      padding: '8px 10px',
                                      borderBottom: '1px solid var(--sst-color-card-border)',
                                    }}
                                  >
                                    {h}
                                  </th>
                                ))}
                              </tr>
                            </thead>
                            <tbody>
                              {ds.map((d) => {
                                const s = situacao[d.situacao];
                                const pendente = d.situacao !== 'assinado' && d.situacao !== 'documento_assinado';
                                return (
                                  <tr key={d.rastreioId}>
                                    <td style={{ padding: '12px 10px', borderBottom: '1px solid var(--sst-color-card-border)', verticalAlign: 'top', minWidth: 170 }}>
                                      <Text weight="semibold" block>
                                        {d.nome}
                                      </Text>
                                      <Text size={200} style={{ color: 'var(--sst-color-neutral-dark)' }}>
                                        {d.papel ?? 'Contato'} · WhatsApp final {d.telefoneFinal}
                                      </Text>
                                    </td>
                                    <td style={{ padding: '12px 10px', borderBottom: '1px solid var(--sst-color-card-border)' }}>
                                      <Trilha d={d} />
                                    </td>
                                    <td style={{ padding: '12px 10px', borderBottom: '1px solid var(--sst-color-card-border)', verticalAlign: 'top', minWidth: 150 }}>
                                      <StatusChip tom={s.tom}>{s.texto}</StatusChip>
                                      <Text size={200} block style={{ color: 'var(--sst-color-neutral-dark)', marginTop: 6 }}>
                                        {d.etapas.falhouEm ? (d.etapas.erro ?? 'A Meta não entregou.') : pendente ? haQuanto(d.etapas.enviadoEm) : ''}
                                      </Text>
                                      {pendente && d.contatoObraId && (
                                        <Button
                                          appearance="secondary"
                                          size="small"
                                          style={{ marginTop: 6 }}
                                          disabled={reenviando === d.rastreioId}
                                          onClick={() => void reenviar(d)}
                                        >
                                          {reenviando === d.rastreioId ? 'Reenviando…' : 'Reenviar aviso'}
                                        </Button>
                                      )}
                                    </td>
                                  </tr>
                                );
                              })}
                            </tbody>
                          </table>
                        </div>
                      </>
                    )}

                    {trilha.assinaturas.length > 0 && (
                      <Text size={200} style={{ color: 'var(--sst-color-neutral-dark)' }}>
                        Assinaturas no documento:{' '}
                        {trilha.assinaturas.map((a) => `${a.nome} (${dataHora(a.assinadoEm)})`).join(' · ')}
                      </Text>
                    )}
                    <Text size={200} style={{ color: 'var(--sst-color-neutral-dark)', textAlign: 'justify' }}>
                      "Lido" depende da confirmação de leitura do WhatsApp de cada pessoa. Se ela desligou essa opção, a
                      trilha pula de "Entregue" para "Abriu o link" quando ela clicar no botão do aviso.
                    </Text>
                  </>
                )}
              </div>
            </DialogContent>
            <DialogActions>
              <Button appearance="secondary" onClick={() => setAberto(false)}>
                Fechar
              </Button>
            </DialogActions>
          </DialogBody>
        </DialogSurface>
      </Dialog>
    </>
  );
}
