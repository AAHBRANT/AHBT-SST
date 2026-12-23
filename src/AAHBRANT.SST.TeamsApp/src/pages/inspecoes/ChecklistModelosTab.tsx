import { useEffect, useState } from 'react';
import {
  BotaoAcao,
  Button,
  Card,
  Campo,
  Checkbox,
  DataTable,
  Field,
  FeedbackInline,
  FormGrid,
  FormRodape,
  FormSection,
  Input,
  PageHeader,
  PainelCriacaoInline,
  Select,
  StatusChip,
  useConfirmar,
  type Coluna,
} from '@ui';
import { Add24Regular, ArrowSync24Regular, Delete24Regular } from '@fluentui/react-icons';
import {
  api,
  tipoInspecaoLabel,
  tipoVeiculoLabel,
  TipoInspecao,
  type ChecklistModelo,
  type NovoChecklistModeloItem,
} from '../../lib/api';
import { useSucessoToast } from '../../hooks/useSucessoToast';
import { useSouAdministrador } from '../../lib/UsuarioLogadoContext';

const itemVazio: NovoChecklistModeloItem = {
  descricao: '',
  secao: '',
  exigeFotografia: false,
  exigeResponsavel: false,
  exigePrazo: false,
};

// Onda 2 Task 10 (camada ui/): o formulário de criação/nova versão (mais os itens que ele acumula
// antes de salvar) empurrava a lista pra baixo — mesmo golden rule já aplicado em
// TrabalhadoresTab.tsx/AprsTab.tsx (spec §4.2). Onda A do spec de formulário inline (2026-09-11): o
// PainelLateral saiu — mesmo padrão de AtividadesTab.tsx/InspecoesTab.tsx. Agora é um
// PainelCriacaoInline, que cresce acima da lista em vez de cobrir a tela com uma gaveta. Erro do
// painel é estado PRÓPRIO (erroPainel), nunca o erro de nível de página.
export function ChecklistModelosTab() {
  const [checklists, setChecklists] = useState<ChecklistModelo[]>([]);
  const [nome, setNome] = useState('');
  const [tipoInspecao, setTipoInspecao] = useState<number>(1);
  // Só usado quando o tipo de inspeção é Veículo: cada tipo de veículo tem o seu checklist.
  const [tipoVeiculo, setTipoVeiculo] = useState<number | null>(null);
  const [itens, setItens] = useState<NovoChecklistModeloItem[]>([]);
  const [itemAtual, setItemAtual] = useState<NovoChecklistModeloItem>(itemVazio);
  const [versionandoId, setVersionandoId] = useState<string | null>(null);
  const [erro, setErro] = useState<string | null>(null);
  const [erroPainel, setErroPainel] = useState<string | null>(null);
  const [carregando, setCarregando] = useState(false);
  const [carregandoLista, setCarregandoLista] = useState(true);
  const [painelAberto, setPainelAberto] = useState(false);
  const souAdministrador = useSouAdministrador();
  const { confirmar, dialogElement } = useConfirmar();
  const sucessoToast = useSucessoToast();

  async function carregar() {
    try {
      setErro(null);
      setChecklists(await api.checklistModelos.listar());
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Falha ao carregar checklists.');
    } finally {
      setCarregandoLista(false);
    }
  }

  useEffect(() => {
    carregar();
  }, []);

  function adicionarItem() {
    if (!itemAtual.descricao.trim()) return;
    setItens((atual) => [...atual, { ...itemAtual, secao: itemAtual.secao?.trim() || undefined }]);
    setItemAtual(itemVazio);
  }

  function removerItem(indice: number) {
    setItens((atual) => atual.filter((_, i) => i !== indice));
  }

  // Todo caminho de fechar o painel limpa o formulário e o erro dele — senão reabrir mostra
  // rascunho e mensagem de uma tentativa anterior (regra dos 3 pilotos).
  function fecharPainel() {
    setPainelAberto(false);
    setErroPainel(null);
    setNome('');
    setTipoInspecao(1);
    setTipoVeiculo(null);
    setItens([]);
    setItemAtual(itemVazio);
    setVersionandoId(null);
  }

  async function iniciarNovaVersao(checklist: ChecklistModelo) {
    try {
      setErro(null);
      const detalhe = await api.checklistModelos.obterDetalhe(checklist.id);
      setVersionandoId(checklist.id);
      setNome(detalhe.checklistModelo.nome);
      setTipoInspecao(detalhe.checklistModelo.tipoInspecao);
      setTipoVeiculo(detalhe.checklistModelo.tipoVeiculo ?? null);
      setItens(
        detalhe.itens.map((i) => ({
          descricao: i.descricao,
          secao: i.secao ?? '',
          exigeFotografia: i.exigeFotografia,
          exigeResponsavel: i.exigeResponsavel,
          exigePrazo: i.exigePrazo,
        })),
      );
      setPainelAberto(true);
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Falha ao carregar checklist para nova versão.');
    }
  }

  async function salvar() {
    if (itens.length === 0) {
      setErroPainel('Adicione ao menos um item ao checklist.');
      return;
    }
    try {
      setCarregando(true);
      setErroPainel(null);
      if (versionandoId) {
        await api.checklistModelos.novaVersao(versionandoId, itens);
        fecharPainel();
        await carregar();
        sucessoToast('Nova versão do checklist criada com sucesso.');
      } else {
        if (!nome.trim()) {
          setErroPainel('Informe o nome do checklist.');
          setCarregando(false);
          return;
        }
        if (tipoInspecao === TipoInspecao.Veiculo && !tipoVeiculo) {
          setErroPainel('Informe o tipo de veículo do checklist.');
          setCarregando(false);
          return;
        }
        await api.checklistModelos.criar({
          nome,
          tipoInspecao,
          tipoVeiculo: tipoInspecao === TipoInspecao.Veiculo ? tipoVeiculo : null,
          itens,
        });
        fecharPainel();
        await carregar();
        sucessoToast('Checklist criado com sucesso.');
      }
    } catch (e) {
      setErroPainel(e instanceof Error ? e.message : 'Falha ao salvar checklist.');
    } finally {
      setCarregando(false);
    }
  }

  async function excluir(id: string) {
    if (!(await confirmar('Excluir este modelo de checklist? Essa ação não pode ser desfeita.'))) return;
    try {
      await api.checklistModelos.excluir(id);
      await carregar();
      sucessoToast('Checklist excluído com sucesso.');
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Falha ao excluir checklist.');
    }
  }

  const colunasItens: Coluna<NovoChecklistModeloItem & { indice: number }>[] = [
    { chave: 'secao', rotulo: 'Seção', render: (i) => i.secao || '—' },
    { chave: 'descricao', rotulo: 'Descrição' },
    { chave: 'exigeFotografia', rotulo: 'Foto', render: (i) => (i.exigeFotografia ? 'Sim' : '—') },
    { chave: 'exigeResponsavel', rotulo: 'Responsável', render: (i) => (i.exigeResponsavel ? 'Sim' : '—') },
    { chave: 'exigePrazo', rotulo: 'Prazo', render: (i) => (i.exigePrazo ? 'Sim' : '—') },
  ];

  const colunasChecklists: Coluna<ChecklistModelo>[] = [
    { chave: 'nome', rotulo: 'Nome' },
    {
      chave: 'tipo',
      rotulo: 'Tipo',
      render: (c) =>
        c.tipoVeiculo
          ? `${tipoInspecaoLabel[c.tipoInspecao]} — ${tipoVeiculoLabel[c.tipoVeiculo]}`
          : tipoInspecaoLabel[c.tipoInspecao],
    },
    { chave: 'versao', rotulo: 'Versão', render: (c) => <StatusChip tom="neutro">v{c.versao}</StatusChip> },
    { chave: 'quantidadeItens', rotulo: 'Itens' },
    { chave: 'aprovacao', rotulo: 'Situação', render: (c) => (c.aguardandoAprovacao ? <StatusChip tom="atencao">Aguardando aprovação</StatusChip> : '—') },
  ];

  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: 16 }}>
      {dialogElement}
      <PageHeader
        titulo="Catálogo de inspeções"
        acoes={
          <Button
            appearance="primary"
            icon={<Add24Regular />}
            onClick={() => (painelAberto ? fecharPainel() : setPainelAberto(true))}
            aria-expanded={painelAberto}
            aria-controls="painel-novo-checklist"
          >
            {painelAberto ? 'Fechar' : 'Novo checklist'}
          </Button>
        }
      />

      {erro && (
        <FeedbackInline tom="erro" aoFechar={() => setErro(null)}>
          {erro}
        </FeedbackInline>
      )}

      <div id="painel-novo-checklist">
        <PainelCriacaoInline aberto={painelAberto} titulo={versionandoId ? `Nova versão de "${nome}"` : 'Novo checklist'}>
          <FormSection titulo="Dados do checklist" numero={1} primeira>
            {erroPainel && (
              <FeedbackInline tom="erro" aoFechar={() => setErroPainel(null)}>
                {erroPainel}
              </FeedbackInline>
            )}
            <FormGrid>
              <Campo span={6}>
                <Field label="Nome do checklist">
                  <Input value={nome} onChange={(_, d) => setNome(d.value)} disabled={!!versionandoId} />
                </Field>
              </Campo>
              <Campo span={6}>
                <Field label="Tipo de inspeção">
                  <Select
                    value={String(tipoInspecao)}
                    onChange={(_, d) => {
                      setTipoInspecao(Number(d.value));
                      setTipoVeiculo(null);
                    }}
                    disabled={!!versionandoId}
                  >
                    {Object.entries(tipoInspecaoLabel).filter(([valor]) => Number(valor) !== TipoInspecao.Tema).map(([valor, rotulo]) => (
                      <option key={valor} value={valor}>
                        {rotulo}
                      </option>
                    ))}
                  </Select>
                </Field>
              </Campo>
              {tipoInspecao === TipoInspecao.Veiculo && (
                <Campo span={6}>
                  <Field label="Tipo de veículo">
                    <Select
                      value={tipoVeiculo ? String(tipoVeiculo) : ''}
                      onChange={(_, d) => setTipoVeiculo(d.value ? Number(d.value) : null)}
                      disabled={!!versionandoId}
                    >
                      <option value="">Selecione</option>
                      {Object.entries(tipoVeiculoLabel).map(([valor, rotulo]) => (
                        <option key={valor} value={valor}>
                          {rotulo}
                        </option>
                      ))}
                    </Select>
                  </Field>
                </Campo>
              )}
            </FormGrid>
          </FormSection>

          <FormSection titulo="Itens do checklist" numero={2}>
            <FormGrid>
              <Campo span={4}>
                <Field label="Seção (opcional)">
                  <Input
                    value={itemAtual.secao ?? ''}
                    onChange={(_, d) => setItemAtual({ ...itemAtual, secao: d.value })}
                    placeholder="Ex.: Dormitórios"
                  />
                </Field>
              </Campo>
              <Campo span={8}>
                <Field label="Descrição do item">
                  <Input
                    value={itemAtual.descricao}
                    onChange={(_, d) => setItemAtual({ ...itemAtual, descricao: d.value })}
                  />
                </Field>
              </Campo>
              <Campo span={2}>
                <Checkbox
                  label="Exige fotografia"
                  checked={itemAtual.exigeFotografia}
                  onChange={(_, d) => setItemAtual({ ...itemAtual, exigeFotografia: !!d.checked })}
                />
              </Campo>
              <Campo span={2}>
                <Checkbox
                  label="Exige responsável"
                  checked={itemAtual.exigeResponsavel}
                  onChange={(_, d) => setItemAtual({ ...itemAtual, exigeResponsavel: !!d.checked })}
                />
              </Campo>
              <Campo span={2}>
                <Checkbox
                  label="Exige prazo"
                  checked={itemAtual.exigePrazo}
                  onChange={(_, d) => setItemAtual({ ...itemAtual, exigePrazo: !!d.checked })}
                />
              </Campo>
            </FormGrid>

            <div style={{ display: 'flex', justifyContent: 'flex-end', marginBottom: 12 }}>
              <Button appearance="secondary" icon={<Add24Regular />} onClick={adicionarItem}>
                Adicionar item à lista
              </Button>
            </div>

            <DataTable
              aria-label="Itens adicionados a este checklist"
              colunas={colunasItens}
              linhas={itens.map((item, indice) => ({ ...item, indice }))}
              chaveLinha={(i) => String(i.indice)}
              vazio={{ titulo: 'Nenhum item adicionado ainda.' }}
              densidade="compacta"
              acoesLinha={(i) => (
                <BotaoAcao
                  tom="excluir"
                  icon={<Delete24Regular />}
                  onClick={() => removerItem(i.indice)}
                  aria-label="Remover item"
                />
              )}
            />
            <FormRodape>
              <Button onClick={fecharPainel}>Cancelar</Button>
              <Button appearance="primary" onClick={salvar} disabled={carregando}>
                {versionandoId ? 'Salvar nova versão' : 'Criar checklist'}
              </Button>
            </FormRodape>
          </FormSection>
        </PainelCriacaoInline>
      </div>

      <Card>
        <DataTable
          aria-label="Catálogo de inspeções"
          colunas={colunasChecklists}
          linhas={checklists}
          chaveLinha={(c) => c.id}
          carregando={carregandoLista}
          vazio={{
            titulo: 'Nenhum checklist cadastrado ainda.',
            descricao: 'Cadastre o primeiro checklist para começar.',
            acao: { rotulo: 'Novo checklist', aoClicar: () => setPainelAberto(true) },
          }}
          acoesLinha={(c) => (
            <div style={{ display: 'flex', gap: 6 }}>
              <BotaoAcao
                tom="ver"
                icon={<ArrowSync24Regular />}
                onClick={(evento) => {
                  evento.stopPropagation();
                  iniciarNovaVersao(c);
                }}
                aria-label="Nova versão"
              />
              {souAdministrador && (
                <BotaoAcao
                  tom="excluir"
                  icon={<Delete24Regular />}
                  onClick={(evento) => {
                    evento.stopPropagation();
                    excluir(c.id);
                  }}
                  aria-label="Excluir"
                />
              )}
            </div>
          )}
        />
      </Card>
    </div>
  );
}
