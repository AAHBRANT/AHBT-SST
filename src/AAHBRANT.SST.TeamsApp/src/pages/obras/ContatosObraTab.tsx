import { useCallback, useEffect, useState } from 'react';
import { Add24Regular, Edit24Regular, Mail20Regular, Chat20Regular } from '@fluentui/react-icons';
import {
  api,
  CanalPreferidoContato,
  PapelContatoObra,
  papelContatoObraLabel,
  type ContatoObra,
  type SalvarContatoObra,
  type SugestaoContatoObra,
} from '../../lib/api';
import { useSucessoToast } from '../../hooks/useSucessoToast';
import {
  BotaoAcao,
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
  Field,
  Input,
  Select,
  StatusChip,
  Text,
  tokensUi,
  useConfirmar,
} from '@ui';

// Aba "Contatos e envios" da obra (09/12/2026): slots fixos — Gestor, Engenheiro de produção, Engenheiro e
// Técnico de segurança, Encarregado e Cliente/Fiscal. Slot vazio mostra quem tem o perfil vinculado à obra
// ("Do perfil") e o Adicionar já vem com nome, cargo e e-mail dessa pessoa. — que recebem os documentos enviados manualmente (ocorrências, depois relatórios).

const PAPEIS: PapelContatoObra[] = [
  PapelContatoObra.Gestor,
  PapelContatoObra.Engenheiro,
  PapelContatoObra.EngenheiroSeguranca,
  PapelContatoObra.TecnicoSeguranca,
  PapelContatoObra.Encarregado,
  PapelContatoObra.ClienteFiscal,
];

const canalLabel: Record<CanalPreferidoContato, string> = {
  1: 'WhatsApp',
  2: 'E-mail',
  3: 'E-mail e WhatsApp',
};

export function formatarWhatsApp(e164: string | null): string {
  if (!e164) return '';
  const d = e164.replace(/\D/g, '').replace(/^55/, '');
  if (d.length === 11) return `(${d.slice(0, 2)}) ${d.slice(2, 7)}-${d.slice(7)}`;
  if (d.length === 10) return `(${d.slice(0, 2)}) ${d.slice(2, 6)}-${d.slice(6)}`;
  return e164;
}

function formVazio(papel: PapelContatoObra): SalvarContatoObra {
  return {
    papel,
    nome: '',
    cargo: null,
    whatsApp: null,
    email: null,
    recebeOcorrencias: true,
    recebeRelatorios: true,
    recebeDds: false,
    recebeInspecoes: false,
    canalPreferido: CanalPreferidoContato.Email,
    substitutoNome: null,
    substitutoWhatsApp: null,
    substitutoEmail: null,
    consentimentoWhatsApp: false,
  };
}

function formDoContato(c: ContatoObra): SalvarContatoObra {
  return {
    papel: c.papel,
    nome: c.nome,
    cargo: c.cargo,
    whatsApp: c.whatsApp ? formatarWhatsApp(c.whatsApp) : null,
    email: c.email,
    recebeOcorrencias: c.recebeOcorrencias,
    recebeRelatorios: c.recebeRelatorios,
    recebeDds: c.recebeDds,
    recebeInspecoes: c.recebeInspecoes,
    canalPreferido: c.canalPreferido,
    substitutoNome: c.substitutoNome,
    substitutoWhatsApp: c.substitutoWhatsApp ? formatarWhatsApp(c.substitutoWhatsApp) : null,
    substitutoEmail: c.substitutoEmail,
    consentimentoWhatsApp: c.consentimentoWhatsAppEm !== null,
  };
}

const vazioParaNull = (v: string) => (v.trim() === '' ? null : v);

export function ContatosObraTab({ obraId }: { obraId: string }) {
  const [contatos, setContatos] = useState<ContatoObra[]>([]);
  const [sugestoes, setSugestoes] = useState<SugestaoContatoObra[]>([]);
  const [carregando, setCarregando] = useState(true);
  const [erro, setErro] = useState<string | null>(null);
  const [editando, setEditando] = useState<{ id: string | null; form: SalvarContatoObra } | null>(null);
  const [erroForm, setErroForm] = useState<string | null>(null);
  const [salvando, setSalvando] = useState(false);
  const mostrarSucesso = useSucessoToast();
  const { confirmar, dialogElement } = useConfirmar();

  const carregar = useCallback(async () => {
    setCarregando(true);
    try {
      const [lista, sug] = await Promise.all([
        api.contatosObra.listar(obraId),
        api.contatosObra.sugestoes(obraId).catch(() => [] as SugestaoContatoObra[]),
      ]);
      setContatos(lista);
      setSugestoes(sug);
      setErro(null);
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Falha ao carregar os contatos da obra.');
    } finally {
      setCarregando(false);
    }
  }, [obraId]);

  useEffect(() => {
    void carregar();
  }, [carregar]);

  function abrir(papel: PapelContatoObra, sugestao?: SugestaoContatoObra) {
    const atual = contatos.find((c) => c.papel === papel);
    setErroForm(null);
    const novo = formVazio(papel);
    if (sugestao) Object.assign(novo, { nome: sugestao.nome, cargo: sugestao.cargo, email: sugestao.email || null });
    setEditando({ id: atual?.id ?? null, form: atual ? formDoContato(atual) : novo });
  }

  function alterar(parcial: Partial<SalvarContatoObra>) {
    setEditando((e) => (e ? { ...e, form: { ...e.form, ...parcial } } : e));
  }

  async function salvar() {
    if (!editando) return;
    setSalvando(true);
    setErroForm(null);
    try {
      const dados = editando.form;
      if (editando.id) await api.contatosObra.atualizar(obraId, editando.id, dados);
      else await api.contatosObra.criar(obraId, dados);
      setEditando(null);
      mostrarSucesso('Contato salvo.');
      await carregar();
    } catch (e) {
      setErroForm(e instanceof Error ? e.message : 'Falha ao salvar o contato.');
    } finally {
      setSalvando(false);
    }
  }

  async function remover(c: ContatoObra) {
    const ok = await confirmar({
      titulo: 'Remover contato',
      mensagem: `Remover ${c.nome} (${papelContatoObraLabel[c.papel]}) dos contatos da obra? Os envios já feitos continuam no histórico.`,
      rotuloConfirmar: 'Remover',
    });
    if (!ok) return;
    try {
      await api.contatosObra.remover(obraId, c.id);
      mostrarSucesso('Contato removido.');
      await carregar();
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Falha ao remover o contato.');
    }
  }

  if (carregando) return <Carregando variante="card" linhas={4} />;

  const form = editando?.form;
  const usaWhatsApp = form && form.canalPreferido !== CanalPreferidoContato.Email;

  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: tokensUi.espaco.lg }}>
      <Text size={300} style={{ color: 'var(--sst-color-neutral-dark)', textAlign: 'justify' }}>
        Quem recebe os documentos desta obra. O envio é sempre manual: ao concluir uma ocorrência, o técnico ou
        engenheiro confere a prévia e envia, por e-mail e/ou WhatsApp. Técnico e Engenheiro de segurança aparecem
        sugeridos a partir do perfil de acesso de quem está vinculado à obra.
      </Text>
      {erro && (
        <FeedbackInline tom="erro" aoFechar={() => setErro(null)}>
          {erro}
        </FeedbackInline>
      )}
      <div
        style={{
          display: 'grid',
          gridTemplateColumns: 'repeat(auto-fill, minmax(260px, 1fr))',
          gap: tokensUi.espaco.md,
        }}
      >
        {PAPEIS.map((papel) => {
          const c = contatos.find((x) => x.papel === papel);
          const doPerfil = sugestoes.filter((s) => s.papel === papel);
          return (
            <div
              key={papel}
              data-testid={`slot-contato-${papel}`}
              style={{
                border: c ? `1px solid var(--sst-color-card-border)` : `1px dashed var(--sst-color-card-border)`,
                borderRadius: tokensUi.raio.lg,
                background: 'var(--sst-color-surface)',
                padding: tokensUi.espaco.lg,
                display: 'flex',
                flexDirection: 'column',
                gap: tokensUi.espaco.sm,
                minHeight: 170,
              }}
            >
              <Text
                size={200}
                weight="semibold"
                style={{ textTransform: 'uppercase', letterSpacing: '.05em', color: 'var(--sst-color-primary)' }}
              >
                {papelContatoObraLabel[papel]}
              </Text>
              {c ? (
                <>
                  <div>
                    <Text weight="semibold" block>
                      {c.nome}
                    </Text>
                    {c.cargo && (
                      <Text size={200} style={{ color: 'var(--sst-color-neutral-dark)' }}>
                        {c.cargo}
                      </Text>
                    )}
                  </div>
                  {c.email && (
                    <Text size={200} style={{ display: 'flex', alignItems: 'center', gap: 6 }}>
                      <Mail20Regular /> {c.email}
                    </Text>
                  )}
                  {c.whatsApp && (
                    <Text size={200} style={{ display: 'flex', alignItems: 'center', gap: 6 }}>
                      <Chat20Regular /> {formatarWhatsApp(c.whatsApp)}
                      {c.consentimentoWhatsAppEm ? '' : ' · sem consentimento'}
                    </Text>
                  )}
                  <div style={{ display: 'flex', flexWrap: 'wrap', gap: 4 }}>
                    <StatusChip tom="info">{canalLabel[c.canalPreferido]}</StatusChip>
                    {c.recebeOcorrencias && <StatusChip tom="neutro">Ocorrências</StatusChip>}
                    {c.recebeRelatorios && <StatusChip tom="neutro">Relatórios</StatusChip>}
                    {c.recebeDds && <StatusChip tom="neutro">DDS</StatusChip>}
                    {c.recebeInspecoes && <StatusChip tom="neutro">Inspeções</StatusChip>}
                  </div>
                  <div style={{ display: 'flex', gap: tokensUi.espaco.sm, marginTop: 'auto' }}>
                    <Button appearance="secondary" size="small" icon={<Edit24Regular />} onClick={() => abrir(papel)}>
                      Editar
                    </Button>
                    <BotaoAcao tom="excluir" size="small" aria-label={`Remover ${c.nome}`} onClick={() => remover(c)}>
                      Remover
                    </BotaoAcao>
                  </div>
                </>
              ) : (
                <div style={{ marginTop: 'auto' }}>
                  {doPerfil.length > 0 ? (
                    <div style={{ display: 'flex', flexDirection: 'column', gap: 6, marginBottom: 8 }}>
                      <Text size={200} style={{ color: 'var(--sst-color-neutral-dark)' }}>
                        Do perfil de acesso da obra:
                      </Text>
                      {doPerfil.map((s) => (
                        <Button
                          key={s.usuarioId}
                          appearance="primary"
                          size="small"
                          icon={<Add24Regular />}
                          onClick={() => abrir(papel, s)}
                          style={{ justifyContent: 'flex-start' }}
                        >
                          {s.nome}
                        </Button>
                      ))}
                    </div>
                  ) : (
                    <Text size={200} block style={{ color: 'var(--sst-color-neutral-dark)', marginBottom: 8 }}>
                      Nenhum contato definido.
                    </Text>
                  )}
                  <Button
                    appearance={doPerfil.length > 0 ? 'secondary' : 'primary'}
                    size="small"
                    icon={<Add24Regular />}
                    onClick={() => abrir(papel)}
                  >
                    {doPerfil.length > 0 ? 'Outra pessoa' : 'Adicionar'}
                  </Button>
                </div>
              )}
            </div>
          );
        })}
      </div>

      <Dialog open={editando !== null} onOpenChange={(_, d) => !d.open && setEditando(null)}>
        <DialogSurface style={{ maxWidth: 720 }}>
          <DialogBody>
            <DialogTitle>
              {form ? `${editando?.id ? 'Editar' : 'Adicionar'} contato — ${papelContatoObraLabel[form.papel]}` : ''}
            </DialogTitle>
            <DialogContent>
              {form && (
                <div style={{ display: 'flex', flexDirection: 'column', gap: tokensUi.espaco.md }}>
                  {erroForm && (
                    <FeedbackInline tom="erro" aoFechar={() => setErroForm(null)}>
                      {erroForm}
                    </FeedbackInline>
                  )}
                  <div style={{ display: 'grid', gridTemplateColumns: 'repeat(2, minmax(0, 1fr))', gap: tokensUi.espaco.md }}>
                    <div style={{ gridColumn: 'span 1' }}>
                      <Field label="Nome" required>
                        <Input value={form.nome} onChange={(_, d) => alterar({ nome: d.value })} />
                      </Field>
                    </div>
                    <div style={{ gridColumn: 'span 1' }}>
                      <Field label="Cargo">
                        <Input value={form.cargo ?? ''} onChange={(_, d) => alterar({ cargo: vazioParaNull(d.value) })} />
                      </Field>
                    </div>
                    <div style={{ gridColumn: 'span 1' }}>
                      <Field label="E-mail">
                        <Input
                          type="email"
                          value={form.email ?? ''}
                          onChange={(_, d) => alterar({ email: vazioParaNull(d.value) })}
                        />
                      </Field>
                    </div>
                    <div style={{ gridColumn: 'span 1' }}>
                      <Field label="WhatsApp (com DDD)" hint="Ex.: (11) 98765-4321">
                        <Input
                          type="tel"
                          value={form.whatsApp ?? ''}
                          onChange={(_, d) => alterar({ whatsApp: vazioParaNull(d.value) })}
                        />
                      </Field>
                    </div>
                    <div style={{ gridColumn: 'span 1' }}>
                      <Field label="Canal preferido">
                        <Select
                          value={String(form.canalPreferido)}
                          onChange={(_, d) => alterar({ canalPreferido: Number(d.value) as CanalPreferidoContato })}
                        >
                          <option value={CanalPreferidoContato.Email}>E-mail</option>
                          <option value={CanalPreferidoContato.WhatsApp}>WhatsApp</option>
                          <option value={CanalPreferidoContato.Ambos}>E-mail e WhatsApp</option>
                        </Select>
                      </Field>
                    </div>
                  </div>

                  <div>
                    <Text weight="semibold" block style={{ marginBottom: 4 }}>
                      Recebe
                    </Text>
                    <div style={{ display: 'flex', flexWrap: 'wrap', gap: tokensUi.espaco.md }}>
                      <Checkbox
                        label="Ocorrências"
                        checked={form.recebeOcorrencias}
                        onChange={(_, d) => alterar({ recebeOcorrencias: !!d.checked })}
                      />
                      <Checkbox
                        label="Relatórios"
                        checked={form.recebeRelatorios}
                        onChange={(_, d) => alterar({ recebeRelatorios: !!d.checked })}
                      />
                      <Checkbox label="DDS" checked={form.recebeDds} onChange={(_, d) => alterar({ recebeDds: !!d.checked })} />
                      <Checkbox
                        label="Inspeções"
                        checked={form.recebeInspecoes}
                        onChange={(_, d) => alterar({ recebeInspecoes: !!d.checked })}
                      />
                    </div>
                  </div>

                  {(usaWhatsApp || form.whatsApp) && (
                    <div
                      style={{
                        background: 'var(--sst-status-atencao-fundo)',
                        borderRadius: tokensUi.raio.md,
                        padding: tokensUi.espaco.md,
                      }}
                    >
                      <Checkbox
                        label="O contato autorizou receber documentos da obra por WhatsApp"
                        checked={form.consentimentoWhatsApp}
                        onChange={(_, d) => alterar({ consentimentoWhatsApp: !!d.checked })}
                      />
                      <Text size={200} block style={{ textAlign: 'justify', marginTop: 4 }}>
                        LGPD: o número de WhatsApp é dado pessoal. Só marque se o próprio contato autorizou o uso para
                        receber documentos desta obra; a data e quem registrou ficam gravados. Sem essa autorização, nada
                        é enviado por WhatsApp. Desmarcar revoga o consentimento.
                      </Text>
                    </div>
                  )}

                  <div>
                    <Text weight="semibold" block style={{ marginBottom: 4 }}>
                      Substituto (opcional)
                    </Text>
                    <div style={{ display: 'grid', gridTemplateColumns: 'repeat(2, minmax(0, 1fr))', gap: tokensUi.espaco.md }}>
                      <div style={{ gridColumn: 'span 1' }}>
                        <Field label="Nome do substituto">
                          <Input
                            value={form.substitutoNome ?? ''}
                            onChange={(_, d) => alterar({ substitutoNome: vazioParaNull(d.value) })}
                          />
                        </Field>
                      </div>
                      <div>
                        <Field label="E-mail do substituto">
                          <Input
                            type="email"
                            value={form.substitutoEmail ?? ''}
                            onChange={(_, d) => alterar({ substitutoEmail: vazioParaNull(d.value) })}
                          />
                        </Field>
                      </div>
                      <div>
                        <Field label="WhatsApp do substituto">
                          <Input
                            type="tel"
                            value={form.substitutoWhatsApp ?? ''}
                            onChange={(_, d) => alterar({ substitutoWhatsApp: vazioParaNull(d.value) })}
                          />
                        </Field>
                      </div>
                    </div>
                  </div>
                </div>
              )}
            </DialogContent>
            <DialogActions>
              <Button appearance="secondary" onClick={() => setEditando(null)}>
                Cancelar
              </Button>
              <Button appearance="primary" onClick={salvar} disabled={salvando || !form?.nome.trim()}>
                {salvando ? 'Salvando…' : 'Salvar contato'}
              </Button>
            </DialogActions>
          </DialogBody>
        </DialogSurface>
      </Dialog>
      {dialogElement}
    </div>
  );
}
