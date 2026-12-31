import { useEffect, useState } from 'react';
import { Abas, Carregando, EstadoVazio, Field, PageHeader, Select, useAbaNaUrl } from '@ui';
import { api, type Obra } from '../../lib/api';
import { ErroInline } from './comum';
import { EnvioMensalTab } from './EnvioMensalTab';
import { DocumentosExigenciaTab } from './DocumentosExigenciaTab';
import { DesviosExigenciaTab } from './DesviosExigenciaTab';
import { PfacsTab } from './PfacsTab';
import { DireitoRecusaTab } from './DireitoRecusaTab';

type Aba = 'envio' | 'documentos' | 'desvios' | 'pfacs' | 'recusa';
const ABAS: Aba[] = ['envio', 'documentos', 'desvios', 'pfacs', 'recusa'];

export function ExigenciasClientePage() {
  const [obras, setObras] = useState<Obra[] | null>(null);
  const [erro, setErro] = useState<string | null>(null);
  const [obraId, setObraId] = useState('');
  const [aba, setAba] = useAbaNaUrl<Aba>('aba', ABAS, 'envio');

  useEffect(() => {
    api.obras.listar()
      .then((l) => {
        const ativas = l.filter((o) => o.exigenciasInterCementDesde);
        setObras(ativas);
        setObraId((atual) => atual || ativas[0]?.id || '');
      })
      .catch((e) => { setErro(e instanceof Error ? e.message : 'Falha ao carregar as obras.'); setObras([]); });
  }, []);

  if (!obras) return <Carregando />;
  const obra = obras.find((o) => o.id === obraId);

  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: 16 }}>
      <PageHeader
        titulo={obra ? `Exigências InterCement — ${obra.nome}` : 'Exigências InterCement'}
        subtitulo="Envio mensal ao BancoDoc, documentos com validade, desvios de SSMA, PFACS e Direito de Recusa do contrato."
        acoes={obras.length > 1 ? (
          <Field label="Obra">
            <Select value={obraId} onChange={(_, d) => setObraId(d.value)}>
              {obras.map((o) => <option key={o.id} value={o.id}>{o.nome}</option>)}
            </Select>
          </Field>
        ) : undefined}
      />
      <ErroInline erro={erro} aoFechar={() => setErro(null)} />
      {!obra ? (
        <EstadoVazio titulo="Nenhuma obra segue estas exigências." descricao="Ligue a opção em Administração › Obras › Editar." />
      ) : (
        <>
          <Abas
            nivel="interno"
            aria-label="Exigências da InterCement"
            valor={aba}
            aoMudar={setAba}
            abas={[
              { valor: 'envio', rotulo: 'Envio mensal' },
              { valor: 'documentos', rotulo: 'Documentos' },
              { valor: 'desvios', rotulo: 'Desvios' },
              { valor: 'pfacs', rotulo: 'PFACS' },
              { valor: 'recusa', rotulo: 'Direito de Recusa' },
            ]}
          />
          {aba === 'envio' && <EnvioMensalTab key={obra.id} obraId={obra.id} />}
          {aba === 'documentos' && <DocumentosExigenciaTab key={obra.id} obraId={obra.id} />}
          {aba === 'desvios' && <DesviosExigenciaTab key={obra.id} obraId={obra.id} />}
          {aba === 'pfacs' && <PfacsTab key={obra.id} obraId={obra.id} />}
          {aba === 'recusa' && <DireitoRecusaTab key={obra.id} obraId={obra.id} />}
        </>
      )}
    </div>
  );
}
