import { useEffect, useRef, useState } from 'react';
import { ArrowDownload20Regular, Attach24Regular, Delete20Regular, LockClosed16Regular } from '@fluentui/react-icons';
import {
  Button,
  Card,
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
  Select,
} from '@ui';
import { api, type DocumentoAcidente, type DocumentosAcidente } from '../../lib/api';

// Documentos anexos da ocorrência (mockup aprovado em 10/12/2026, docs/mockups/ocorrencia-documentos-anexos-2026-12-10.html).
// Antes da assinatura: anexa e remove. Depois: só acrescenta, com motivo; nada é removido.

const tipos: { valor: number; rotulo: string }[] = [
  { valor: 1, rotulo: 'Vistoria / inspeção' },
  { valor: 2, rotulo: 'Ata de reunião' },
  { valor: 3, rotulo: 'Laudo / perícia' },
  { valor: 4, rotulo: 'Boletim de ocorrência' },
  { valor: 5, rotulo: 'Declaração de testemunha' },
  { valor: 6, rotulo: 'Croqui / foto' },
  { valor: 99, rotulo: 'Outro' },
];

const ACEITOS = '.pdf,.jpg,.jpeg,.png,.docx,.xlsx';
const LIMITE = 20 * 1024 * 1024;

function tamanho(bytes: number) {
  return bytes >= 1024 * 1024 ? `${(bytes / 1024 / 1024).toLocaleString('pt-BR', { maximumFractionDigits: 1 })} MB` : `${Math.max(1, Math.round(bytes / 1024))} KB`;
}

function selo(contentType: string) {
  if (contentType === 'application/pdf') return { texto: 'PDF', cor: '#b3261e' };
  if (contentType.startsWith('image/')) return { texto: contentType === 'image/png' ? 'PNG' : 'JPG', cor: '#2b6cb0' };
  if (contentType.includes('spreadsheet')) return { texto: 'XLS', cor: '#1f7a45' };
  return { texto: 'DOC', cor: '#1e5aa8' };
}

function Selo({ contentType }: { contentType: string }) {
  const s = selo(contentType);
  return (
    <span style={{ width: 32, height: 32, borderRadius: 8, background: s.cor, color: '#fff', fontSize: 10, fontWeight: 700,
      display: 'inline-flex', alignItems: 'center', justifyContent: 'center', flexShrink: 0 }}>{s.texto}</span>
  );
}

const tag = (fundo: string, cor: string) => ({ fontSize: 11, padding: '2px 8px', borderRadius: 999, background: fundo, color: cor, whiteSpace: 'nowrap' as const });

interface Props {
  acidenteId: string;
  podeEditar: boolean;
  // Avisa a tela para recarregar o histórico do registro.
  aoMudar?: () => void;
}

export function DocumentosAnexosOcorrencia({ acidenteId, podeEditar, aoMudar }: Props) {
  const [dados, setDados] = useState<DocumentosAcidente | null>(null);
  const [aberto, setAberto] = useState(false);
  const [arquivo, setArquivo] = useState<File | null>(null);
  const [tipo, setTipo] = useState(1);
  const [descricao, setDescricao] = useState('');
  const [motivo, setMotivo] = useState('');
  const [salvando, setSalvando] = useState(false);
  const [erro, setErro] = useState<string | null>(null);
  const [erroLista, setErroLista] = useState<string | null>(null);
  const [arrastando, setArrastando] = useState(false);
  const entrada = useRef<HTMLInputElement>(null);

  const carregar = async () => {
    try {
      setDados(await api.acidentes.documentos(acidenteId));
      setErroLista(null);
    } catch (e) {
      setErroLista(e instanceof Error ? e.message : 'Não foi possível carregar os documentos.');
    }
  };
  useEffect(() => { void carregar(); }, [acidenteId]); // eslint-disable-line react-hooks/exhaustive-deps

  const assinada = dados?.assinada ?? false;
  const documentos = dados?.documentos ?? [];

  function abrir() {
    setArquivo(null);
    setTipo(1);
    setDescricao('');
    setMotivo('');
    setErro(null);
    setAberto(true);
  }

  function escolher(f: File | null | undefined) {
    if (!f) return;
    if (f.size > LIMITE) { setErro('O arquivo passa de 20 MB.'); return; }
    setErro(null);
    setArquivo(f);
  }

  const pendencia = !arquivo ? 'Escolha o arquivo.'
    : assinada && motivo.trim().length < 10 ? 'Informe o motivo do complemento (mínimo de 10 caracteres).' : null;

  async function anexar() {
    if (pendencia) return setErro(pendencia);
    try {
      setSalvando(true);
      setErro(null);
      await api.acidentes.anexarDocumento(acidenteId, { arquivo: arquivo!, tipo, descricao, motivo: assinada ? motivo : null });
      setAberto(false);
      await carregar();
      aoMudar?.();
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Não foi possível anexar o documento.');
    } finally {
      setSalvando(false);
    }
  }

  async function baixar(d: DocumentoAcidente) {
    try {
      const blob = await api.acidentes.baixarDocumento(d.id);
      if (!blob) return setErroLista('Documento não encontrado.');
      const url = URL.createObjectURL(blob);
      const link = document.createElement('a');
      link.href = url;
      link.download = d.nomeArquivo;
      link.click();
      setTimeout(() => URL.revokeObjectURL(url), 60_000);
    } catch (e) {
      setErroLista(e instanceof Error ? e.message : 'Não foi possível baixar o documento.');
    }
  }

  async function remover(d: DocumentoAcidente) {
    if (!window.confirm(`Remover "${d.nomeArquivo}"? A remoção fica registrada no histórico.`)) return;
    try {
      await api.acidentes.removerDocumento(d.id);
      await carregar();
      aoMudar?.();
    } catch (e) {
      setErroLista(e instanceof Error ? e.message : 'Não foi possível remover o documento.');
    }
  }

  const th = { textAlign: 'left' as const, whiteSpace: 'nowrap' as const, fontSize: 12, fontWeight: 600, color: 'var(--colorNeutralForeground3)', padding: 8, borderBottom: '1px solid var(--colorNeutralStroke2)' };
  const td = { padding: '10px 8px', borderBottom: '1px solid var(--colorNeutralStroke3)', fontSize: 13, verticalAlign: 'middle' as const };

  return (
    <Card
      titulo={`Documentos anexos${documentos.length ? ` (${documentos.length})` : ''}`}
      subtitulo={assinada
        ? 'Ocorrência assinada: novos documentos entram como complemento, sem alterar o que foi assinado.'
        : 'Vistorias, atas, laudos, boletim de ocorrência e outros documentos da ocorrência.'}
      acoes={podeEditar ? (
        <Button appearance="primary" icon={<Attach24Regular />} onClick={abrir}>
          {assinada ? 'Anexar complemento' : 'Anexar documento'}
        </Button>
      ) : undefined}
    >
      {assinada && documentos.some(d => !d.aposAssinatura) && (
        <FeedbackInline tom="sucesso">
          Ocorrência assinada. Os documentos anexados antes da assinatura fazem parte do registro e não podem ser removidos.
        </FeedbackInline>
      )}
      {erroLista && <FeedbackInline tom="erro">{erroLista}</FeedbackInline>}

      {documentos.length === 0 ? (
        <Legenda>Nenhum documento anexado.</Legenda>
      ) : (
        <div style={{ overflowX: 'auto' }}>
          <table style={{ width: '100%', minWidth: 680, borderCollapse: 'collapse' }}>
            <thead>
              <tr><th style={th}>Documento</th><th style={th}>Tipo</th><th style={th}>Anexado por</th><th style={th}>Data</th><th style={th} /></tr>
            </thead>
            <tbody>
              {documentos.map(d => (
                <tr key={d.id}>
                  <td style={{ ...td, minWidth: 260 }}>
                    <div style={{ display: 'flex', alignItems: 'center', gap: 8 }}>
                      <Selo contentType={d.contentType} />
                      <div style={{ minWidth: 0 }}>
                        <div style={{ wordBreak: 'break-word' }}>{d.nomeArquivo}</div>
                        <Legenda>
                          {tamanho(d.tamanho)}{d.descricao ? ` · ${d.descricao}` : ''}
                          {d.motivoAposAssinatura ? ` · Motivo: ${d.motivoAposAssinatura}` : ''}
                        </Legenda>
                      </div>
                    </div>
                  </td>
                  <td style={td}>
                    <span style={d.aposAssinatura ? tag('#fff1e3', '#b45309') : tag('var(--colorNeutralBackground3)', 'var(--colorNeutralForeground2)')}>
                      {d.aposAssinatura ? 'Após a assinatura' : d.tipoRotulo}
                    </span>
                    {d.aposAssinatura && <div><Legenda>{d.tipoRotulo}</Legenda></div>}
                  </td>
                  <td style={td}>{d.anexadoPor ?? '—'}</td>
                  <td style={{ ...td, whiteSpace: 'nowrap' }}>{new Date(d.anexadoEmUtc).toLocaleDateString('pt-BR')}</td>
                  <td style={{ ...td, whiteSpace: 'nowrap', textAlign: 'right' }}>
                    <Button appearance="transparent" size="small" icon={<ArrowDownload20Regular />} onClick={() => void baixar(d)}
                      title={`SHA-256: ${d.hashSha256}`}>Baixar</Button>
                    {assinada || d.aposAssinatura ? (
                      <span title="Não pode ser removido depois da assinatura" style={{ color: 'var(--colorNeutralForeground3)', marginLeft: 4 }}>
                        <LockClosed16Regular />
                      </span>
                    ) : podeEditar && (
                      <Button appearance="transparent" size="small" icon={<Delete20Regular />} onClick={() => void remover(d)}
                        aria-label={`Remover ${d.nomeArquivo}`}>Remover</Button>
                    )}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
      <Legenda>PDF, imagem, Word ou Excel · até 20 MB cada · a lista sai no PDF da ocorrência.</Legenda>

      <Dialog open={aberto} onOpenChange={(_, d) => { if (!d.open && !salvando) setAberto(false); }}>
        <DialogSurface style={{ maxWidth: 580 }}>
          <DialogBody>
            <DialogTitle>{assinada ? 'Anexar complemento' : 'Anexar documento'}</DialogTitle>
            <DialogContent style={{ display: 'flex', flexDirection: 'column', gap: 12 }}>
              {assinada && (
                <FeedbackInline tom="aviso">
                  A ocorrência já foi assinada. O documento entra como complemento, marcado “Após a assinatura”, e não poderá ser removido.
                </FeedbackInline>
              )}
              <div
                role="button"
                tabIndex={0}
                onClick={() => entrada.current?.click()}
                onKeyDown={e => { if (e.key === 'Enter' || e.key === ' ') entrada.current?.click(); }}
                onDragOver={e => { e.preventDefault(); setArrastando(true); }}
                onDragLeave={() => setArrastando(false)}
                onDrop={e => { e.preventDefault(); setArrastando(false); escolher(e.dataTransfer.files?.[0]); }}
                style={{ border: `2px dashed ${arrastando ? 'var(--colorBrandStroke1)' : 'var(--colorNeutralStroke1)'}`, borderRadius: 10,
                  padding: 22, textAlign: 'center', cursor: 'pointer', fontSize: 13, color: 'var(--colorNeutralForeground3)' }}
              >
                Arraste o arquivo aqui ou <b style={{ color: 'var(--colorBrandForeground1)' }}>escolha no computador</b>
                <input ref={entrada} type="file" accept={ACEITOS} hidden onChange={e => { escolher(e.target.files?.[0]); e.target.value = ''; }} />
              </div>
              {arquivo && (
                <div style={{ display: 'flex', alignItems: 'center', gap: 8, border: '1px solid var(--colorNeutralStroke2)', borderRadius: 8, padding: 8, fontSize: 13 }}>
                  <Selo contentType={arquivo.type} /> {arquivo.name} · {tamanho(arquivo.size)}
                </div>
              )}
              <Field label="Tipo do documento" required>
                <Select value={String(tipo)} onChange={(_, d) => setTipo(Number(d.value))}>
                  {tipos.map(t => <option key={t.valor} value={t.valor}>{t.rotulo}</option>)}
                </Select>
              </Field>
              <Field label="Descrição (opcional)">
                <Input value={descricao} maxLength={500} placeholder="Ex.: Vistoria do isolamento feita antes do acidente" onChange={(_, d) => setDescricao(d.value)} />
              </Field>
              {assinada && (
                <Field label="Motivo do complemento" required hint="Aparece no histórico do registro.">
                  <Input value={motivo} maxLength={500} placeholder="Ex.: Laudo recebido depois da assinatura" onChange={(_, d) => setMotivo(d.value)} />
                </Field>
              )}
              {erro && <FeedbackInline tom="erro">{erro}</FeedbackInline>}
            </DialogContent>
            <DialogActions>
              <Button onClick={() => setAberto(false)} disabled={salvando}>Cancelar</Button>
              <Button appearance="primary" onClick={() => void anexar()} disabled={salvando}>{salvando ? 'Anexando…' : 'Anexar'}</Button>
            </DialogActions>
          </DialogBody>
        </DialogSurface>
      </Dialog>
    </Card>
  );
}
