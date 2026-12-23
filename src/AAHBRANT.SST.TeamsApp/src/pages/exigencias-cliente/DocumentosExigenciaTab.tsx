import { useState } from 'react';
import {
  BotaoAcao, Button, Campo, CampoData, Card, DataTable, Field, FormGrid, FormRodape, FormSection, Input, PainelCriacaoInline, Select,
  StatusChip, Textarea, useConfirmar, type Coluna,
} from '@ui';
import { Add24Regular, ArrowDownload24Regular, Delete24Regular } from '@fluentui/react-icons';
import { salvarBlob } from '../../components/useVisualizadorPdf';
import { useSucessoToast } from '../../hooks/useSucessoToast';
import { usePodeNaObra, useSouAdministrador } from '../../lib/UsuarioLogadoContext';
import { dataBr, diasAte, exigenciasCliente, situacaoBancoDocLabel, tipoDocumentoLabel, type DocumentoExigencia } from '../../lib/exigenciasCliente';
import { CampoArquivo } from '../../components/CampoArquivo';
import { CamposBancoDoc } from './CamposBancoDoc';
import { ErroInline, useListaExigencia } from './comum';

const novo = () => ({
  id: null as string | null, tipo: 1, titulo: '', numero: '', responsavelTecnico: '', dataEmissao: '', dataValidade: '', situacao: 1,
  dataEnvio: '', motivoReprovacao: '', observacoes: '', arquivoNome: '', arquivo: null as File | null,
});
type Form = ReturnType<typeof novo>;

function Validade({ data }: { data?: string | null }) {
  if (!data) return <>Sem validade</>;
  const dias = diasAte(data);
  return <StatusChip tom={dias < 0 ? 'alerta' : dias <= 30 ? 'atencao' : 'ok'}>{dias < 0 ? `Vencido ${dataBr(data)}` : dataBr(data)}</StatusChip>;
}

export function DocumentosExigenciaTab({ obraId }: { obraId: string }) {
  const { itens, carregando, erro, setErro, recarregar } = useListaExigencia(obraId, exigenciasCliente.documentos);
  const [form, setForm] = useState<Form | null>(null);
  const [salvando, setSalvando] = useState(false);
  const [erroPainel, setErroPainel] = useState<string | null>(null);
  const podeNaObra = usePodeNaObra();
  const souAdmin = useSouAdministrador();
  const sucesso = useSucessoToast();
  const { confirmar, dialogElement } = useConfirmar();
  const mudar = (v: Partial<Form>) => setForm((f) => f && { ...f, ...v });

  function abrir(d: DocumentoExigencia | null) {
    setErroPainel(null);
    setForm(d ? {
      ...novo(), id: d.id, tipo: d.tipo, titulo: d.titulo, numero: d.numero ?? '', responsavelTecnico: d.responsavelTecnico ?? '',
      dataEmissao: d.dataEmissao?.slice(0, 10) ?? '', dataValidade: d.dataValidade?.slice(0, 10) ?? '', situacao: d.situacao,
      dataEnvio: d.dataEnvio?.slice(0, 10) ?? '', motivoReprovacao: d.motivoReprovacao ?? '', observacoes: d.observacoes ?? '', arquivoNome: d.arquivoNome ?? '',
    } : novo());
  }

  async function salvar() {
    if (!form) return;
    try {
      setSalvando(true);
      setErroPainel(null);
      const { id, arquivoNome: _nome, ...campos } = form;
      await exigenciasCliente.salvarDocumento(obraId, id, campos);
      await recarregar();
      setForm(null);
      sucesso('Documento salvo.');
    } catch (e) {
      setErroPainel(e instanceof Error ? e.message : 'Falha ao salvar o documento.');
    } finally {
      setSalvando(false);
    }
  }

  async function executar(acao: () => Promise<unknown>) {
    try { await acao(); } catch (e) { setErro(e instanceof Error ? e.message : 'Falha na operação.'); }
  }

  const colunas: Coluna<DocumentoExigencia>[] = [
    { chave: 'tipo', rotulo: 'Tipo', render: (d) => tipoDocumentoLabel[d.tipo] },
    { chave: 'titulo', rotulo: 'Título' },
    { chave: 'numero', rotulo: 'Número', render: (d) => d.numero || '—' },
    { chave: 'responsavelTecnico', rotulo: 'Responsável técnico', render: (d) => d.responsavelTecnico || '—' },
    { chave: 'dataValidade', rotulo: 'Validade', render: (d) => <Validade data={d.dataValidade} /> },
    { chave: 'situacao', rotulo: 'BancoDoc', render: (d) => <StatusChip tom={d.situacao === 3 ? 'ok' : d.situacao === 4 ? 'alerta' : d.situacao === 2 ? 'info' : 'neutro'}>{situacaoBancoDocLabel[d.situacao]}</StatusChip> },
  ];

  return (
    <>
      {dialogElement}
      <ErroInline erro={erro} aoFechar={() => setErro(null)} />
      {podeNaObra('nc:criar', obraId) && !form && (
        <div><Button appearance="primary" icon={<Add24Regular />} onClick={() => abrir(null)}>Novo documento</Button></div>
      )}
      <PainelCriacaoInline aberto={form !== null} titulo={form?.id ? 'Editar documento' : 'Novo documento'}>
        {form && (
          <FormSection titulo="Dados do documento" numero={1} primeira>
            <ErroInline erro={erroPainel} aoFechar={() => setErroPainel(null)} />
            <FormGrid>
              <Campo span={4}>
                <Field label="Tipo" required>
                  <Select value={String(form.tipo)} onChange={(_, d) => mudar({ tipo: Number(d.value) })}>
                    {Object.entries(tipoDocumentoLabel).map(([v, r]) => <option key={v} value={v}>{r}</option>)}
                  </Select>
                </Field>
              </Campo>
              <Campo span={8}><Field label="Título" required><Input value={form.titulo} maxLength={200} onChange={(_, d) => mudar({ titulo: d.value })} /></Field></Campo>
              <Campo span={4}><Field label="Número" required={form.tipo === 1}><Input value={form.numero} maxLength={60} onChange={(_, d) => mudar({ numero: d.value })} /></Field></Campo>
              <Campo span={8}><Field label="Responsável técnico" required={form.tipo === 1}><Input value={form.responsavelTecnico} maxLength={200} onChange={(_, d) => mudar({ responsavelTecnico: d.value })} /></Field></Campo>
              <Campo span={4}><Field label="Emissão"><CampoData value={form.dataEmissao} onChange={(_, d) => mudar({ dataEmissao: d.value })} /></Field></Campo>
              <Campo span={4}><Field label="Validade" hint="Gera aviso 30, 15 e 7 dias antes."><CampoData value={form.dataValidade} onChange={(_, d) => mudar({ dataValidade: d.value })} /></Field></Campo>
              <CamposBancoDoc valor={form} aoMudar={mudar} />
              <Campo span={12}><Field label="Observações"><Textarea value={form.observacoes} maxLength={1000} onChange={(_, d) => mudar({ observacoes: d.value })} /></Field></Campo>
              <Campo span={12}>
                <CampoArquivo rotulo="Arquivo" arquivo={form.arquivo} nomeAtual={form.arquivoNome} aoMudar={(arquivo) => mudar({ arquivo })} />
              </Campo>
            </FormGrid>
            <FormRodape info="PGR e PCMSO não entram aqui: já têm validade e aviso nos módulos deles.">
              <Button onClick={() => setForm(null)}>Cancelar</Button>
              <Button appearance="primary" disabled={salvando} onClick={salvar}>Salvar</Button>
            </FormRodape>
          </FormSection>
        )}
      </PainelCriacaoInline>
      <Card>
        <DataTable
          aria-label="Documentos exigidos"
          colunas={colunas}
          linhas={itens}
          chaveLinha={(d) => d.id}
          carregando={carregando}
          aoClicarLinha={podeNaObra('nc:editar', obraId) ? abrir : undefined}
          vazio={{ titulo: 'Nenhum documento cadastrado.', descricao: 'Cadastre ART, LTCAT, PPR, PCA e os laudos da obra.' }}
          acoesLinha={(d) => (
            <div style={{ display: 'flex', gap: 6 }}>
              {d.arquivoNome && (
                <BotaoAcao tom="baixar" icon={<ArrowDownload24Regular />} aria-label="Baixar"
                  onClick={(e) => { e.stopPropagation(); void executar(async () => salvarBlob(await exigenciasCliente.baixarDocumento(d.id), d.arquivoNome!)); }} />
              )}
              {souAdmin && (
                <BotaoAcao tom="excluir" icon={<Delete24Regular />} aria-label="Excluir"
                  onClick={(e) => { e.stopPropagation(); void executar(async () => { if (await confirmar(`Excluir "${d.titulo}"?`)) { await exigenciasCliente.excluirDocumento(d.id); await recarregar(); } }); }} />
              )}
            </div>
          )}
        />
      </Card>
    </>
  );
}
