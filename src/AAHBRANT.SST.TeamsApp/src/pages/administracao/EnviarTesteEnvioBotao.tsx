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
import { api, StatusUsuario, type Usuario } from '../../lib/api';
import { formatarWhatsApp } from '../../lib/formatarWhatsApp';

// Enviar teste (10/12/2026): manda na hora, só para a pessoa escolhida, sem mudar destinatários nem histórico.
// WhatsApp: só usuários ativos com WhatsApp e autorização LGPD no perfil. E-mail (tipo 4, itens vencidos): todos os
// usuários ativos com e-mail. A lista é recarregada a cada abertura e o primeiro já vem escolhido.
export function EnviarTesteEnvioBotao({
  tipo,
  nome,
  porEmail = false,
  rotulo = 'Enviar teste',
}: {
  tipo: number;
  nome: string;
  porEmail?: boolean;
  rotulo?: string;
}) {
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
    setPessoas(null);
    try {
      const lista = (await api.usuarios.listar(StatusUsuario.Ativo))
        .filter((u) => Number(u.status) === StatusUsuario.Ativo || String(u.status) === 'Ativo')
        .filter((u) => (porEmail ? !!u.email?.trim() : !!u.whatsApp?.trim() && !!u.consentimentoWhatsAppEm))
        .sort((a, b) => a.nome.localeCompare(b.nome, 'pt-BR'));
      setPessoas(lista);
      setEscolhido((atual) => (lista.some((p) => p.id === atual) ? atual : (lista[0]?.id ?? '')));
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
        {rotulo}
      </Button>
      <Dialog open={aberto} onOpenChange={(_, d) => setAberto(d.open)}>
        <DialogSurface>
          <DialogBody>
            <DialogTitle>{`Enviar teste · ${nome}`}</DialogTitle>
            <DialogContent style={{ display: 'grid', gap: 12 }}>
              <Text style={{ textAlign: 'justify' }}>
                {porEmail
                  ? 'Sai agora, só para a pessoa escolhida, por e-mail. Não muda os destinatários e não entra no histórico de envios.'
                  : 'Sai agora, só para a pessoa escolhida, pelo WhatsApp oficial. Não muda os destinatários e não entra no histórico de envios.'}
              </Text>
              {pessoas === null ? (
                <Carregando variante="lista" linhas={2} />
              ) : pessoas.length === 0 ? (
                <FeedbackInline tom="aviso">
                  {porEmail
                    ? 'Nenhum usuário ativo tem e-mail cadastrado. Cadastre em Administração › Acesso & Auditoria.'
                    : 'Nenhum usuário ativo tem WhatsApp com autorização LGPD no perfil. Cadastre o número e marque a autorização em Administração › Acesso & Auditoria.'}
                </FeedbackInline>
              ) : (
                <Field label="Enviar para">
                  <Select value={escolhido} onChange={(_, d) => setEscolhido(d.value)}>
                    {pessoas.map((p) => (
                      <option key={p.id} value={p.id}>
                        {`${p.nome.trim()} · ${porEmail ? p.email : formatarWhatsApp(p.whatsApp)}`}
                      </option>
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
              <Button appearance="primary" disabled={!escolhido || enviando || !pessoas?.length} onClick={() => void enviar()}>
                {enviando ? 'Enviando…' : 'Enviar teste'}
              </Button>
            </DialogActions>
          </DialogBody>
        </DialogSurface>
      </Dialog>
    </>
  );
}
