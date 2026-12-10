import { useState } from 'react';
import {
  Button,
  Carregando,
  Dialog,
  DialogActions,
  DialogBody,
  DialogContent,
  DialogSurface,
  DialogTitle,
  FeedbackInline,
  Field,
  Select,
  Text,
} from '@ui';
import { api, type Usuario } from '../../lib/api';
import { formatarWhatsApp } from '../../lib/formatarWhatsApp';

// Enviar teste (10/12/2026): manda na hora, só para a pessoa escolhida, sem mudar destinatários nem histórico.
// Só aparecem usuários com WhatsApp e autorização LGPD no perfil; o primeiro já vem escolhido.
export function EnviarTesteEnvioBotao({ tipo, nome }: { tipo: number; nome: string }) {
  const [aberto, setAberto] = useState(false);
  const [pessoas, setPessoas] = useState<Usuario[] | null>(null);
  const [escolhido, setEscolhido] = useState('');
  const [enviando, setEnviando] = useState(false);
  const [resultado, setResultado] = useState<string | null>(null);
  const [erro, setErro] = useState<string | null>(null);

  async function abrir() {
    setAberto(true);
    setResultado(null);
    setErro(null);
    if (pessoas) return;
    try {
      const lista = (await api.usuarios.listar())
        .filter((u) => u.whatsApp && u.consentimentoWhatsAppEm)
        .sort((a, b) => a.nome.localeCompare(b.nome, 'pt-BR'));
      setPessoas(lista);
      if (lista[0]) setEscolhido(lista[0].id);
    } catch {
      setErro('Não foi possível carregar os usuários.');
      setPessoas([]);
    }
  }

  async function enviar() {
    setEnviando(true);
    setErro(null);
    setResultado(null);
    try {
      setResultado((await api.enviosAgendados.enviarTeste(tipo, escolhido)).mensagem);
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Não foi possível enviar o teste.');
    } finally {
      setEnviando(false);
    }
  }

  return (
    <>
      <Button appearance="secondary" size="small" onClick={() => void abrir()}>
        Enviar teste
      </Button>
      <Dialog open={aberto} onOpenChange={(_, d) => setAberto(d.open)}>
        <DialogSurface>
          <DialogBody>
            <DialogTitle>{`Enviar teste · ${nome}`}</DialogTitle>
            <DialogContent style={{ display: 'grid', gap: 12 }}>
              <Text style={{ textAlign: 'justify' }}>
                Sai agora, só para a pessoa escolhida, pelo WhatsApp oficial. Não muda os destinatários e não entra no
                histórico de envios.
              </Text>
              {pessoas === null ? (
                <Carregando variante="lista" linhas={2} />
              ) : pessoas.length === 0 ? (
                <FeedbackInline tom="aviso">
                  Ninguém tem WhatsApp com autorização LGPD no perfil. Cadastre em Administração › Acesso &amp; Auditoria.
                </FeedbackInline>
              ) : (
                <Field label="Enviar para">
                  <Select value={escolhido} onChange={(_, d) => setEscolhido(d.value)}>
                    {pessoas.map((p) => (
                      <option key={p.id} value={p.id}>{`${p.nome.trim()} · ${formatarWhatsApp(p.whatsApp)}`}</option>
                    ))}
                  </Select>
                </Field>
              )}
              {resultado && <FeedbackInline tom="sucesso">{resultado}</FeedbackInline>}
              {erro && <FeedbackInline tom="erro">{erro}</FeedbackInline>}
            </DialogContent>
            <DialogActions>
              <Button appearance="secondary" onClick={() => setAberto(false)}>
                Fechar
              </Button>
              <Button appearance="primary" disabled={!escolhido || enviando} onClick={() => void enviar()}>
                {enviando ? 'Enviando…' : 'Enviar teste'}
              </Button>
            </DialogActions>
          </DialogBody>
        </DialogSurface>
      </Dialog>
    </>
  );
}
