import { useCallback, useEffect, useState } from 'react';
import { useSearchParams } from 'react-router-dom';
import { Abas, PageHeader, useAbaNaUrl } from '@ui';
import { api, type ResumoCertificadosSemNumero } from '../../lib/api';
import { AvisoCertificadosSemNumero } from './AvisoCertificadosSemNumero';
import { CertificadosSemNumeroTab } from './CertificadosSemNumeroTab';
import { CursosTreinamentoTab } from '../pessoas/CursosTreinamentoTab';
import { MatrizTreinamentoTab } from '../pessoas/MatrizTreinamentoTab';
import { TurmasTab } from './TurmasTab';
import { IntegracoesTab } from './IntegracoesTab';
import { useIntegracaoHabilitada } from './useIntegracaoHabilitada';
import { CursosObrigatoriosObraTab } from './CursosObrigatoriosObraTab';
import { RegrasCursoObrigatorioTab } from './RegrasCursoObrigatorioTab';
import { useSouAdministrador } from '../../lib/UsuarioLogadoContext';

// 'certificados' saiu em 07/11/2026: certificado é dado de cada funcionário e fica no perfil (aba Treinamentos).
type AbaTreinamentos = 'turmas' | 'integracao' | 'obrigatorios' | 'sem-numero' | 'configuracoes';
type AbaConfiguracao = 'cursos' | 'regras' | 'matriz';

const ABAS: AbaTreinamentos[] = ['turmas', 'integracao', 'obrigatorios', 'sem-numero', 'configuracoes'];
const CONFIGURACOES: AbaConfiguracao[] = ['cursos', 'regras', 'matriz'];

// Item "Treinamentos" da sidebar (02/09): módulo próprio. Aba "Turmas" (04/09): turma com
// participantes pré-selecionados, presença biométrica e certificado individual automático.
// 07/11/2026: abas do dia a dia (Turmas, Certificados, Cursos obrigatórios) separadas da configuração
// feita de vez em quando (Catálogo de Cursos, Regras por NR e Matriz por Função), que foi para dentro
// de "Configurações". Links antigos (?aba=cursos|regras|matriz) abrem direto a sub-aba certa.
export function TreinamentosPage({ mostrarTitulo = true }: { mostrarTitulo?: boolean } = {}) {
  // Configurações (catálogo, regras por NR, matriz) só para o Admin (07/11/2026): vale para todas as obras.
  const souAdmin = useSouAdministrador();
  // A aba Integração só existe com Integracao:AtendimentoHabilitado ligada.
  const integracaoLigada = useIntegracaoHabilitada();
  const [searchParams, setSearchParams] = useSearchParams();
  const abaAntiga = searchParams.get('aba');
  // Sub-aba de Configurações fica na URL (?sub=), para o link sobreviver ao recarregar.
  const subNaUrl = searchParams.get('sub');
  const config: AbaConfiguracao = CONFIGURACOES.includes(subNaUrl as AbaConfiguracao) ? (subNaUrl as AbaConfiguracao) : 'cursos';
  const setConfig = (valor: AbaConfiguracao) =>
    setSearchParams(
      (p) => {
        const novo = new URLSearchParams(p);
        novo.set('sub', valor);
        return novo;
      },
      { replace: true },
    );

  useEffect(() => {
    if (CONFIGURACOES.includes(abaAntiga as AbaConfiguracao)) {
      setSearchParams(
        (p) => {
          const novo = new URLSearchParams(p);
          novo.set('aba', 'configuracoes');
          novo.set('sub', abaAntiga as string);
          return novo;
        },
        { replace: true },
      );
    }
  }, [abaAntiga, setSearchParams]);

  const [aba, setAba] = useAbaNaUrl<AbaTreinamentos>('aba', ABAS, 'turmas');

  // Certificados sem número (18/12/2026): aviso no topo e aba própria, que só aparece quando há o que resolver
  // (ou quando já se está nela).
  const [resumo, setResumo] = useState<ResumoCertificadosSemNumero | null>(null);
  const carregarResumo = useCallback(() => {
    api.treinamentos.resumoCertificadosSemNumero().then(setResumo).catch(() => setResumo(null));
  }, []);
  useEffect(carregarResumo, [carregarResumo]);
  const mostrarSemNumero = aba === 'sem-numero' || (resumo?.semNumero ?? 0) > 0;

  return (
    <div>
      {mostrarTitulo && <PageHeader titulo="Treinamentos" />}

      {aba !== 'sem-numero' && resumo && resumo.semNumero > 0 && (
        <AvisoCertificadosSemNumero
          resumo={resumo}
          aoVerLista={() => setAba('sem-numero')}
          aoLerComIa={() =>
            setSearchParams(
              (p) => {
                const novo = new URLSearchParams(p);
                novo.set('aba', 'sem-numero');
                novo.set('ler', '1');
                return novo;
              },
              { replace: false },
            )
          }
        />
      )}

      <Abas
        nivel={mostrarTitulo ? 'pilar' : 'modulo'}
        valor={aba}
        aoMudar={setAba}
        aria-label="Seções de Treinamentos"
        abas={[
          { valor: 'turmas', rotulo: 'Turmas' },
          ...(integracaoLigada ? [{ valor: 'integracao' as const, rotulo: 'Integração' }] : []),
          { valor: 'obrigatorios', rotulo: 'Cursos obrigatórios por obra' },
          ...(mostrarSemNumero
            ? [{ valor: 'sem-numero' as const, rotulo: `Certificados sem número${resumo?.semNumero ? ` (${resumo.semNumero})` : ''}` }]
            : []),
          ...(souAdmin ? [{ valor: 'configuracoes' as const, rotulo: 'Configurações' }] : []),
        ]}
      />

      {aba === 'turmas' && <TurmasTab />}
      {aba === 'integracao' && integracaoLigada && <IntegracoesTab />}
      {aba === 'obrigatorios' && <CursosObrigatoriosObraTab />}
      {aba === 'sem-numero' && <CertificadosSemNumeroTab aoMudarResumo={carregarResumo} />}
      {aba === 'configuracoes' && souAdmin && (
        <>
          <Abas
            nivel="interno"
            valor={config}
            aoMudar={setConfig}
            aria-label="Configurações de treinamento"
            abas={[
              { valor: 'cursos', rotulo: 'Catálogo de Cursos' },
              { valor: 'regras', rotulo: 'Regras por NR' },
              { valor: 'matriz', rotulo: 'Matriz por Função (obra sem PGR)' },
            ]}
          />
          {config === 'cursos' && <CursosTreinamentoTab />}
          {config === 'regras' && <RegrasCursoObrigatorioTab />}
          {config === 'matriz' && <MatrizTreinamentoTab />}
        </>
      )}
    </div>
  );
}
