import { Abas, DashboardTopo, useAbaNaUrl } from '@ui';
import { TipoOcorrencia } from '../../lib/api';
import { AcidentesPage } from '../acidentes/AcidentesPage';
import { NaoConformidadesPage } from '../naoconformidades/NaoConformidadesPage';
import { OcorrenciasDashboardTab } from './dashboard/OcorrenciasDashboardTab';

type SecaoOcorrencias = 'acidentes' | 'registro-ocorrencia' | 'nao-conformidades';

const SECOES_VALIDAS: SecaoOcorrencias[] = ['acidentes', 'registro-ocorrencia', 'nao-conformidades'];

// Item "Ocorrências" da sidebar (pedido do usuário, 02/09, réplica de mockup, com fusão pedida em
// 03/09): Acidentes/Incidentes/Quase-acidentes eram 3 abas separadas apontando pra mesma tela
// (AcidentesPage, filtrada por Tipo) — o usuário achou confuso ter 3 abas idênticas e pediu pra
// juntar numa aba só. AcidentesPage já suporta isso nativamente: sem `tipoFixo`, ela mostra um
// filtro de Tipo e a coluna Tipo na tabela (era o comportamento de antes de 02/09, quando só existia
// essa aba única). O valor da seção continua "acidentes" (não "ocorrencias") pra não quebrar os
// redirecionamentos legados /acidentes e /melhoria/acidentes em App.tsx.
// Onda 2 Task 21 (camada ui/, conversão 7): TabList/usePillTabStyles → Abas nivel="pilar" +
// useAbaNaUrl('secao', ...), mesma casca já aplicada em GestaoSstPage.tsx/OperacaoPage.tsx.
export function OcorrenciasPage() {
  const [secao, setSecao] = useAbaNaUrl<SecaoOcorrencias>('secao', SECOES_VALIDAS, 'acidentes');

  return (
    <div>
      <DashboardTopo>
        <OcorrenciasDashboardTab />
      </DashboardTopo>

      <Abas
        nivel="pilar"
        valor={secao}
        aoMudar={setSecao}
        aria-label="Seções de Ocorrências"
        abas={[
          { valor: 'acidentes', rotulo: 'Acidentes / Incidentes / Quase-acidentes' },
          // 08/12/2026: fato fora da obra, nas proximidades, sem vínculo nem responsabilidade da obra.
          { valor: 'registro-ocorrencia', rotulo: 'Relatório de Registro de Ocorrência' },
          { valor: 'nao-conformidades', rotulo: 'Não conformidades' },
        ]}
      />

      {secao === 'acidentes' && <AcidentesPage />}
      {secao === 'registro-ocorrencia' && <AcidentesPage key="registro" tipoFixo={TipoOcorrencia.RegistroOcorrencia} />}
      {secao === 'nao-conformidades' && <NaoConformidadesPage mostrarTitulo={false} />}
    </div>
  );
}
