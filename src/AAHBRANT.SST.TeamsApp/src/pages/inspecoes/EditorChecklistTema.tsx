import { useEffect, useState } from 'react';
import { BotaoAcao, Button, FeedbackInline, FormRodape, FormSection, Input, Legenda, PainelCriacaoInline, useConfirmar } from '@ui';
import { Add24Regular, ArrowDown24Regular, ArrowUp24Regular, Delete24Regular } from '@fluentui/react-icons';
import { api, type ChecklistModeloDetalhe, type NovoChecklistModeloItem } from '../../lib/api';
import { useSucessoToast } from '../../hooks/useSucessoToast';

type Linha = NovoChecklistModeloItem & { chave: number };

function mensagem(e: unknown, padrao: string) {
  return e instanceof Error ? e.message : padrao;
}

// Edição do checklist dentro do tema (23/12/2026). Checklist aprovado: salvar cria nova versão e as inspeções já
// abertas continuam com a anterior. Aguardando aprovação: salva o rascunho até alguém aprovar.
export function EditorChecklistTema({ checklistId, aoAlterado, aoFechar }: {
  checklistId: string;
  aoAlterado: () => void;
  aoFechar: () => void;
}) {
  const sucessoToast = useSucessoToast();
  const { confirmar, dialogElement } = useConfirmar();
  const [detalhe, setDetalhe] = useState<ChecklistModeloDetalhe | null>(null);
  const [linhas, setLinhas] = useState<Linha[]>([]);
  const [erro, setErro] = useState<string | null>(null);
  const [salvando, setSalvando] = useState(false);

  useEffect(() => {
    let ativo = true;
    api.checklistModelos
      .obterDetalhe(checklistId)
      .then((d) => {
        if (!ativo) return;
        setDetalhe(d);
        const itens = d.itens.map((i, chave) => ({
          chave, descricao: i.descricao, secao: i.secao ?? '',
          exigeFotografia: i.exigeFotografia, exigeResponsavel: i.exigeResponsavel, exigePrazo: i.exigePrazo,
        }));
        setLinhas(itens.length > 0 ? itens : [linhaVazia(0, '')]);
      })
      .catch((e) => ativo && setErro(mensagem(e, 'Falha ao carregar o checklist.')));
    return () => {
      ativo = false;
    };
  }, [checklistId]);

  function linhaVazia(chave: number, secao: string): Linha {
    return { chave, descricao: '', secao, exigeFotografia: false, exigeResponsavel: false, exigePrazo: false };
  }

  function mudar(chave: number, dados: Partial<Linha>) {
    setLinhas((atual) => atual.map((l) => (l.chave === chave ? { ...l, ...dados } : l)));
  }

  function mover(indice: number, passo: number) {
    setLinhas((atual) => {
      const novo = [...atual];
      [novo[indice], novo[indice + passo]] = [novo[indice + passo], novo[indice]];
      return novo;
    });
  }

  function adicionar() {
    setLinhas((atual) => [...atual, linhaVazia(Math.max(-1, ...atual.map((l) => l.chave)) + 1, atual[atual.length - 1]?.secao ?? '')]);
  }

  async function salvar(aprovar: boolean) {
    const itens = linhas
      .filter((l) => l.descricao.trim())
      .map(({ chave: _chave, ...l }) => ({ ...l, descricao: l.descricao.trim(), secao: l.secao?.trim() || null }));
    if (itens.length === 0) return setErro('Adicione ao menos um item ao checklist.');
    if (aprovar) {
      const ok = await confirmar({
        titulo: 'Aprovar checklist',
        mensagem: `Aprovar o checklist com ${itens.length} ${itens.length === 1 ? 'item' : 'itens'}? Ele passa a valer nas próximas inspeções.`,
        rotuloConfirmar: 'Aprovar',
        tom: 'neutro',
      });
      if (!ok) return;
    }
    try {
      setSalvando(true);
      setErro(null);
      const { id } = await api.checklistModelos.novaVersao(checklistId, itens);
      if (aprovar) await api.checklistModelos.aprovar(id);
      sucessoToast(aprovar ? 'Checklist aprovado.' : pendente ? 'Rascunho salvo.' : 'Nova versão do checklist salva.');
      if (!pendente || aprovar) aoFechar();
      aoAlterado();
    } catch (e) {
      setErro(mensagem(e, 'Não foi possível salvar o checklist.'));
    } finally {
      setSalvando(false);
    }
  }

  const modelo = detalhe?.checklistModelo;
  const pendente = !!modelo?.aguardandoAprovacao;

  return (
    <PainelCriacaoInline aberto titulo={modelo ? modelo.nome : 'Checklist'}>
      {dialogElement}
      <FormSection titulo="Itens do checklist" numero={1} primeira>
        {erro && <FeedbackInline tom="erro" aoFechar={() => setErro(null)}>{erro}</FeedbackInline>}
        {modelo && (
          <Legenda>
            {modelo.interCement ? 'Vale só para as obras que seguem a InterCement.' : 'Vale para todas as obras que usam este modelo.'}{' '}
            {pendente
              ? 'Escreva cada item como afirmação (ex.: "Cabo sem emendas") e aprove quando estiver revisado.'
              : `Versão ${modelo.versao}. Ao salvar, nasce uma nova versão; inspeções já abertas continuam com a atual.`}
            {modelo.aprovadoEm && ` Aprovado em ${new Date(modelo.aprovadoEm).toLocaleDateString('pt-BR')}${modelo.aprovadoPorNome ? ` por ${modelo.aprovadoPorNome}` : ''}.`}
          </Legenda>
        )}
        {!detalhe && !erro && <Legenda>Carregando checklist…</Legenda>}
        <div style={{ display: 'flex', flexDirection: 'column', gap: 10, marginTop: 12 }}>
          {linhas.map((l, i) => (
            <div key={l.chave} style={{ display: 'flex', flexWrap: 'wrap', gap: 8, alignItems: 'center' }}>
              <Input
                style={{ flex: '1 1 160px' }}
                value={l.secao ?? ''}
                maxLength={150}
                placeholder="Seção (opcional)"
                aria-label={`Seção do item ${i + 1}`}
                onChange={(_, d) => mudar(l.chave, { secao: d.value })}
              />
              <Input
                style={{ flex: '4 1 280px' }}
                value={l.descricao}
                maxLength={500}
                placeholder={`Item ${i + 1}`}
                aria-label={`Item ${i + 1}`}
                onChange={(_, d) => mudar(l.chave, { descricao: d.value })}
              />
              <div style={{ display: 'flex', gap: 4 }}>
                <BotaoAcao tom="ver" icon={<ArrowUp24Regular />} disabled={i === 0} onClick={() => mover(i, -1)} aria-label={`Subir item ${i + 1}`} />
                <BotaoAcao tom="ver" icon={<ArrowDown24Regular />} disabled={i === linhas.length - 1} onClick={() => mover(i, 1)} aria-label={`Descer item ${i + 1}`} />
                <BotaoAcao tom="excluir" icon={<Delete24Regular />} disabled={linhas.length === 1} onClick={() => setLinhas((a) => a.filter((x) => x.chave !== l.chave))} aria-label={`Remover item ${i + 1}`} />
              </div>
            </div>
          ))}
          {detalhe && (
            <div>
              <Button icon={<Add24Regular />} onClick={adicionar}>Adicionar item</Button>
            </div>
          )}
        </div>
        <FormRodape>
          <Button onClick={aoFechar}>Cancelar</Button>
          <Button appearance={pendente ? 'secondary' : 'primary'} disabled={salvando || !detalhe} onClick={() => void salvar(false)}>
            {pendente ? 'Salvar rascunho' : 'Salvar nova versão'}
          </Button>
          {pendente && (
            <Button appearance="primary" disabled={salvando} onClick={() => void salvar(true)}>Salvar e aprovar</Button>
          )}
        </FormRodape>
      </FormSection>
    </PainelCriacaoInline>
  );
}
