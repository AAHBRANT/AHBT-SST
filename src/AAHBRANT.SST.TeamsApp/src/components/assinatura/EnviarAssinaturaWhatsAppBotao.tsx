import { useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { api, type ContatosAssinaturaWhatsApp } from '../../lib/api';
import {
  Button,
  Carregando,
  Checkbox,
  Dialog,
  DialogActions,
  DialogBody,
  DialogContent,
  DialogSurface,
  DialogTitle,
  FeedbackInline,
  Text,
} from '@ui';

// Botão "Enviar para assinatura no WhatsApp" (10/12/2026, modelo docs/mockups/ocorrencia-enviar-whatsapp-assinatura-2026-12-10.html).
// Escolhe o Técnico/Engenheiro de segurança (usuários com acesso à obra, WhatsApp no perfil) e manda o aviso oficial com o botão "Assinar documento".

const VERDE_WHATSAPP = '#25D366';

function IconeWhatsApp() {
  return (
    <svg viewBox="0 0 24 24" width={18} height={18} aria-hidden="true">
      <path
        fill="currentColor"
        d="M12 2a10 10 0 0 0-8.6 15.1L2 22l5-1.3A10 10 0 1 0 12 2zm5.3 14.1c-.2.6-1.3 1.2-1.8 1.2-.5.1-1 .2-3.3-.7-2.8-1.1-4.5-4-4.7-4.2-.1-.2-1.1-1.5-1.1-2.9s.7-2 1-2.3c.2-.3.5-.3.7-.3h.5c.2 0 .4 0 .6.5l.8 2c.1.2.1.3 0 .5l-.4.6-.3.4c-.1.1-.2.3-.1.5.2.3.7 1.2 1.6 2 1.1.9 2 1.2 2.3 1.4.3.1.4.1.6-.1l.8-1c.2-.3.4-.2.6-.1l1.9.9c.3.1.5.2.5.3.1.1.1.7-.2 1.3z"
      />
    </svg>
  );
}

const estiloVerde = { background: VERDE_WHATSAPP, borderColor: VERDE_WHATSAPP, color: '#fff' } as const;

export function EnviarAssinaturaWhatsAppBotao({
  entidadeTipo,
  entidadeId,
  aoEnviar,
}: {
  entidadeTipo: string;
  entidadeId: string;
  aoEnviar?: () => void;
}) {
  const navigate = useNavigate();
  const [aberto, setAberto] = useState(false);
  const [dados, setDados] = useState<ContatosAssinaturaWhatsApp | null>(null);
  const [escolhidos, setEscolhidos] = useState<string[]>([]);
  const [carregando, setCarregando] = useState(false);
  const [enviando, setEnviando] = useState(false);
  const [erro, setErro] = useState<string | null>(null);
  const [sucesso, setSucesso] = useState<string | null>(null);

  async function abrir() {
    setAberto(true);
    setErro(null);
    setSucesso(null);
    setCarregando(true);
    try {
      const d = await api.trilhaAssinatura.contatosWhatsApp(entidadeTipo, entidadeId);
      setDados(d);
      setEscolhidos(d.contatos.filter((c) => c.podeReceber).map((c) => c.id));
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Não foi possível carregar a equipe de segurança.');
    } finally {
      setCarregando(false);
    }
  }

  async function enviar() {
    if (!dados || escolhidos.length === 0) return;
    setEnviando(true);
    setErro(null);
    try {
      await api.trilhaAssinatura.enviarWhatsApp(entidadeTipo, entidadeId, escolhidos);
      const nomes = dados.contatos.filter((c) => escolhidos.includes(c.id)).map((c) => c.nome).join(', ');
      setSucesso(`Enviado para ${nomes}. Acompanhe no Histórico de envios: enviado → entregue → lido → abriu → assinou.`);
      aoEnviar?.();
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Não foi possível enviar.');
    } finally {
      setEnviando(false);
    }
  }

  const aptos = dados?.contatos.filter((c) => c.podeReceber) ?? [];
  const semContato = !!dados && aptos.length === 0;

  return (
    <>
      <Button appearance="primary" shape="circular" icon={<IconeWhatsApp />} style={estiloVerde} onClick={() => void abrir()}>
        Enviar para assinatura no WhatsApp
      </Button>
      <Dialog open={aberto} onOpenChange={(_, d) => setAberto(d.open)}>
        <DialogSurface style={{ maxWidth: 520 }}>
          <DialogBody>
            <DialogTitle>Enviar para assinatura no WhatsApp</DialogTitle>
            <DialogContent style={{ display: 'flex', flexDirection: 'column', gap: 10 }}>
              {carregando && <Carregando variante="lista" linhas={2} />}
              {!carregando && sucesso && <FeedbackInline tom="sucesso">{sucesso}</FeedbackInline>}
              {!carregando && !sucesso && dados && (
                <>
                  {!dados.whatsAppConfigurado && (
                    <FeedbackInline tom="erro">O WhatsApp não está configurado neste ambiente.</FeedbackInline>
                  )}
                  <Text style={{ textAlign: 'justify' }}>
                    O aviso vai pelo WhatsApp oficial da AAHBRANT com o botão <b>Assinar documento</b>, que abre esta ocorrência. Recebem
                    o técnico e o engenheiro de segurança da obra que têm WhatsApp e autorização LGPD no perfil de usuário.
                  </Text>
                  {dados.contatos.map((c) => (
                    <div
                      key={c.id}
                      style={{
                        display: 'flex',
                        alignItems: 'center',
                        gap: 8,
                        border: '1px solid var(--sst-color-neutral-light, #e4e0da)',
                        borderRadius: 10,
                        padding: '6px 10px',
                        opacity: c.podeReceber ? 1 : 0.55,
                      }}
                    >
                      <Checkbox
                        checked={escolhidos.includes(c.id)}
                        disabled={!c.podeReceber}
                        onChange={(_, d) =>
                          setEscolhidos((atual) => (d.checked ? [...atual, c.id] : atual.filter((x) => x !== c.id)))
                        }
                      />
                      <div>
                        <Text weight="semibold" block>
                          {c.nome}
                        </Text>
                        <Text size={200}>
                          {c.papel}
                          {c.telefoneFinal ? ` · final ${c.telefoneFinal}` : ''}
                          {c.motivo ? ` · ${c.motivo}` : ''}
                        </Text>
                      </div>
                    </div>
                  ))}
                  {semContato && (
                    <FeedbackInline tom="aviso">
                      Nenhum técnico ou engenheiro de segurança da obra {dados.obra} tem WhatsApp com autorização. Cadastre o
                      WhatsApp no perfil de cada um em Administração › Acesso &amp; Auditoria.
                    </FeedbackInline>
                  )}
                </>
              )}
              {erro && <FeedbackInline tom="erro">{erro}</FeedbackInline>}
            </DialogContent>
            <DialogActions>
              <Button appearance="secondary" onClick={() => setAberto(false)}>
                {sucesso ? 'Fechar' : 'Cancelar'}
              </Button>
              {!sucesso && semContato && dados && (
                <Button appearance="primary" onClick={() => navigate('/administracao?aba=acesso')}>
                  Abrir perfis de usuário
                </Button>
              )}
              {!sucesso && !semContato && (
                <Button
                  appearance="primary"
                  icon={<IconeWhatsApp />}
                  style={estiloVerde}
                  disabled={enviando || carregando || escolhidos.length === 0 || !dados?.whatsAppConfigurado}
                  onClick={() => void enviar()}
                >
                  {enviando ? 'Enviando…' : 'Enviar'}
                </Button>
              )}
            </DialogActions>
          </DialogBody>
        </DialogSurface>
      </Dialog>
    </>
  );
}
