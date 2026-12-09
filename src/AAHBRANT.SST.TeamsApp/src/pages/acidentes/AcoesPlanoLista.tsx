import { useMemo, useState, type ReactNode } from 'react';
import { Button } from '@fluentui/react-components';
import { type AcaoPlano, StatusAcaoPlano, prioridadeAcaoLabel, tipoAcaoPlanoLabel } from '../../lib/api';

// Visual das "Ações do plano" (mockup v3, 09/12/2026): indicadores, filtro e linhas em grade.
// Os botões de cada linha vêm do detalhe (renderAcoes), com a mesma regra de antes.

type Filtro = 'todas' | 'andamento' | 'concluidas';

const concluida = (a: AcaoPlano) => a.status === StatusAcaoPlano.Concluido || !!a.dataValidacao;

function hojeIso() {
  const d = new Date();
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
}
const foraDoPrazo = (a: AcaoPlano) => !concluida(a) && !!a.prazo && a.prazo.slice(0, 10) < hojeIso();
const dataBr = (iso?: string | null) => (iso ? `${iso.slice(8, 10)}/${iso.slice(5, 7)}/${iso.slice(0, 4)}` : '—');
const iniciais = (nome: string) => {
  const p = nome.trim().split(/\s+/);
  return ((p[0]?.[0] ?? '') + (p.length > 1 ? p[p.length - 1][0] : '')).toUpperCase();
};

const css = `
.apl-topo{padding:4px 0 18px;border-bottom:1px solid #e9e7ee}
.apl-kpis{display:grid;grid-template-columns:repeat(4,minmax(0,1fr)) minmax(0,2fr);gap:12px}
.apl-kpi{border:1px solid #e9e7ee;border-radius:10px;padding:10px 14px}
.apl-kpi .v{font-size:22px;font-weight:700;line-height:1}
.apl-kpi .k{font-size:11px;color:#6b6b73;text-transform:uppercase;letter-spacing:.5px;margin-top:6px}
.apl-kpi.ok .v{color:#0f8a4a}.apl-kpi.and .v{color:#c66a12}.apl-kpi.atr .v{color:#670000}
.apl-prog{border:1px solid #e9e7ee;border-radius:10px;padding:12px 14px;display:flex;flex-direction:column;justify-content:center}
.apl-prog .rot{display:flex;justify-content:space-between;font-size:12px;color:#6b6b73;margin-bottom:8px}
.apl-prog .rot b{color:#0f8a4a}
.apl-barra{height:8px;border-radius:99px;background:#eee;overflow:hidden}
.apl-barra i{display:block;height:100%;background:linear-gradient(90deg,#14a85d,#0f8a4a)}
.apl-filtros{display:flex;gap:6px;margin-top:16px;flex-wrap:wrap;align-items:center}
.apl-filtros .cont{opacity:.7;margin-left:4px}
.apl-cols,.apl-linha{display:grid;grid-template-columns:40px minmax(0,2.2fr) minmax(0,1fr) minmax(0,1.7fr) 170px;column-gap:20px}
.apl-cols{padding:12px 16px;background:#fbfaf8;border-bottom:1px solid #e9e7ee;font-size:11px;font-weight:600;color:#6b6b73;text-transform:uppercase;letter-spacing:.5px}
.apl-linha{padding:20px 16px;border-bottom:1px solid #e9e7ee;position:relative;align-items:start}
.apl-linha:last-child{border-bottom:0}
.apl-linha:hover{background:#fcfbf9}
.apl-linha::before{content:"";position:absolute;left:0;top:16px;bottom:16px;width:4px;border-radius:0 4px 4px 0}
.apl-linha.p1::before{background:#670000}.apl-linha.p2::before{background:#d9822b}
.apl-n{width:32px;height:32px;border-radius:8px;background:#f3f1f5;font-weight:700;font-size:13px;display:grid;place-items:center;color:#6b6b73}
.apl-chips{display:flex;gap:6px;flex-wrap:wrap;margin-bottom:8px}
.apl-chip{font-size:11px;font-weight:600;padding:3px 9px;border-radius:99px;white-space:nowrap;background:#eef0f4;color:#4a5363}
.apl-chip.tipo{background:#ebe9ad;color:#4a4500}.apl-chip.p1{background:#f7e3e3;color:#670000}.apl-chip.p2{background:#fcefe0;color:#9a5410}
.apl-desc{font-size:14px;font-weight:600;line-height:1.5;margin:0}
.apl-curta{display:-webkit-box;-webkit-line-clamp:3;-webkit-box-orient:vertical;overflow:hidden}
.apl-base{font-size:12px;color:#6b6b73;margin-top:6px;line-height:1.45}
.apl-mais{font:600 12px inherit;color:#15803d;background:none;border:0;padding:4px 0 0;cursor:pointer}
.apl-dado{margin-bottom:10px}
.apl-dado .k{font-size:11px;color:#6b6b73;text-transform:uppercase;letter-spacing:.4px;margin-bottom:3px}
.apl-dado .v{font-size:13px;font-weight:600}
.apl-dado .v.atr{color:#670000}
.apl-pessoa{display:flex;align-items:center;gap:8px}
.apl-av{width:26px;height:26px;flex:none;border-radius:50%;background:#670000;color:#fff;font-size:10px;font-weight:700;display:grid;place-items:center}
.apl-evid{border:1px solid #e9e7ee;border-radius:10px;padding:12px;display:grid;grid-template-columns:34px minmax(0,1fr) auto;gap:10px;align-items:start;background:#fff}
.apl-evid.sem-botao{grid-template-columns:34px minmax(0,1fr)}
.apl-ico{width:34px;height:34px;border-radius:8px;display:grid;place-items:center;font-size:10px;font-weight:700}
.apl-ico.insp{background:#f7e3e3;color:#670000}.apl-ico.dds{background:#ebe9ad;color:#4a4500}.apl-ico.reu{background:#eef0f4;color:#4a5363}
.apl-evid .t{font-size:11px;color:#6b6b73;text-transform:uppercase;letter-spacing:.4px}
.apl-evid .c{font-size:13px;font-weight:700;margin:2px 0;overflow-wrap:anywhere}
.apl-evid .d{font-size:12.5px;color:#3a3a40;line-height:1.5}
.apl-falta{font-size:12px;color:#c66a12;margin-top:8px}
.apl-status{display:flex;flex-direction:column;gap:8px;align-items:stretch}
.apl-status button{width:100%}
.apl-st{font-size:12px;font-weight:600;padding:6px 10px;border-radius:8px;text-align:center}
.apl-st small{display:block;font-weight:400;font-size:11px;opacity:.85}
.apl-st.ok{background:#e7f5ed;color:#0f8a4a}.apl-st.and{background:#fcefe0;color:#9a5410}.apl-st.atr{background:#f7e3e3;color:#670000}.apl-st.pend{background:#f3f1f5;color:#4a5363}
.apl-vazio{padding:28px 16px;text-align:center;color:#6b6b73;font-size:13px}
@media (max-width:1100px){
  .apl-kpis{grid-template-columns:repeat(2,minmax(0,1fr))}
  .apl-cols{display:none}
  .apl-linha{grid-template-columns:40px minmax(0,1fr);row-gap:14px}
  .apl-linha>*:not(.apl-n){grid-column:2}
}
`;

function TextoLongo({ texto, classe, rotulo }: { texto: string; classe: string; rotulo: string }) {
  const [aberto, setAberto] = useState(false);
  const longo = texto.length > 220;
  return (
    <>
      <div className={`${classe} ${longo && !aberto ? 'apl-curta' : ''}`}>{texto}</div>
      {longo && (
        <button type="button" className="apl-mais" onClick={() => setAberto(!aberto)}>
          {aberto ? 'Ver menos' : rotulo}
        </button>
      )}
    </>
  );
}

function Evidencia({ acao, aoAbrir }: { acao: AcaoPlano; aoAbrir: (a: AcaoPlano) => void }) {
  const ok = concluida(acao);
  if (acao.evidenciaResumo) {
    const dds = !!acao.evidenciaDdsId;
    return (
      <div className="apl-evid">
        <div className={`apl-ico ${dds ? 'dds' : 'insp'}`}>{dds ? 'DDS' : 'INSP'}</div>
        <div>
          <div className="t">{dds ? 'DDS' : 'Inspeção'}</div>
          <div className="c">{acao.evidenciaResumo}</div>
        </div>
        <Button appearance="subtle" size="small" onClick={() => aoAbrir(acao)}>
          Abrir
        </Button>
      </div>
    );
  }
  let titulo = 'Como se resolve';
  let texto: string;
  if (ok && acao.descricaoConclusao) {
    titulo = 'Relato da resolução';
    texto = `"${acao.descricaoConclusao}"`;
  } else if (acao.tipoResolucaoAutomatica) {
    texto = acao.resolucaoAutomatica ?? 'Conclui automaticamente.';
  } else if (ok) {
    texto = 'Concluída sem relato.';
  } else if (acao.tipoResolucao === 4) {
    texto = 'Tema agendado no DDS; conclui sozinha quando o DDS for encerrado com ele.';
  } else {
    texto = 'Conclui ao vincular a inspeção finalizada e assinada que comprova a ação.';
  }
  return (
    <div className="apl-evid sem-botao">
      <div className="apl-ico reu">{ok ? 'OK' : '···'}</div>
      <div>
        <div className="t">{titulo}</div>
        <TextoLongo texto={texto} classe="d" rotulo="Ver relato completo" />
        {ok && !acao.evidenciaInspecaoId && !acao.evidenciaDdsId && <div className="apl-falta">● Sem inspeção ou DDS vinculado</div>}
      </div>
    </div>
  );
}

function Situacao({ acao }: { acao: AcaoPlano }) {
  if (concluida(acao)) {
    const quem = acao.concluidoPorUsuarioNome ?? acao.validadoPorUsuarioNome;
    const quando = acao.dataConclusao ?? acao.dataValidacao;
    return (
      <div className="apl-st ok">
        Concluída
        {(quando || quem) && <small>{[quando ? `em ${dataBr(quando)}` : null, quem].filter(Boolean).join(' · ')}</small>}
      </div>
    );
  }
  if (foraDoPrazo(acao)) return <div className="apl-st atr">Fora do prazo<small>era {dataBr(acao.prazo)}</small></div>;
  if (acao.tipoResolucaoAutomatica)
    return (
      <div className="apl-st and">
        {acao.rotuloAguardando ?? 'Aguardando'}
        {acao.progressoResolucao && <small>{acao.progressoResolucao}</small>}
      </div>
    );
  if (acao.status === StatusAcaoPlano.EmAndamento) return <div className="apl-st and">Em andamento</div>;
  return <div className="apl-st pend">Pendente</div>;
}

export function AcoesPlanoLista({
  acoes,
  acaoTopo,
  renderAcoes,
  aoAbrirEvidencia,
}: {
  acoes: AcaoPlano[];
  acaoTopo?: ReactNode;
  renderAcoes: (acao: AcaoPlano) => ReactNode;
  aoAbrirEvidencia: (acao: AcaoPlano) => void;
}) {
  const [filtro, setFiltro] = useState<Filtro>('todas');
  const total = acoes.length;
  const nConcluidas = acoes.filter(concluida).length;
  const nAndamento = total - nConcluidas;
  const nAtraso = acoes.filter(foraDoPrazo).length;
  const pct = total ? Math.round((nConcluidas / total) * 100) : 0;
  const visiveis = useMemo(
    () => acoes.filter((a) => (filtro === 'todas' ? true : filtro === 'concluidas' ? concluida(a) : !concluida(a))),
    [acoes, filtro],
  );

  const botaoFiltro = (valor: Filtro, rotulo: string, n: number) => (
    <Button appearance={filtro === valor ? 'primary' : 'secondary'} size="small" onClick={() => setFiltro(valor)}>
      {rotulo}
      <span className="cont">{n}</span>
    </Button>
  );

  return (
    <div>
      <style>{css}</style>
      <div className="apl-topo">
        <div className="apl-kpis">
          <div className="apl-kpi"><div className="v">{total}</div><div className="k">Ações</div></div>
          <div className="apl-kpi ok"><div className="v">{nConcluidas}</div><div className="k">Concluídas</div></div>
          <div className="apl-kpi and"><div className="v">{nAndamento}</div><div className="k">Em andamento</div></div>
          <div className="apl-kpi atr"><div className="v">{nAtraso}</div><div className="k">Fora do prazo</div></div>
          <div className="apl-prog">
            <div className="rot"><span>Andamento do plano</span><b>{pct}%</b></div>
            <div className="apl-barra"><i style={{ width: `${pct}%` }} /></div>
          </div>
        </div>
        <div className="apl-filtros">
          {botaoFiltro('todas', 'Todas', total)}
          {botaoFiltro('andamento', 'Em andamento', nAndamento)}
          {botaoFiltro('concluidas', 'Concluídas', nConcluidas)}
          {acaoTopo && <div style={{ marginLeft: 'auto' }}>{acaoTopo}</div>}
        </div>
      </div>

      {total === 0 ? (
        <div className="apl-vazio">Nenhuma ação do plano cadastrada ainda.</div>
      ) : (
        <div role="table" aria-label="Ações do plano">
          <div className="apl-cols" role="row">
            <div>#</div><div>Ação</div><div>Responsável e prazo</div><div>Evidência</div><div style={{ textAlign: 'center' }}>Situação</div>
          </div>
          {visiveis.length === 0 && <div className="apl-vazio">Nenhuma ação neste filtro.</div>}
          {visiveis.map((acao) => {
            const n = acoes.indexOf(acao) + 1;
            const botoes = renderAcoes(acao);
            return (
              <div key={acao.id} role="row" className={`apl-linha p${acao.prioridade}`}>
                <div className="apl-n">{n}</div>
                <div>
                  <div className="apl-chips">
                    <span className="apl-chip tipo">{tipoAcaoPlanoLabel[acao.tipo]}</span>
                    <span className={`apl-chip p${acao.prioridade}`}>{prioridadeAcaoLabel[acao.prioridade]}</span>
                    {acao.tipoResolucaoAutomatica && <span className="apl-chip">Automática</span>}
                  </div>
                  <TextoLongo texto={acao.descricao} classe="apl-desc" rotulo="Ver descrição completa" />
                  {acao.fundamentacao && <div className="apl-base">{acao.fundamentacao}</div>}
                </div>
                <div>
                  <div className="apl-dado">
                    <div className="k">Responsável</div>
                    <div className="v apl-pessoa">
                      {acao.responsavelUsuarioNome ? (
                        <>
                          <span className="apl-av">{iniciais(acao.responsavelUsuarioNome)}</span>
                          {acao.responsavelUsuarioNome}
                        </>
                      ) : '—'}
                    </div>
                  </div>
                  <div className="apl-dado">
                    <div className="k">Prazo</div>
                    <div className={`v ${foraDoPrazo(acao) ? 'atr' : ''}`}>{dataBr(acao.prazo)}</div>
                  </div>
                </div>
                <div><Evidencia acao={acao} aoAbrir={aoAbrirEvidencia} /></div>
                <div className="apl-status">
                  <Situacao acao={acao} />
                  {botoes}
                </div>
              </div>
            );
          })}
        </div>
      )}
    </div>
  );
}
