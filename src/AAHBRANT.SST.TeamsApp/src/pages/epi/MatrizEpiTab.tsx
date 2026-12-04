import { useEffect, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import {
  Button,
  Card,
  PageHeader,
  DataTable,
  ChipCheckboxGroup,
  FeedbackInline,
  Text,
  useConfirmar,
  type Coluna,
} from '@ui';
import { api, type CatalogoEpi, type Funcao } from '../../lib/api';
import { useFiltroObra } from '../../lib/ObraAtivaContext';
import { CapacetesSugeridosPainel } from '../../components/CapacetesSugeridosPainel';

// Matriz de EPI por função: define quais EPIs são obrigatórios para cada função (filtra o seletor de
// EPI em Entregas). Piloto 3 da camada ui/ (spec §5.1, template §4.5): mantém expandir-linha, que o
// usuário conhece, com salvar único no header em vez de um botão por linha. Como o salvar deixa de
// ficar dentro da linha, sair de uma função com edição pendente passa a pedir confirmação — antes o
// descarte era silencioso, mas o botão estava à vista logo abaixo dos chips.
export function MatrizEpiTab() {
  const navigate = useNavigate();
  const { confirmar, dialogElement } = useConfirmar();
  // Matriz por obra (04/11/2026): vale a da obra ativa; enquanto ela não tem a própria, aparece a antiga e, ao salvar, vira a dela.
  const [obraId] = useFiltroObra();
  const [funcoes, setFuncoes] = useState<Funcao[]>([]);
  const [episCatalogo, setEpisCatalogo] = useState<CatalogoEpi[]>([]);
  const [erro, setErro] = useState<string | null>(null);
  const [carregando, setCarregando] = useState(true);
  const [expandidoId, setExpandidoId] = useState<string | null>(null);
  const [vinculosSelecionados, setVinculosSelecionados] = useState<string[]>([]);
  const [vinculosOriginais, setVinculosOriginais] = useState<string[]>([]);
  const [salvando, setSalvando] = useState(false);

  async function carregar() {
    try {
      setErro(null);
      setCarregando(true);
      const [listaFuncoes, listaEpis] = await Promise.all([api.funcoes.listar(), api.catalogosEpi.listar(obraId || undefined)]);
      setFuncoes(listaFuncoes);
      setEpisCatalogo(listaEpis);
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Falha ao carregar funções.');
    } finally {
      setCarregando(false);
    }
  }

  useEffect(() => {
    carregar();
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [obraId]);

  const alterado =
    expandidoId !== null &&
    (vinculosSelecionados.length !== vinculosOriginais.length ||
      vinculosSelecionados.some((id) => !vinculosOriginais.includes(id)));

  async function alternarExpansao(funcao: Funcao) {
    if (alterado) {
      const descartou = await confirmar({
        titulo: 'Descartar alterações?',
        mensagem: 'Os EPIs marcados nesta função ainda não foram salvos. Sair agora descarta as alterações.',
        rotuloConfirmar: 'Descartar',
        tom: 'destrutivo',
      });
      if (!descartou) return;
      // Descarte confirmado: fecha a linha atual antes de buscar a próxima. Se o carregamento
      // seguinte falhar, a linha antiga não fica aberta com o rascunho que o usuário já mandou
      // jogar fora — senão "Salvar alterações" continuaria habilitado gravando justamente o que
      // foi descartado.
      setExpandidoId(null);
    }
    if (expandidoId === funcao.id) {
      setExpandidoId(null);
      return;
    }
    try {
      setErro(null);
      const vinculados = await api.funcoes.listarEpis(funcao.id, obraId || undefined);
      const ids = vinculados.map((e) => e.id);
      setVinculosSelecionados(ids);
      setVinculosOriginais(ids);
      setExpandidoId(funcao.id);
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Falha ao carregar matriz de EPI da função.');
    }
  }

  async function salvar() {
    if (!expandidoId) return;
    try {
      setSalvando(true);
      setErro(null);
      await api.funcoes.definirEpis(expandidoId, vinculosSelecionados, obraId || undefined);
      setVinculosOriginais(vinculosSelecionados);
      setExpandidoId(null);
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Falha ao salvar matriz de EPI.');
    } finally {
      setSalvando(false);
    }
  }

  const colunas: Coluna<Funcao>[] = [
    { chave: 'nome', rotulo: 'Função' },
    { chave: 'cboCodigo', rotulo: 'CBO', largura: '110px' },
    { chave: 'descricao', rotulo: 'Descrição' },
  ];

  return (
    <div>
      <PageHeader
        titulo="Matriz de EPI por função"
        subtitulo="Clique numa função para editar os EPIs obrigatórios. Funções são cadastradas em Pessoas → Funções."
        acoes={
          <Button appearance="primary" onClick={salvar} disabled={!alterado || salvando}>
            {salvando ? 'Salvando…' : 'Salvar alterações'}
          </Button>
        }
      />
      {erro && (
        <FeedbackInline tom="erro" aoFechar={() => setErro(null)}>
          {erro}
        </FeedbackInline>
      )}
      {obraId && (
        <CapacetesSugeridosPainel
          obraId={obraId}
          aoAprovar={() => {
            // A matriz da função aberta pode ter ganhado o capacete: fecha a linha para recarregar ao abrir de novo.
            if (!alterado) setExpandidoId(null);
          }}
        />
      )}
      <Card densidade="compacta">
        <DataTable
          aria-label="Funções e seus EPIs"
          densidade="compacta"
          colunas={colunas}
          linhas={funcoes}
          chaveLinha={(f) => f.id}
          carregando={carregando}
          vazio={{
            titulo: 'Nenhuma função cadastrada',
            descricao: 'Cadastre funções em Pessoas → Funções para montar a matriz.',
            acao: { rotulo: 'Gerenciar funções', aoClicar: () => navigate('/pessoas?aba=funcoes') },
          }}
          aoClicarLinha={alternarExpansao}
          expansivel={{
            aberta: (f) => f.id === expandidoId,
            render: (f) => (
              <>
                <Text weight="semibold">Matriz de EPI — {f.nome}</Text>
                {episCatalogo.length === 0 ? (
                  <Text>Nenhum EPI cadastrado no catálogo ainda.</Text>
                ) : (
                  <ChipCheckboxGroup
                    aria-label="EPIs obrigatórios"
                    opcoes={episCatalogo.map((e) => ({
                      id: e.id,
                      rotulo: e.fabricante ? `${e.nome} (${e.fabricante})` : e.nome,
                    }))}
                    selecionados={vinculosSelecionados}
                    aoMudar={setVinculosSelecionados}
                  />
                )}
              </>
            ),
          }}
        />
      </Card>
      {dialogElement}
    </div>
  );
}
