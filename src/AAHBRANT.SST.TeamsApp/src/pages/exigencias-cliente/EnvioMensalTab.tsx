import { useState } from 'react';
import { Button, Campo, Card, DataTable, Field, FormGrid, FormRodape, FormSection, PainelCriacaoInline, StatusChip, Textarea, type Coluna } from '@ui';
import { useSucessoToast } from '../../hooks/useSucessoToast';
import { usePodeNaObra } from '../../lib/UsuarioLogadoContext';
import { dataBr, exigenciasCliente, situacaoBancoDocLabel, type CompetenciaExigencia } from '../../lib/exigenciasCliente';
import { CamposBancoDoc } from './CamposBancoDoc';
import { ErroInline, useListaExigencia } from './comum';

const mesAno = (c: CompetenciaExigencia) => `${String(c.mes).padStart(2, '0')}/${c.ano}`;

export function EnvioMensalTab({ obraId }: { obraId: string }) {
  const { itens, carregando, erro, setErro, recarregar } = useListaExigencia(obraId, exigenciasCliente.competencias);
  const [edicao, setEdicao] = useState<CompetenciaExigencia | null>(null);
  const [salvando, setSalvando] = useState(false);
  const [erroPainel, setErroPainel] = useState<string | null>(null);
  const pode = usePodeNaObra()('nc:editar', obraId);
  const sucesso = useSucessoToast();

  async function salvar() {
    if (!edicao) return;
    try {
      setSalvando(true);
      setErroPainel(null);
      await exigenciasCliente.atualizarCompetencia(obraId, edicao.ano, edicao.mes, {
        situacao: edicao.situacao,
        dataEnvio: edicao.dataEnvio || null,
        motivoReprovacao: edicao.motivoReprovacao || null,
        observacoes: edicao.observacoes || null,
      });
      await recarregar();
      setEdicao(null);
      sucesso('Envio mensal atualizado.');
    } catch (e) {
      setErroPainel(e instanceof Error ? e.message : 'Falha ao salvar.');
    } finally {
      setSalvando(false);
    }
  }

  const colunas: Coluna<CompetenciaExigencia>[] = [
    { chave: 'mes', rotulo: 'Mês', render: mesAno },
    { chave: 'prazo', rotulo: 'Prazo', render: (c) => `${dataBr(c.abertura).slice(0, 5)} a ${dataBr(c.prazo)}` },
    {
      chave: 'situacao', rotulo: 'Situação',
      render: (c) => <StatusChip tom={c.situacao === 3 ? 'ok' : c.situacao === 2 ? 'info' : c.situacao === 4 || c.diasAtraso > 0 ? 'alerta' : 'atencao'}>{situacaoBancoDocLabel[c.situacao]}</StatusChip>,
    },
    { chave: 'dataEnvio', rotulo: 'Enviado em', render: (c) => dataBr(c.dataEnvio) },
    { chave: 'atraso', rotulo: 'Atraso', render: (c) => (c.diasAtraso ? `${c.diasAtraso} dia(s)` : '—') },
    { chave: 'multa', rotulo: 'Multa estimada', render: (c) => (c.multaPercentual ? `${c.multaPercentual.toLocaleString('pt-BR')}% do valor mensal` : '—') },
    { chave: 'consequencia', rotulo: 'Consequência', render: (c) => c.consequencia ?? (c.enviadoAntesDaAbertura ? 'Enviado antes do dia 5: confirme se a BancoDoc aceitou' : '—') },
  ];

  return (
    <>
      <ErroInline erro={erro} aoFechar={() => setErro(null)} />
      <PainelCriacaoInline aberto={edicao !== null} titulo={edicao ? `Envio de ${mesAno(edicao)}` : ''}>
        {edicao && (
          <FormSection titulo="Situação do envio" numero={1} primeira>
            <ErroInline erro={erroPainel} aoFechar={() => setErroPainel(null)} />
            <FormGrid>
              <CamposBancoDoc
                valor={{ situacao: edicao.situacao, dataEnvio: edicao.dataEnvio?.slice(0, 10) ?? '', motivoReprovacao: edicao.motivoReprovacao ?? '' }}
                aoMudar={(v) => setEdicao({ ...edicao, ...v })}
              />
              <Campo span={12}>
                <Field label="Observações">
                  <Textarea value={edicao.observacoes ?? ''} maxLength={1000} onChange={(_, d) => setEdicao({ ...edicao, observacoes: d.value })} />
                </Field>
              </Campo>
            </FormGrid>
            <FormRodape info="Envio reprovado continua contando atraso até ser reenviado. Informe então a nova data.">
              <Button onClick={() => setEdicao(null)}>Cancelar</Button>
              <Button appearance="primary" disabled={salvando} onClick={salvar}>Salvar</Button>
            </FormRodape>
          </FormSection>
        )}
      </PainelCriacaoInline>
      <Card>
        <DataTable
          aria-label="Envio mensal ao BancoDoc"
          colunas={colunas}
          linhas={itens}
          chaveLinha={mesAno}
          carregando={carregando}
          aoClicarLinha={pode ? (c) => { setErroPainel(null); setEdicao(c); } : undefined}
          vazio={{ titulo: 'Nenhum mês a enviar ainda.', descricao: 'O primeiro mês aparece quando a exigência começa a valer.' }}
        />
      </Card>
    </>
  );
}
