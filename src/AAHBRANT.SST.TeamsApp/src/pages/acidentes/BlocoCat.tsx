import { useState } from 'react';
import {
  Button,
  Card,
  Dialog,
  DialogActions,
  DialogBody,
  DialogContent,
  DialogSurface,
  DialogTitle,
  Field,
  FeedbackInline,
  Input,
  Legenda,
  Select,
  StatusChip,
  Text,
  type Tom,
} from '@ui';
import { api, SituacaoCat, TipoCat, tipoCatLabel, GravidadeAcidente, type Acidente } from '../../lib/api';
import { dataBr } from '../../lib/datas';
import { tokensUi } from '../../ui/tokens/tokens';

// Prazo da CAT (09/12/2026) — visual aprovado em docs/mockups/prazo-cat-2026-12-09.html.
// Situação e prazo vêm calculados do servidor (PrazoCatAcidente); aqui só exibe e registra.

export const rotuloSituacaoCat: Record<number, string> = {
  [SituacaoCat.NaoSeAplica]: 'Não se aplica',
  [SituacaoCat.AguardandoEmissao]: 'Aguardando emissão',
  [SituacaoCat.PrazoEncerrado]: 'Prazo encerrado',
  [SituacaoCat.EmitidaNoPrazo]: 'Emitida no prazo',
  [SituacaoCat.EmitidaForaDoPrazo]: 'Emitida após o prazo',
  [SituacaoCat.Emitida]: 'Emitida',
};

export const tomSituacaoCat: Record<number, Tom> = {
  [SituacaoCat.NaoSeAplica]: 'neutro',
  [SituacaoCat.AguardandoEmissao]: 'atencao',
  [SituacaoCat.PrazoEncerrado]: 'alerta',
  [SituacaoCat.EmitidaNoPrazo]: 'ok',
  [SituacaoCat.EmitidaForaDoPrazo]: 'ok',
  [SituacaoCat.Emitida]: 'ok',
};

// Texto curto para a coluna da lista ("Emitir até 09/12").
export function rotuloCurtoCat(a: Acidente): string {
  if (a.situacaoCat === SituacaoCat.AguardandoEmissao && a.prazoCat) return `Emitir até ${dataBr(a.prazoCat).slice(0, 5)}`;
  return rotuloSituacaoCat[a.situacaoCat ?? SituacaoCat.NaoSeAplica];
}

const diaMs = 24 * 60 * 60 * 1000;

function hojeLocal() {
  const d = new Date();
  return new Date(d.getFullYear(), d.getMonth(), d.getDate());
}

function dataLocal(iso: string) {
  const [a, m, d] = iso.slice(0, 10).split('-').map(Number);
  return new Date(a, m - 1, d);
}

function agoraParaInput() {
  const d = new Date();
  const p = (n: number) => String(n).padStart(2, '0');
  return `${d.getFullYear()}-${p(d.getMonth() + 1)}-${p(d.getDate())}T${p(d.getHours())}:${p(d.getMinutes())}`;
}

function nomeDiaSemana(iso: string) {
  return dataLocal(iso).toLocaleDateString('pt-BR', { weekday: 'long' }).replace('-feira', '');
}

function horaBr(iso: string) {
  return iso.length > 10 ? iso.slice(11, 16) : '';
}

interface Props {
  acidente: Acidente;
  podeEditar: boolean;
  aoAbrirComprovante: () => void;
  aoRegistrar: () => Promise<void>;
}

export function BlocoCat({ acidente: a, podeEditar, aoAbrirComprovante, aoRegistrar }: Props) {
  const [aberto, setAberto] = useState(false);
  const [numero, setNumero] = useState('');
  const [dataEmissao, setDataEmissao] = useState('');
  const [tipo, setTipo] = useState<TipoCat>(TipoCat.Inicial);
  const [motivo, setMotivo] = useState('');
  const [arquivo, setArquivo] = useState<File | null>(null);
  const [erro, setErro] = useState<string | null>(null);
  const [salvando, setSalvando] = useState(false);

  if (!a.exigeCat || !a.prazoCat) return null;

  const situacao = a.situacaoCat ?? SituacaoCat.NaoSeAplica;
  const emitida = situacao === SituacaoCat.EmitidaNoPrazo || situacao === SituacaoCat.EmitidaForaDoPrazo || situacao === SituacaoCat.Emitida;
  const tom = tomSituacaoCat[situacao];
  const cores = tokensUi.status[tom];
  const prazo = dataLocal(a.prazoCat);
  const dias = Math.round((prazo.getTime() - hojeLocal().getTime()) / diaMs);
  const concluida = a.status === 3;
  const editavel = podeEditar && !concluida;
  const obito = a.gravidade === GravidadeAcidente.Obito;

  const dataEmissaoDia = dataEmissao ? dataLocal(dataEmissao) : null;
  const emissaoForaDoPrazo = !!dataEmissaoDia && dataEmissaoDia.getTime() > prazo.getTime();

  function abrir() {
    setNumero(a.numeroCat ?? '');
    setDataEmissao(a.dataEmissaoCat ? a.dataEmissaoCat.slice(0, 16) : agoraParaInput());
    setTipo((a.tipoCat as TipoCat | null) ?? (obito ? TipoCat.ComunicacaoObito : TipoCat.Inicial));
    setMotivo(a.motivoAtrasoCat ?? '');
    setArquivo(null);
    setErro(null);
    setAberto(true);
  }

  async function salvar() {
    if (!numero.trim()) return setErro('Informe o número da CAT.');
    if (!dataEmissao) return setErro('Informe a data e hora da emissão.');
    if (!arquivo && !a.temComprovanteCat) return setErro('Anexe o comprovante da CAT em PDF.');
    if (emissaoForaDoPrazo && !motivo.trim()) return setErro('A CAT foi emitida depois do prazo: informe o motivo do atraso.');
    setSalvando(true);
    setErro(null);
    try {
      await api.acidentes.registrarCat(a.id, { numeroCat: numero, dataEmissao: `${dataEmissao}:00`, tipo, motivoAtraso: motivo, comprovante: arquivo });
      setAberto(false);
      await aoRegistrar();
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Não foi possível registrar a CAT.');
    } finally {
      setSalvando(false);
    }
  }

  let numeroGrande: string;
  let legendaNumero: string;
  let titulo: string;
  let detalhe: string;
  if (emitida) {
    numeroGrande = '✓';
    legendaNumero = '';
    titulo = a.dataEmissaoCat ? `Emitida em ${dataBr(a.dataEmissaoCat)} às ${horaBr(a.dataEmissaoCat)}` : 'CAT registrada';
    detalhe = situacao === SituacaoCat.EmitidaForaDoPrazo
      ? `Após o prazo (até ${dataBr(a.prazoCat)}).`
      : situacao === SituacaoCat.EmitidaNoPrazo ? `Dentro do prazo (até ${dataBr(a.prazoCat)}).` : 'Registro anterior ao controle de prazo.';
  } else if (situacao === SituacaoCat.PrazoEncerrado) {
    numeroGrande = String(Math.abs(dias));
    legendaNumero = Math.abs(dias) === 1 ? 'dia de atraso' : 'dias de atraso';
    titulo = `Prazo terminou em ${dataBr(a.prazoCat)}`;
    detalhe = 'Emita a CAT o quanto antes e registre o motivo do atraso.';
  } else {
    numeroGrande = String(Math.max(dias, 0));
    legendaNumero = dias === 0 ? 'hoje' : dias === 1 ? 'dia' : 'dias';
    titulo = `Emitir até ${dataBr(a.prazoCat)} (${nomeDiaSemana(a.prazoCat)})`;
    detalhe = dias === 0 ? 'O prazo termina hoje.' : `Falta${dias > 1 ? 'm' : ''} ${dias} dia${dias > 1 ? 's' : ''} para o fim do prazo.`;
  }

  const linha = (rotulo: string, valor: React.ReactNode) => (
    <>
      <dt style={{ color: 'var(--sst-color-neutral-medium)' }}>{rotulo}</dt>
      <dd style={{ margin: 0, fontWeight: 600 }}>{valor}</dd>
    </>
  );

  return (
    <Card
      densidade="compacta"
      titulo="CAT"
      subtitulo="Comunicação de Acidente de Trabalho"
      acoes={<StatusChip tom={tom}>{rotuloSituacaoCat[situacao]}</StatusChip>}
    >
      <div style={{ display: 'grid', gap: tokensUi.espaco.md }}>
        <div style={{ display: 'flex', alignItems: 'center', gap: 14, background: cores.fundo, borderRadius: tokensUi.raio.md, padding: '14px 16px' }}>
          <div style={{ minWidth: 64, textAlign: 'center', color: cores.tinta, fontWeight: 700, fontSize: emitida ? 24 : 30, lineHeight: 1 }}>
            {numeroGrande}
            {legendaNumero && <div style={{ fontSize: 11, fontWeight: 600, marginTop: 4 }}>{legendaNumero}</div>}
          </div>
          <div>
            <Text weight="semibold">{titulo}</Text>
            <div style={{ fontSize: 12, marginTop: 2 }}>{detalhe}</div>
          </div>
        </div>

        <dl style={{ display: 'grid', gridTemplateColumns: 'minmax(110px, 140px) 1fr', gap: '8px 12px', margin: 0, fontSize: 13 }}>
          {linha('Acidente em', `${dataBr(a.data)}${a.hora ? ` às ${a.hora.slice(0, 5)}` : ''}`)}
          {emitida ? (
            <>
              {linha('Número da CAT', a.numeroCat)}
              {a.tipoCat && linha('Tipo', tipoCatLabel[a.tipoCat])}
              {a.catRegistradaPorNome && linha('Registrada por', a.catRegistradaPorNome)}
              {a.motivoAtrasoCat && linha('Motivo do atraso', a.motivoAtrasoCat)}
            </>
          ) : (
            linha('Acidentado', a.envolvidos?.map((e) => e.nome).join(', ') || a.trabalhadorNome || '—')
          )}
        </dl>

        {!emitida && (
          <Legenda>
            {situacao === SituacaoCat.PrazoEncerrado && a.catControlada
              ? 'A ocorrência não pode ser finalizada enquanto a CAT não for registrada.'
              : 'Regra: até o 1º dia útil após o acidente. Em caso de óbito, imediatamente.'}
          </Legenda>
        )}

        <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
          {emitida ? (
            <>
              {a.temComprovanteCat && <Button appearance="secondary" size="small" onClick={aoAbrirComprovante}>Ver comprovante</Button>}
              {editavel && <Button appearance="subtle" size="small" onClick={abrir}>Corrigir dados</Button>}
            </>
          ) : (
            editavel && <Button appearance="primary" size="small" onClick={abrir}>Registrar CAT emitida</Button>
          )}
        </div>
      </div>

      <Dialog open={aberto} onOpenChange={(_, d) => { if (!d.open) setAberto(false); }}>
        <DialogSurface>
          <DialogBody>
            <DialogTitle>{emitida ? 'Corrigir dados da CAT' : 'Registrar CAT emitida'}</DialogTitle>
            <DialogContent>
              <div style={{ display: 'grid', gap: 12 }}>
                <Text>Informe os dados da CAT feita no site do INSS e anexe o comprovante.</Text>
                <Field label="Número da CAT" required dica="Número que o INSS mostra ao concluir o registro da CAT.">
                  <Input value={numero} maxLength={50} onChange={(_, d) => setNumero(d.value)} placeholder="Ex.: 2026.123.456-7/01" />
                </Field>
                <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr', gap: 12 }}>
                  <Field label="Data e hora da emissão" required>
                    <Input type="datetime-local" value={dataEmissao} onChange={(_, d) => setDataEmissao(d.value)} />
                  </Field>
                  <Field label="Tipo" required>
                    <Select value={String(tipo)} onChange={(_, d) => setTipo(Number(d.value) as TipoCat)}>
                      {Object.entries(tipoCatLabel).map(([valor, rotulo]) => (
                        <option key={valor} value={valor}>{rotulo}</option>
                      ))}
                    </Select>
                  </Field>
                </div>
                <Field
                  label="Comprovante (PDF)"
                  required={!a.temComprovanteCat}
                  dica={a.temComprovanteCat ? 'Já há um comprovante anexado. Escolha outro só se quiser substituir.' : 'PDF de até 5 MB.'}
                >
                  <input
                    type="file"
                    accept="application/pdf"
                    onChange={(e) => setArquivo(e.target.files?.[0] ?? null)}
                    style={{ fontSize: 13 }}
                  />
                </Field>
                {emissaoForaDoPrazo && (
                  <Field label="Motivo do atraso" required dica={`O prazo terminou em ${dataBr(a.prazoCat)}.`}>
                    <Input value={motivo} maxLength={500} onChange={(_, d) => setMotivo(d.value)} placeholder="Ex.: acidentado atendido em hospital sem retorno até…" />
                  </Field>
                )}
                {erro && <FeedbackInline tom="erro">{erro}</FeedbackInline>}
              </div>
            </DialogContent>
            <DialogActions>
              <Button appearance="secondary" onClick={() => setAberto(false)} disabled={salvando}>Cancelar</Button>
              <Button appearance="primary" onClick={() => void salvar()} disabled={salvando}>Salvar CAT</Button>
            </DialogActions>
          </DialogBody>
        </DialogSurface>
      </Dialog>
    </Card>
  );
}
