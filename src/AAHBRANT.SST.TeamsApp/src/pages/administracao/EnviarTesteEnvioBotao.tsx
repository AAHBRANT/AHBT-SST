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
import { Link } from 'react-router-dom';
import { api, CanalEnvioAutomatico, StatusUsuario, type Usuario } from '../../lib/api';
import { formatarWhatsApp } from '../../lib/formatarWhatsApp';

// Enviar teste (10/12/2026): manda na hora, só para a pessoa escolhida, sem mudar destinatários nem histórico.
// WhatsApp: só usuários ativos com WhatsApp e autorização LGPD no perfil. E-mail (tipo 4, itens vencidos): todos os
// usuários ativos com e-mail. A lista é recarregada a cada abertura e o primeiro já vem escolhido.
// escolherCanal (itens vencidos, 11/12/2026): "Por" WhatsApp ou e-mail; quem não tem WhatsApp aparece com o atalho
// para cadastrar.
export function EnviarTesteEnvioBotao({
  tipo,
  nome,
  porEmail: somenteEmail = false,
  escolherCanal = false,
  rotulo = 'Enviar teste',
}: {
  tipo: number;
  nome: string;
  porEmail?: boolean;
  escolherCanal?: boolean;
  rotulo?: string;
}) {
  const [canal, setCanal] = useState<number>(CanalEnvioAutomatico.WhatsApp);
  const porEmail = somenteEmail || (escolherCanal && canal === CanalEnvioAutomatico.Email);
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
        .filter((u) =>
          escolherCanal
            ? !!u.email?.trim() || !!u.whatsApp?.trim()
            : porEmail
              ? !!u.email?.trim()
              : !!u.whatsApp?.trim() && !!u.consentimentoWhatsAppEm,
        )
        .sort((a, b) => a.nome.localeCompare(b.nome, 'pt-BR'));
      setPessoas(lista);
      setEscolhido((atual) => (lista.some((p) => p.id === atual) ? atual : (lista[0]?.id ?? '')));
    } catch {
      setErro('Não foi possível carregar os usuários.');
      setPessoas([]);
    }
  }

  const escolhida = pessoas?.find((p) => p.id === escolhido);
  const semCanal =
    escolherCanal &&
    !!escolhida &&
    (porEmail ? !escolhida.email?.trim() : !escolhida.whatsApp?.trim() || !escolhida.consentimentoWhatsAppEm);

  async function enviar() {
    setEnviando(true);
    setErro(null);
    setResultado(null);
    try {
      setResultado((await api.enviosAgendados.enviarTeste(tipo, escolhido, escolherCanal ? canal : undefined)).mensagem);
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
              {escolherCanal && (
                <Field label="Por">
                  <div style={{ display: 'flex', gap: 8 }} role="radiogroup" aria-label="Canal do teste">
                    {[
                      { bit: CanalEnvioAutomatico.WhatsApp, rotulo: 'WhatsApp' },
                      { bit: CanalEnvioAutomatico.Email, rotulo: 'E-mail' },
                    ].map((c) => (
                      <Button
                        key={c.bit}
                        size="small"
                        role="radio"
                        aria-checked={canal === c.bit}
                        appearance={canal === c.bit ? 'primary' : 'secondary'}
                        onClick={() => {
                          setCanal(c.bit);
                          setResultado(null);
                          setErro(null);
                        }}
                      >
                        {c.rotulo}
                      </Button>
                    ))}
                  </div>
                </Field>
              )}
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
                        {`${p.nome.trim()} · ${porEmail ? (p.email ?? 'sem e-mail') : p.whatsApp ? formatarWhatsApp(p.whatsApp) : 'sem WhatsApp'}`}
                      </option>
                    ))}
                  </Select>
                </Field>
              )}
              {semCanal && (
                <FeedbackInline tom="aviso">
                  {porEmail
                    ? `${escolhida?.nome.trim()} não tem e-mail no cadastro. `
                    : `${escolhida?.nome.trim()} ainda não tem WhatsApp com autorização no perfil. `}
                  <Link to="/administracao?aba=acesso">Cadastrar agora</Link>
                </FeedbackInline>
              )}
              {resultado && <FeedbackInline tom="sucesso">{resultado}</FeedbackInline>}
              {erro && <FeedbackInline tom="erro">{erro}</FeedbackInline>}
            </DialogContent>
            <DialogActions>
              <Button appearance="secondary" onClick={() => setAberto(false)}>
                Fechar
              </Button>
              <Button appearance="primary" disabled={!escolhido || enviando || !pessoas?.length || semCanal} onClick={() => void enviar()}>
                {enviando ? 'Enviando…' : 'Enviar teste'}
              </Button>
            </DialogActions>
          </DialogBody>
        </DialogSurface>
      </Dialog>
    </>
  );
}
