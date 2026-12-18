import { useEffect, useMemo, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import {
  BotaoAcao,
  Button,
  Field,
  Input,
  Card,
  PageHeader,
  DataTable,
  PainelCriacaoInline,
  FormGrid,
  FormRodape,
  FormSection,
  Campo,
  FeedbackInline,
  FiltroRapido,
  StatusChip,
  useConfirmar,
  type Coluna,
} from '@ui';
import { Add24Regular, Delete24Regular, Sparkle24Regular, DocumentPdf24Regular, DocumentBulletList24Regular, Eye24Regular, FolderOpen24Regular } from '@fluentui/react-icons';
import { api, TIPO_EMPRESA_NUMERO, type Contrato, type Empresa, type NovaEmpresa, type ResumoConformidadeEmpresa, type TipoEmpresaTerceirizada } from '../../lib/api';
import { useSucessoToast } from '../../hooks/useSucessoToast';
import { useFiltroObra } from '../../lib/ObraAtivaContext';
import { useSouAdministrador } from '../../lib/UsuarioLogadoContext';
import { CadastroPorContratoPdf } from './CadastroPorContratoPdf';
import { ImportarPastaTerceirizado } from './ImportarPastaTerceirizado';
import { ChipFaixa } from './ConformidadeEmpresa';
import { DocumentosExigidosPainel } from './DocumentosExigidosPainel';
import { ParecerEmpresaPainel } from './ParecerEmpresaPainel';

type FiltroEmpresas = 'todas' | 'empreiteiras' | 'pj' | 'naoAptas';

const empresaVazia: NovaEmpresa = {
  razaoSocial: '', nomeFantasia: '', cnpj: '', tipoServicoPrestado: '',
  contatoNome: '', contatoTelefone: '', contatoEmail: '', tipo: 1,
};

// CRUD de Empresa terceirizada — mesmo padrão de FuncoesTab.tsx (PainelCriacaoInline em vez de
// drawer). Contratos e pessoas vinculadas ficam na ficha da empresa (EmpresaDetalhePage, Task 15).
export function EmpresasTab() {
  const navigate = useNavigate();
  const [obraId] = useFiltroObra();
  const souAdmin = useSouAdministrador();
  const [empresas, setEmpresas] = useState<Empresa[]>([]);
  const [contratos, setContratos] = useState<Contrato[]>([]);
  const [novaEmpresa, setNovaEmpresa] = useState<NovaEmpresa>(empresaVazia);
  const [erro, setErro] = useState<string | null>(null);
  const [erroPainel, setErroPainel] = useState<string | null>(null);
  const [carregando, setCarregando] = useState(false);
  const [carregandoLista, setCarregandoLista] = useState(true);
  const [painelAberto, setPainelAberto] = useState(false);
  const [painelPdfAberto, setPainelPdfAberto] = useState(false);
  // Importação da pasta inteira da terceirizada (23/10/2026).
  const [painelPastaAberto, setPainelPastaAberto] = useState(false);
  const [documentosExigidosAberto, setDocumentosExigidosAberto] = useState(false);
  // Percentual de adequação por empresa (checklist, 21/10/2026). Se o cálculo falhar, a lista
  // continua aparecendo — só sem a coluna preenchida.
  const [conformidade, setConformidade] = useState<Map<string, ResumoConformidadeEmpresa>>(new Map());
  // Analista de Documentação (18/12/2026): filtro Empreiteira × Prestador PJ × Não aptas e painel do parecer.
  const [filtro, setFiltro] = useState<FiltroEmpresas>('todas');
  const [empresaParecer, setEmpresaParecer] = useState<Empresa | null>(null);
  const [analisarAoAbrir, setAnalisarAoAbrir] = useState(false);
  const { confirmar, dialogElement } = useConfirmar();
  const sucessoToast = useSucessoToast();

  async function carregar() {
    try {
      setErro(null);
      const [lista, resumo] = await Promise.all([
        api.terceirizados.empresas.listar(),
        api.terceirizados.empresas.listarConformidade().catch(() => [] as ResumoConformidadeEmpresa[]),
      ]);
      const contratosPorEmpresa = await Promise.all(
        lista.map((e) => api.terceirizados.contratos.listarPorEmpresa(e.id).catch(() => [] as Contrato[])),
      );
      setContratos(contratosPorEmpresa.flat());
      const porEmpresa = new Map(resumo.map((r) => [r.empresaId, r]));
      // Da menos adequada para a mais adequada; sem cálculo (ou sem itens) vai para o fim.
      const ordem = (e: Empresa) => porEmpresa.get(e.id)?.percentual ?? Number.MAX_SAFE_INTEGER;
      setConformidade(porEmpresa);
      setEmpresas([...lista].sort((a, b) => ordem(a) - ordem(b) || a.razaoSocial.localeCompare(b.razaoSocial)));
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Falha ao carregar empresas.');
    } finally {
      setCarregandoLista(false);
    }
  }

  useEffect(() => {
    carregar();
  }, []);

  function fecharPainel() {
    setPainelAberto(false);
    setErroPainel(null);
  }

  async function criar() {
    try {
      setCarregando(true);
      setErroPainel(null);
      await api.terceirizados.empresas.criar(novaEmpresa);
      setNovaEmpresa(empresaVazia);
      await carregar();
      sucessoToast('Empresa cadastrada com sucesso.');
      fecharPainel();
    } catch (e) {
      setErroPainel(e instanceof Error ? e.message : 'Falha ao cadastrar empresa.');
    } finally {
      setCarregando(false);
    }
  }

  async function excluir(id: string) {
    if (!(await confirmar('Inativar esta empresa? Ela deixa de aparecer para novos contratos.'))) return;
    try {
      await api.terceirizados.empresas.excluir(id);
      await carregar();
      sucessoToast('Empresa inativada com sucesso.');
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Falha ao inativar empresa.');
    }
  }

  const empresasDaObra = useMemo(() => {
    if (!obraId) return empresas;
    const idsComContratoNaObra = new Set(contratos.filter((c) => c.obraId === obraId).map((c) => c.empresaId));
    return empresas.filter((e) => idsComContratoNaObra.has(e.id));
  }, [empresas, contratos, obraId]);

  const empresasFiltradas = useMemo(() => {
    if (filtro === 'empreiteiras') return empresasDaObra.filter((e) => e.tipo === 'Empreiteira');
    if (filtro === 'pj') return empresasDaObra.filter((e) => e.tipo === 'PrestadorPj');
    if (filtro === 'naoAptas') return empresasDaObra.filter((e) => e.parecer === 'NaoApta');
    return empresasDaObra;
  }, [empresasDaObra, filtro]);

  function abrirParecer(e: Empresa, analisar: boolean) {
    setAnalisarAoAbrir(analisar);
    setEmpresaParecer(e);
  }

  const colunas: Coluna<Empresa>[] = [
    { chave: 'razaoSocial', rotulo: 'Razão social' },
    { chave: 'cnpj', rotulo: 'CNPJ' },
    { chave: 'tipoServicoPrestado', rotulo: 'Serviço prestado' },
    {
      chave: 'tipo',
      rotulo: 'Tipo',
      render: (e) => <StatusChip tom={e.tipo === 'PrestadorPj' ? 'info' : 'neutro'}>{e.tipo === 'PrestadorPj' ? 'Prestador PJ' : 'Empreiteira'}</StatusChip>,
    },
    {
      chave: 'parecer',
      rotulo: 'Parecer',
      render: (e) =>
        e.parecer === 'NaoAnalisada' ? (
          <StatusChip tom="neutro">Não analisada</StatusChip>
        ) : e.parecer === 'Apta' ? (
          <StatusChip tom="ok">Apta</StatusChip>
        ) : e.bloqueada ? (
          <StatusChip tom="alerta">Não apta · bloqueada</StatusChip>
        ) : (
          <StatusChip tom="atencao">Não apta · liberada por exceção</StatusChip>
        ),
    },
    {
      chave: 'adequacao',
      rotulo: 'Adequação',
      render: (e) => {
        const c = conformidade.get(e.id);
        return c ? <ChipFaixa faixa={c.faixa} percentual={c.percentual} /> : '—';
      },
    },
    { chave: 'status', rotulo: 'Status' },
  ];

  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: 16 }}>
      {dialogElement}
      <DocumentosExigidosPainel
        aberto={documentosExigidosAberto}
        aoFechar={() => setDocumentosExigidosAberto(false)}
        aoAlterar={() => void carregar()}
      />
      <ParecerEmpresaPainel
        empresa={empresaParecer}
        analisarAoAbrir={analisarAoAbrir}
        aoFechar={() => setEmpresaParecer(null)}
        aoAtualizar={() => void carregar()}
      />
      <PageHeader
        titulo="Empresas terceirizadas"
        acoes={
          <>
            <Button icon={<DocumentBulletList24Regular />} onClick={() => setDocumentosExigidosAberto(true)}>
              Documentos exigidos
            </Button>
            <Button
              icon={<FolderOpen24Regular />}
              onClick={() => {
                fecharPainel();
                setPainelPdfAberto(false);
                setPainelPastaAberto(!painelPastaAberto);
              }}
              aria-expanded={painelPastaAberto}
              aria-controls="painel-importar-pasta"
            >
              {painelPastaAberto ? 'Fechar' : 'Importar pasta'}
            </Button>
            <Button
              icon={<DocumentPdf24Regular />}
              onClick={() => {
                fecharPainel();
                setPainelPastaAberto(false);
                setPainelPdfAberto(!painelPdfAberto);
              }}
              aria-expanded={painelPdfAberto}
              aria-controls="painel-cadastro-contrato-pdf"
            >
              {painelPdfAberto ? 'Fechar' : 'Cadastrar pelo contrato (PDF)'}
            </Button>
            <Button
              appearance="primary"
              icon={<Add24Regular />}
              onClick={() => {
                setPainelPdfAberto(false);
                setPainelPastaAberto(false);
                if (painelAberto) fecharPainel();
                else setPainelAberto(true);
              }}
              aria-expanded={painelAberto}
              aria-controls="painel-nova-empresa"
            >
              {painelAberto ? 'Fechar' : 'Cadastrar empresa'}
            </Button>
          </>
        }
      />
      {erro && (
        <FeedbackInline tom="erro" aoFechar={() => setErro(null)}>
          {erro}
        </FeedbackInline>
      )}
      <div id="painel-importar-pasta">
        <PainelCriacaoInline aberto={painelPastaAberto} titulo="Importar pasta da empresa">
          {painelPastaAberto && (
            <ImportarPastaTerceirizado aoCancelar={() => setPainelPastaAberto(false)} aoConcluir={() => void carregar()} />
          )}
        </PainelCriacaoInline>
      </div>
      <div id="painel-cadastro-contrato-pdf">
        <PainelCriacaoInline aberto={painelPdfAberto} titulo="Cadastro pelo contrato">
          {painelPdfAberto && (
            <CadastroPorContratoPdf aoCancelar={() => setPainelPdfAberto(false)} aoConcluir={() => void carregar()} />
          )}
        </PainelCriacaoInline>
      </div>
      <div id="painel-nova-empresa">
        <PainelCriacaoInline aberto={painelAberto} titulo="Nova empresa terceirizada">
          <FormSection titulo="Dados da empresa" numero={1} primeira>
            {erroPainel && (
              <FeedbackInline tom="erro" aoFechar={() => setErroPainel(null)}>
                {erroPainel}
              </FeedbackInline>
            )}
            <FormGrid>
              <Campo span={6}>
                <Field label="Razão social">
                  <Input value={novaEmpresa.razaoSocial} onChange={(_, d) => setNovaEmpresa({ ...novaEmpresa, razaoSocial: d.value })} />
                </Field>
              </Campo>
              <Campo span={6}>
                <Field label="Nome fantasia">
                  <Input
                    value={novaEmpresa.nomeFantasia ?? ''}
                    onChange={(_, d) => setNovaEmpresa({ ...novaEmpresa, nomeFantasia: d.value })}
                  />
                </Field>
              </Campo>
              <Campo span={4}>
                <Field label="CNPJ (só números)">
                  <Input
                    value={novaEmpresa.cnpj}
                    onChange={(_, d) => setNovaEmpresa({ ...novaEmpresa, cnpj: d.value.replace(/\D/g, '').slice(0, 14) })}
                  />
                </Field>
              </Campo>
              <Campo span={4}>
                <Field label="Tipo da empresa">
                  <FiltroRapido<TipoEmpresaTerceirizada>
                    aria-label="Tipo da empresa"
                    opcoes={[
                      { valor: 'Empreiteira', rotulo: 'Empreiteira' },
                      { valor: 'PrestadorPj', rotulo: 'Prestador PJ' },
                    ]}
                    valor={novaEmpresa.tipo === 2 ? 'PrestadorPj' : 'Empreiteira'}
                    aoMudar={(v) => setNovaEmpresa({ ...novaEmpresa, tipo: TIPO_EMPRESA_NUMERO[v] })}
                  />
                </Field>
              </Campo>
              <Campo span={4}>
                <Field label="Tipo de serviço prestado">
                  <Input
                    value={novaEmpresa.tipoServicoPrestado ?? ''}
                    onChange={(_, d) => setNovaEmpresa({ ...novaEmpresa, tipoServicoPrestado: d.value })}
                  />
                </Field>
              </Campo>
              <Campo span={4}>
                <Field label="Contato — nome">
                  <Input
                    value={novaEmpresa.contatoNome ?? ''}
                    onChange={(_, d) => setNovaEmpresa({ ...novaEmpresa, contatoNome: d.value })}
                  />
                </Field>
              </Campo>
              <Campo span={4}>
                <Field label="Contato — telefone">
                  <Input
                    value={novaEmpresa.contatoTelefone ?? ''}
                    onChange={(_, d) => setNovaEmpresa({ ...novaEmpresa, contatoTelefone: d.value })}
                  />
                </Field>
              </Campo>
              <Campo span={4}>
                <Field label="Contato — e-mail">
                  <Input
                    value={novaEmpresa.contatoEmail ?? ''}
                    onChange={(_, d) => setNovaEmpresa({ ...novaEmpresa, contatoEmail: d.value })}
                  />
                </Field>
              </Campo>
            </FormGrid>
            <FormRodape>
              <Button onClick={fecharPainel}>Cancelar</Button>
              <Button appearance="primary" onClick={criar} disabled={carregando}>
                Cadastrar empresa
              </Button>
            </FormRodape>
          </FormSection>
        </PainelCriacaoInline>
      </div>
      <FiltroRapido<FiltroEmpresas>
        aria-label="Filtrar empresas por tipo e parecer"
        opcoes={[
          { valor: 'todas', rotulo: 'Todas', contagem: empresasDaObra.length },
          { valor: 'empreiteiras', rotulo: 'Empreiteiras', contagem: empresasDaObra.filter((e) => e.tipo === 'Empreiteira').length },
          { valor: 'pj', rotulo: 'Prestador PJ', contagem: empresasDaObra.filter((e) => e.tipo === 'PrestadorPj').length },
          { valor: 'naoAptas', rotulo: 'Não aptas', contagem: empresasDaObra.filter((e) => e.parecer === 'NaoApta').length },
        ]}
        valor={filtro}
        aoMudar={setFiltro}
      />
      <Card>
        <DataTable
          aria-label="Empresas terceirizadas cadastradas"
          colunas={colunas}
          linhas={empresasFiltradas}
          chaveLinha={(e) => e.id}
          carregando={carregandoLista}
          aoClicarLinha={(e) => navigate(`/terceirizados/empresas/${e.id}`)}
          vazio={{
            titulo: 'Nenhuma empresa terceirizada cadastrada ainda',
            acao: { rotulo: 'Cadastrar empresa', aoClicar: () => setPainelAberto(true) },
          }}
          acoesLinha={(e) => (
            <>
              <Button size="small" icon={<Sparkle24Regular />} onClick={(ev) => { ev.stopPropagation(); abrirParecer(e, e.parecer === 'NaoAnalisada'); }}>
                {e.parecer === 'NaoAnalisada' ? 'Analisar' : 'Parecer'}
              </Button>
              <BotaoAcao
                tom="ver"
                icon={<Eye24Regular />}
                onClick={() => navigate(`/terceirizados/empresas/${e.id}`)}
                aria-label="Ver detalhes"
              />
              {souAdmin && (
                <BotaoAcao tom="excluir" icon={<Delete24Regular />} onClick={() => excluir(e.id)} aria-label="Inativar" />
              )}
            </>
          )}
        />
      </Card>
    </div>
  );
}
