import { useState } from 'react';
import { Button, Campo, FeedbackInline, Field, FormGrid, FormRodape, FormSection, Legenda, PainelCriacaoInline, Select } from '@ui';
import { ArrowDownload24Regular } from '@fluentui/react-icons';
import { CampoArquivo } from '../../components/CampoArquivo';
import { api, type Obra, type TemaInspecaoResumo, type UsuarioOpcao } from '../../lib/api';
import { useSucessoToast } from '../../hooks/useSucessoToast';
import { CamposPeriodicidadeInspecao, payloadPeriodicidade, pendenciaPeriodicidade } from './PeriodicidadeInspecao';

export function baixarNoNavegador(blob: Blob, nome: string) {
  const url = URL.createObjectURL(blob);
  const a = document.createElement('a');
  a.href = url;
  a.download = nome;
  a.click();
  setTimeout(() => URL.revokeObjectURL(url), 10_000);
}

// Cadastro em lote: baixa o modelo, preenche e envia. Ou entra tudo, ou nada, com a lista do que corrigir.
export function ImportarItensTema({ tema, obras, obraInicial, usuarios, aoConcluir, aoFechar }: {
  tema: TemaInspecaoResumo;
  obras: Obra[];
  obraInicial: string;
  usuarios: UsuarioOpcao[];
  aoConcluir: () => void;
  aoFechar: () => void;
}) {
  const sucessoToast = useSucessoToast();
  const [obraId, setObraId] = useState(obraInicial);
  const [arquivo, setArquivo] = useState<File | null>(null);
  const [periodicidade, setPeriodicidade] = useState({ dias: tema.periodicidadeDiasPadrao ? String(tema.periodicidadeDiasPadrao) : '', responsavelId: '' });
  const [erro, setErro] = useState<string | null>(null);
  const [enviando, setEnviando] = useState(false);

  async function baixarModelo() {
    try {
      setErro(null);
      baixarNoNavegador(await api.temasInspecao.baixarPlanilhaModelo(tema.id), `modelo-${tema.nome.replace(/[^\p{L}\p{N}]+/gu, '-').toLowerCase()}.xlsx`);
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Não foi possível baixar o modelo.');
    }
  }

  async function enviar() {
    if (!obraId) return setErro('Selecione a obra dos itens.');
    if (!arquivo) return setErro('Escolha a planilha preenchida.');
    const pendencia = pendenciaPeriodicidade(periodicidade);
    if (pendencia) return setErro(pendencia);
    try {
      setEnviando(true);
      setErro(null);
      const r = await api.temasInspecao.importarItens(tema.id, { obraId, arquivo, ...payloadPeriodicidade(periodicidade) });
      sucessoToast(`${r.cadastrados} cadastrado(s)${r.jaExistiam > 0 ? ` e ${r.jaExistiam} já existia(m) na obra` : ''}.`);
      aoConcluir();
      aoFechar();
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Não foi possível importar a planilha.');
    } finally {
      setEnviando(false);
    }
  }

  return (
    <PainelCriacaoInline aberto titulo="Cadastrar por planilha">
      <FormSection titulo="Planilha dos itens" numero={1} primeira>
        {erro && <FeedbackInline tom="erro" aoFechar={() => setErro(null)}>{erro}</FeedbackInline>}
        <div style={{ display: 'flex', flexWrap: 'wrap', gap: 12, alignItems: 'center', marginBottom: 12 }}>
          <Button icon={<ArrowDownload24Regular />} onClick={() => void baixarModelo()}>Baixar modelo</Button>
          <Legenda>Preencha uma linha por item e envie. Quem já está cadastrado na obra é pulado.</Legenda>
        </div>
        <FormGrid>
          <Campo span={12}>
            <Field label="Obra" required>
              <Select value={obraId} onChange={(_, d) => setObraId(d.value)}>
                <option value="">Selecione</option>
                {obras.map((o) => <option key={o.id} value={o.id}>{o.nome}</option>)}
              </Select>
            </Field>
          </Campo>
          <Campo span={12}>
            <CampoArquivo rotulo="Planilha preenchida" arquivo={arquivo} aoMudar={setArquivo} soExcel />
          </Campo>
          <CamposPeriodicidadeInspecao valor={periodicidade} aoMudar={setPeriodicidade} usuarios={usuarios} />
        </FormGrid>
        <FormRodape>
          <Button onClick={aoFechar}>Cancelar</Button>
          <Button appearance="primary" disabled={enviando} onClick={() => void enviar()}>{enviando ? 'Cadastrando…' : 'Cadastrar todos'}</Button>
        </FormRodape>
      </FormSection>
    </PainelCriacaoInline>
  );
}
