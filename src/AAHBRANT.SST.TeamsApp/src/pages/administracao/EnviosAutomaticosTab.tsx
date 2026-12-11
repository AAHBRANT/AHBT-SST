import { useCallback, useEffect, useState, type KeyboardEvent } from 'react';
import {
  Button,
  Carregando,
  Checkbox,
  Dialog,
  DialogActions,
  DialogBody,
  DialogContent,
  DialogSurface,
  DialogTitle,
  FeedbackInline,
  Field,
  Input,
  SeletorPesquisavel,
  StatusChip,
  Switch,
  Table,
  TableBody,
  TableCell,
  TableHeader,
  TableHeaderCell,
  TableRow,
  Text,
} from '@ui';
import {
  api,
  CanalEnvioAutomatico,
  StatusUsuario,
  type EnvioAutomatico,
  type ObraEnvioAutomatico,
  type Obra,
  type PreviaEnvioAutomatico,
  type SalvarEnvioAutomatico,
  type Usuario,
} from '../../lib/api';
import { CampoDataCalendario } from '../../components/CampoDataCalendario';
import { EnviarTesteEnvioBotao } from './EnviarTesteEnvioBotao';

// Envios automáticos (10/12/2026, modelo aprovado docs/mockups/envios-unificado-2026-12-10.html): uma aba só no
// lugar de "Destinatários dos relatórios" e "Envios agendados". Um bloco por envio com tudo editável (ligar, hora,
// dias, canais, pausa, teste) e, dentro dele, quem recebe obra por obra com o sinal do WhatsApp de cada pessoa.
// Toda alteração salva na hora. Só Administrador (a API recusa os demais perfis).

const TIPO_DOCUMENTO_ASSINAR = 6;
const TIPO_ITENS_VENCIDOS = 4;

const DIAS = [
  { letra: 'D', nome: 'Domingo' },
  { letra: 'S', nome: 'Segunda' },
  { letra: 'T', nome: 'Terça' },
  { letra: 'Q', nome: 'Quarta' },
  { letra: 'Q', nome: 'Quinta' },
  { letra: 'S', nome: 'Sexta' },
  { letra: 'S', nome: 'Sábado' },
];
const TODO_DIA = 127;
const SEG_A_SEX = 62;

const CANAIS = [
  { bit: CanalEnvioAutomatico.WhatsApp, rotulo: 'WhatsApp' },
  { bit: CanalEnvioAutomatico.Sininho, rotulo: 'Sininho' },
  { bit: CanalEnvioAutomatico.Telegram, rotulo: 'Telegram' },
  { bit: CanalEnvioAutomatico.Email, rotulo: 'E-mail' },
];

const OPCOES_DOCUMENTO = [
  { bit: 1, documento: 'Inspeção', comoSai: 'Automático ao encerrar a inspeção' },
  { bit: 2, documento: 'Ocorrência / investigação', comoSai: 'No clique em "Enviar para assinatura"' },
  { bit: 4, documento: 'Lembrete de quem não assinou', comoSai: 'Reenvio no clique, pela trilha de assinatura' },
];

const TITULO_SEM_WHATSAPP =
  'Sem WhatsApp com autorização no perfil: cadastre em Administração › Acesso & Auditoria';

// Cores do modelo aprovado (vinho #670000, bege #ebe9ad). Classes com prefixo "ea-" e dois níveis de seletor para
// vencer as classes atômicas do Fluent quando aplicadas sobre StatusChip.
const css = `
.ea{display:grid;gap:14px}
.ea .ea-recesso{background:var(--sst-color-surface,#fff);border:2px solid #670000;border-radius:12px;padding:14px 20px;display:flex;align-items:center;gap:14px;flex-wrap:wrap}
.ea .ea-recesso .t{flex:1;min-width:240px;font-size:13px;color:var(--sst-color-neutral-medium,#5d5750);line-height:1.5}
.ea .ea-recesso .t b{color:var(--sst-color-neutral-dark,#1d1b19)}
.ea .ea-envio{background:var(--sst-color-surface,#fff);border:1px solid var(--sst-color-card-border,#e6e1da);border-radius:12px;overflow:visible}
.ea .ea-envio.vinho{border:2px solid #670000}
.ea .ea-envio.breve{opacity:.6}
.ea .ea-cab{display:flex;align-items:center;gap:14px;padding:14px 18px;background:color-mix(in srgb,var(--sst-color-surface,#fff) 96%,#670000);border-bottom:1px solid var(--sst-color-card-border,#eee8e0);flex-wrap:wrap;border-radius:12px 12px 0 0}
.ea .ea-envio.breve .ea-cab{border-bottom:0;border-radius:12px}
.ea .ea-cab .nome{flex:1;min-width:220px}
.ea .ea-cab .nome b{font-size:15px}
.ea .ea-cab .nome small{display:block;color:var(--sst-color-neutral-medium,#6b655e);font-size:12px;margin-top:2px;text-align:justify}
.ea .ea-corpo{padding:16px 18px;display:grid;gap:16px}
.ea .ea-linha{display:flex;gap:22px;flex-wrap:wrap;align-items:flex-start}
.ea .ea-grupo{display:flex;flex-direction:column;gap:6px}
.ea .ea-grupo .r{font-size:12px;font-weight:600;color:var(--sst-color-neutral-medium,#5d5750)}
.ea .ea-dias{display:flex;gap:4px}
.ea .ea-dias button{width:30px;height:30px;border-radius:50%;display:flex;align-items:center;justify-content:center;font-size:12px;font-weight:600;border:1px solid #cfc8bf;cursor:pointer;user-select:none;background:var(--sst-color-surface,#fff);color:inherit;padding:0;font-family:inherit}
.ea .ea-dias button.on{background:#670000;color:#fff;border-color:#670000}
.ea .ea-dias button:disabled{cursor:default;opacity:.6}
.ea .ea-atalho{font-size:11.5px;color:#670000;cursor:pointer;text-decoration:underline;margin-right:8px;background:none;border:0;padding:0;font-family:inherit;font-weight:400}
.ea .ea-canais{display:flex;gap:2px;flex-wrap:wrap;font-size:13px;align-items:center;min-height:30px}
.ea .ea-sub{display:flex;align-items:center;gap:10px;margin-bottom:6px;flex-wrap:wrap;position:relative}
.ea .ea-sub > b{font-size:13px}
.ea .ea-menu{position:absolute;top:100%;left:0;z-index:20;background:var(--sst-color-surface,#fff);border:1px solid var(--sst-color-card-border,#e6e1da);border-radius:8px;box-shadow:0 6px 18px rgba(0,0,0,.12);padding:4px;display:grid;min-width:240px}
.ea .ea-menu button{text-align:left;background:none;border:0;padding:8px 10px;border-radius:6px;cursor:pointer;font:inherit;font-size:13px;color:inherit}
.ea .ea-menu button:hover{background:color-mix(in srgb,var(--sst-color-surface,#fff) 90%,#670000)}
.ea .ea-tab th{font-size:11.5px;font-weight:600}
.ea .ea-tab tr.pausada{background:#faf7e8}
.ea .ea-pessoa{display:inline-flex;align-items:center;gap:6px;border:1px solid #e2ddd5;border-radius:16px;padding:3px 6px 3px 10px;margin:2px 4px 2px 0;font-size:12.5px;background:var(--sst-color-surface,#fff)}
.ea .ea-pessoa .w{font-size:11px;font-weight:700}
.ea .ea-pessoa .w.ok2{color:#1c7a43}
.ea .ea-pessoa .w.no{color:#a33;cursor:help}
.ea .ea-pessoa .rm{cursor:pointer;color:#8a847c;font-weight:700;padding:0 4px;background:none;border:0;font:inherit;font-size:13px}
.ea .ea-add{font-size:12px;border:1px dashed #b5ada3;border-radius:16px;padding:3px 10px;color:#670000;cursor:pointer;background:var(--sst-color-surface,#fff);font-family:inherit}
.ea .ea-addbox{display:inline-flex;gap:6px;align-items:center;min-width:260px;vertical-align:middle}
.ea .ea-entrega{font-size:12.5px;display:flex;gap:8px;flex-wrap:wrap;align-items:center;margin-top:6px}
.ea .ea-ent{border:1px solid #e2ddd5;border-radius:14px;padding:3px 10px;background:var(--sst-color-surface,#fff)}
.ea .ea-ent .l{color:#1c7a43;font-weight:700}
.ea .ea-ent .e{color:#2b6cb0;font-weight:700}
.ea .ea-ent .f{color:#a33;font-weight:700}
.ea .ea-ent .n{color:#5d5750;font-weight:700}
.ea .ea-rodape{display:flex;gap:10px;align-items:center;flex-wrap:wrap;font-size:12.5px;color:var(--sst-color-neutral-medium,#5d5750)}
.ea .ea-texto{font-size:12.5px;color:var(--sst-color-neutral-medium,#5d5750);text-align:justify}
.ea span.ea-pau{background-color:#ebe9ad;color:#670000}
.ea-prev{border:1px solid #e6e1da;border-radius:10px;padding:12px;background:#e9e3d8;max-width:340px}
.ea-prev .bal{background:#fff;color:#1d1b19;border-radius:8px;padding:10px;font-size:12.5px;line-height:1.5;box-shadow:0 1px 1px rgba(0,0,0,.1)}
.ea-prev .bal img{display:block;width:100%;border-radius:6px;margin-bottom:8px}
.ea-prev .bal .txt{white-space:pre-wrap;margin-top:2px}
.ea-prev .bal .hora{text-align:right;color:#8a847c;font-size:11px}
.ea-prev .botao{background:#fff;border-radius:8px;margin-top:4px;padding:8px;text-align:center;color:#2b6cb0;font-weight:600;font-size:13px;box-shadow:0 1px 1px rgba(0,0,0,.1)}
.ea-prev .aviso{font-size:11px;color:#6b655e;margin-top:8px;text-align:justify}
`;

// ---------- datas ----------

const ddmm = (iso: string | null) => (iso ? `${iso.slice(8, 10)}/${iso.slice(5, 7)}` : '');
const br = (iso: string | null) => (iso ? `${iso.slice(8, 10)}/${iso.slice(5, 7)}/${iso.slice(0, 4)}` : '');

/** Hoje em Brasília (yyyy-MM-dd). */
function hojeBrasilia(): string {
  return new Intl.DateTimeFormat('en-CA', { timeZone: 'America/Sao_Paulo' }).format(new Date());
}

function somarDias(iso: string, dias: number): string {
  const [a, m, d] = iso.split('-').map(Number);
  return new Date(Date.UTC(a, m - 1, d + dias)).toISOString().slice(0, 10);
}

/** proximoEnvioEm vem em horário de Brasília, sem fuso: não converte. */
function rotuloProximo(iso: string): string {
  const dia = iso.slice(0, 10);
  const hora = iso.slice(11, 16);
  const hoje = hojeBrasilia();
  if (dia === hoje) return `Hoje ${hora}`;
  if (dia === somarDias(hoje, 1)) return `Amanhã ${hora}`;
  return `${ddmm(dia)} ${hora}`;
}

/** Carimbos gravados pelo servidor em UTC (última execução, alteração). */
function dataUtc(d: string): Date {
  return new Date(/Z$|[+-]\d{2}:?\d{2}$/.test(d) ? d : `${d}Z`);
}

function rotuloQuando(d: string): string {
  const dt = dataUtc(d);
  const hora = dt.toLocaleTimeString('pt-BR', { hour: '2-digit', minute: '2-digit' });
  const hoje = new Date();
  const ontem = new Date(hoje.getFullYear(), hoje.getMonth(), hoje.getDate() - 1);
  if (dt.toDateString() === hoje.toDateString()) return `Hoje ${hora}`;
  if (dt.toDateString() === ontem.toDateString()) return `Ontem ${hora}`;
  return `${dt.toLocaleDateString('pt-BR', { day: '2-digit', month: '2-digit' })} ${hora}`;
}

function rotuloAlterado(d: string): string {
  const dt = dataUtc(d);
  return `${dt.toLocaleDateString('pt-BR', { day: '2-digit', month: '2-digit' })}, ${dt.toLocaleTimeString('pt-BR', {
    hour: '2-digit',
    minute: '2-digit',
  })}`;
}

function rotuloUltimo(e: EnvioAutomatico): string {
  if (!e.ultimaExecucaoEm) return 'Ainda não rodou';
  const q = e.ultimaQuantidade;
  const qtd = q === null ? '' : q === 0 ? ' · nada para enviar' : q === 1 ? ' · 1 enviado' : ` · ${q} enviados`;
  return `${rotuloQuando(e.ultimaExecucaoEm)}${qtd}`;
}

function corpoDe(e: EnvioAutomatico): SalvarEnvioAutomatico {
  return {
    ligado: e.ligado,
    pausadoDe: e.pausadoDe,
    pausadoAte: e.pausadoAte,
    horario: e.horario,
    diasSemana: e.diasSemana,
    canais: e.canais,
    avisarFalha: e.avisarFalha,
    opcoes: e.opcoes,
  };
}

const contarBits = (n: number) => CANAIS.filter((c) => (n & c.bit) !== 0).length;

/** Se a ação devolver um texto, ele vira a mensagem de sucesso no lugar de `sucesso`. */
type Executar = (acao: () => Promise<unknown>, sucesso?: string) => Promise<void>;

interface ObraLocal {
  id: string;
  nome: string;
}

// ---------- tela ----------

export function EnviosAutomaticosTab() {
  const [lista, setLista] = useState<EnvioAutomatico[]>([]);
  const [usuarios, setUsuarios] = useState<Usuario[]>([]);
  const [obras, setObras] = useState<Obra[]>([]);
  const [carregando, setCarregando] = useState(true);
  const [erro, setErro] = useState<string | null>(null);
  const [aviso, setAviso] = useState<string | null>(null);
  const [ocupado, setOcupado] = useState(false);
  const [recessoDe, setRecessoDe] = useState('');
  const [recessoAte, setRecessoAte] = useState('');
  // Obra recém-escolhida em "+ obra": fica só na tela até receber a primeira pessoa.
  const [obrasLocais, setObrasLocais] = useState<Record<number, ObraLocal[]>>({});
  const [pausaObra, setPausaObra] = useState<{ tipo: number; obraId: string; obra: string } | null>(null);

  const recarregarEnvios = useCallback(async () => {
    setLista(await api.enviosAgendados.listar());
  }, []);

  useEffect(() => {
    let vivo = true;
    (async () => {
      setCarregando(true);
      try {
        const [envios, u, o] = await Promise.all([
          api.enviosAgendados.listar(),
          api.usuarios.listar(StatusUsuario.Ativo).catch(() => [] as Usuario[]),
          api.obras.listar().catch(() => [] as Obra[]),
        ]);
        if (!vivo) return;
        setLista(envios);
        setUsuarios([...u].sort((a, b) => a.nome.localeCompare(b.nome, 'pt-BR')));
        setObras([...o].sort((a, b) => a.nome.localeCompare(b.nome, 'pt-BR')));
      } catch (e) {
        if (vivo) setErro(e instanceof Error ? e.message : 'Não foi possível carregar os envios. Esta tela é só para o perfil Administrador.');
      } finally {
        if (vivo) setCarregando(false);
      }
    })();
    return () => {
      vivo = false;
    };
  }, []);

  const executar: Executar = useCallback(
    async (acao, sucesso) => {
      setOcupado(true);
      setErro(null);
      setAviso(null);
      try {
        const r = await acao();
        const mensagem = typeof r === 'string' ? r : sucesso;
        if (mensagem) setAviso(mensagem);
      } catch (e) {
        setErro(e instanceof Error && e.message ? e.message : 'Não foi possível salvar. Tente de novo.');
      } finally {
        try {
          await recarregarEnvios();
        } catch {
          /* mantém a lista atual; o erro da ação já foi mostrado */
        }
        setOcupado(false);
      }
    },
    [recarregarEnvios],
  );

  const pausarTodos = () =>
    executar(
      () => api.enviosAgendados.pausarTodos(recessoDe, recessoAte),
      `Todos os envios pausados de ${br(recessoDe)} até ${br(recessoAte)}. Voltam sozinhos no dia seguinte.`,
    );

  const adicionarObraLocal = (tipo: number, obra: ObraLocal) =>
    setObrasLocais((atual) => ({ ...atual, [tipo]: [...(atual[tipo] ?? []).filter((o) => o.id !== obra.id), obra] }));

  return (
    <div className="ea">
      <style>{css}</style>
      {erro && <FeedbackInline tom="erro" aoFechar={() => setErro(null)}>{erro}</FeedbackInline>}
      {aviso && <FeedbackInline tom="sucesso" aoFechar={() => setAviso(null)}>{aviso}</FeedbackInline>}

      <div className="ea-recesso">
        <div style={{ fontSize: 24 }} aria-hidden="true">
          🎄
        </div>
        <div className="t">
          <b>Pausar todos (feriado ou recesso)</b>
          <br />
          Clique no campo e escolha no calendário. No dia seguinte ao fim, tudo volta sozinho.
        </div>
        <Text>De</Text>
        <CampoDataCalendario value={recessoDe} aria-label="Início da pausa de todos os envios" onChange={setRecessoDe} />
        <Text>até</Text>
        <CampoDataCalendario value={recessoAte} aria-label="Fim da pausa de todos os envios" onChange={setRecessoAte} />
        <Button appearance="primary" disabled={!recessoDe || !recessoAte || ocupado} onClick={() => void pausarTodos()}>
          Pausar todos
        </Button>
      </div>

      {carregando ? (
        <Carregando variante="lista" linhas={4} />
      ) : (
        lista.map((e) =>
          e.tipo === TIPO_DOCUMENTO_ASSINAR ? (
            <BlocoDocumentoAssinar
              key={e.tipo}
              e={e}
              usuarios={usuarios}
              obras={obras}
              obrasLocais={obrasLocais[e.tipo] ?? []}
              aoAdicionarObraLocal={(o) => adicionarObraLocal(e.tipo, o)}
              aoPausarObra={(obraId, obra) => setPausaObra({ tipo: e.tipo, obraId, obra })}
              executar={executar}
              ocupado={ocupado}
            />
          ) : (
            <BlocoEnvio
              key={e.tipo}
              e={e}
              todos={lista}
              usuarios={usuarios}
              obras={obras}
              obrasLocais={obrasLocais[e.tipo] ?? []}
              aoAdicionarObraLocal={(o) => adicionarObraLocal(e.tipo, o)}
              aoPausarObra={(obraId, obra) => setPausaObra({ tipo: e.tipo, obraId, obra })}
              executar={executar}
              ocupado={ocupado}
            />
          ),
        )
      )}

      <div className="ea-envio breve">
        <div className="ea-cab">
          <div className="nome">
            <b>Boletim semanal</b>
            <small>Resumo da semana por obra. Ainda não é gerado pelo sistema.</small>
          </div>
          <StatusChip tom="neutro">Em breve</StatusChip>
        </div>
      </div>
      <div className="ea-envio breve">
        <div className="ea-cab">
          <div className="nome">
            <b>Aviso de ocorrência</b>
            <small>Aviso na hora em que a ocorrência é registrada. Ainda não é enviado automaticamente.</small>
          </div>
          <StatusChip tom="neutro">Em breve</StatusChip>
        </div>
      </div>

      {pausaObra && (
        <DialogoPausaObra
          obra={pausaObra.obra}
          aoFechar={() => setPausaObra(null)}
          aoConfirmar={(ate, todosEnvios) => {
            const alvo = pausaObra;
            setPausaObra(null);
            void executar(
              () => api.enviosAgendados.pausarObra(alvo.tipo, alvo.obraId, ate, todosEnvios),
              `${alvo.obra}: pausada até ${br(ate)}${todosEnvios ? ' em todos os envios' : ''}. Volta sozinha no dia seguinte.`,
            );
          }}
        />
      )}

    </div>
  );
}

// ---------- bloco padrão (tipos 1, 4 e 5) ----------

interface PropsBloco {
  e: EnvioAutomatico;
  usuarios: Usuario[];
  obras: Obra[];
  obrasLocais: ObraLocal[];
  aoAdicionarObraLocal: (o: ObraLocal) => void;
  aoPausarObra: (obraId: string, obra: string) => void;
  executar: Executar;
  ocupado: boolean;
}

function BlocoEnvio({
  e,
  todos,
  ...resto
}: PropsBloco & { todos: EnvioAutomatico[] }) {
  const { executar, ocupado } = resto;
  // Ver como chega: abre logo abaixo do rodapé do bloco, como no modelo aprovado.
  const [verPrevia, setVerPrevia] = useState(false);
  const [hora, setHora] = useState(e.horario ?? '');
  const [copiarAberto, setCopiarAberto] = useState(false);

  useEffect(() => setHora(e.horario ?? ''), [e.horario]);

  const salvar = (mudanca: Partial<SalvarEnvioAutomatico>, sucesso?: string) =>
    executar(() => api.enviosAgendados.salvar(e.tipo, { ...corpoDe(e), ...mudanca }), sucesso);

  const salvarHora = () => {
    if (!/^\d{2}:\d{2}/.test(hora)) {
      setHora(e.horario ?? '');
      return;
    }
    const nova = hora.slice(0, 5);
    if (nova !== e.horario) void salvar({ horario: nova });
  };

  const dias = e.diasSemana ?? 0;
  const disponiveis = CANAIS.filter((c) => (e.canaisDisponiveis & c.bit) !== 0);
  const outros = todos.filter((o) => o.tipo !== e.tipo);

  let chip;
  if (!e.ligado) {
    chip = <StatusChip tom="neutro">{e.aguardandoMeta ? 'Desligado · aguardando a Meta' : 'Desligado'}</StatusChip>;
  } else if (e.emPausaHoje) {
    chip = (
      <StatusChip tom="neutro" className="ea-pau">
        {`Em pausa até ${ddmm(e.pausadoAte)}`}
      </StatusChip>
    );
  } else {
    chip = <StatusChip tom="ok">{e.proximoEnvioEm ? `Próximo: ${rotuloProximo(e.proximoEnvioEm)}` : 'Ligado'}</StatusChip>;
  }

  return (
    <div className="ea-envio">
      <div className="ea-cab">
        <Switch
          checked={e.ligado}
          disabled={ocupado}
          aria-label={`Ligar ${e.nome}`}
          onChange={(_, d) => void salvar({ ligado: d.checked })}
        />
        <div className="nome">
          <b>{e.nome}</b>
          <small>{e.descricao}</small>
        </div>
        {chip}
      </div>

      <div className="ea-corpo">
        <div className="ea-linha">
          <div className="ea-grupo">
            <span className="r">Hora</span>
            <CampoHoraRelogio
              value={hora}
              disabled={ocupado}
              aria-label={`Hora do envio ${e.nome}`}
              onChange={setHora}
              onBlur={salvarHora}
              onKeyDown={(ev) => ev.key === 'Enter' && salvarHora()}
            />
          </div>

          <div className="ea-grupo">
            <span className="r">
              Dias &nbsp;
              <button type="button" className="ea-atalho" disabled={ocupado} onClick={() => void salvar({ diasSemana: TODO_DIA })}>
                Todo dia
              </button>
              <button type="button" className="ea-atalho" disabled={ocupado} onClick={() => void salvar({ diasSemana: SEG_A_SEX })}>
                Seg a sex
              </button>
            </span>
            <div className="ea-dias" role="group" aria-label="Dias da semana">
              {DIAS.map((d, i) => {
                const on = (dias & (1 << i)) !== 0;
                return (
                  <button
                    key={d.nome}
                    type="button"
                    className={on ? 'on' : ''}
                    aria-pressed={on}
                    aria-label={d.nome}
                    title={d.nome}
                    disabled={ocupado}
                    onClick={() => void salvar({ diasSemana: dias ^ (1 << i) })}
                  >
                    {d.letra}
                  </button>
                );
              })}
            </div>
          </div>

          <div className="ea-grupo">
            <span className="r">Canais</span>
            <div className="ea-canais">
              {disponiveis.length === 1 ? (
                <Text>{disponiveis[0].rotulo}</Text>
              ) : (
                disponiveis.map((c) => (
                  <Checkbox
                    key={c.bit}
                    label={c.rotulo}
                    checked={(e.canais & c.bit) !== 0}
                    disabled={ocupado || ((e.canais & c.bit) !== 0 && contarBits(e.canais & e.canaisDisponiveis) === 1)}
                    onChange={(_, d) => void salvar({ canais: d.checked ? e.canais | c.bit : e.canais & ~c.bit })}
                  />
                ))
              )}
              {e.tipo === TIPO_ITENS_VENCIDOS && (e.canais & CanalEnvioAutomatico.WhatsApp) !== 0 && (
                <StatusChip tom={e.aguardandoMeta ? 'atencao' : 'ok'}>
                  {e.aguardandoMeta ? 'Aguardando a Meta aprovar o modelo' : 'Modelo aprovado pela Meta'}
                </StatusChip>
              )}
            </div>
          </div>

          <div className="ea-grupo">
            <span className="r">Pausar até</span>
            {e.pausadoAte ? (
              <div style={{ display: 'flex', gap: 8, alignItems: 'center', minHeight: 32 }}>
                <StatusChip tom="neutro" className="ea-pau">{`Pausado até ${ddmm(e.pausadoAte)}`}</StatusChip>
                <Button
                  appearance="subtle"
                  size="small"
                  disabled={ocupado}
                  onClick={() => void salvar({ pausadoDe: null, pausadoAte: null }, `${e.nome}: pausa retirada.`)}
                >
                  Tirar pausa
                </Button>
              </div>
            ) : (
              <CampoDataCalendario
                value=""
                disabled={ocupado}
                aria-label={`Pausar ${e.nome} até`}
                onChange={(v) =>
                  v && void salvar({ pausadoDe: null, pausadoAte: v }, `${e.nome}: pausado até ${br(v)}. Volta sozinho no dia seguinte.`)
                }
              />
            )}
          </div>
        </div>

        <div>
          <div className="ea-sub">
            <b>Quem recebe, por obra</b>
            <Button
              size="small"
              disabled={ocupado}
              onClick={() =>
                void executar(async () => {
                  const r = await api.enviosAgendados.sugerir(e.tipo);
                  return r.criados === 0
                    ? 'Nenhum cadastro novo: os técnicos e engenheiros de cada obra já estão na lista.'
                    : `${e.nome}: ${r.criados} pessoa(s) incluída(s) a partir dos perfis.`;
                })
              }
            >
              Sugerir pelos perfis
            </Button>
            <span style={{ position: 'relative' }}>
            <Button size="small" disabled={ocupado || outros.length === 0} onClick={() => setCopiarAberto((v) => !v)}>
              Copiar de outro envio
            </Button>
            {copiarAberto && (
              <div className="ea-menu" role="menu">
                {outros.map((o) => (
                  <button
                    key={o.tipo}
                    type="button"
                    role="menuitem"
                    onClick={() => {
                      setCopiarAberto(false);
                      void executar(async () => {
                        const r = await api.enviosAgendados.copiar(e.tipo, o.tipo);
                        return r.criados === 0
                          ? `Nada a copiar: quem recebe "${o.nome}" já recebe este envio.`
                          : `${r.criados} pessoa(s) copiada(s) de "${o.nome}".`;
                      });
                    }}
                  >
                    {o.nome}
                  </button>
                ))}
              </div>
            )}
            </span>
          </div>
          <TabelaQuemRecebe e={e} {...resto} />
        </div>

        {e.ultimoEnvio.length > 0 && <UltimoEnvio e={e} />}

        <div className="ea-rodape">
          <Checkbox
            checked={e.avisarFalha}
            disabled={ocupado}
            label="Se este envio falhar, me avisar na hora (sininho e WhatsApp do Administrador)"
            onChange={(_, d) => void salvar({ avisarFalha: !!d.checked })}
          />
        </div>

        <div className="ea-rodape">
          <span>{`Último: ${rotuloUltimo(e)}`}</span>
          {e.alteradoPorNome && e.alteradoEm && (
            <span>{`· Alterado por ${e.alteradoPorNome} em ${rotuloAlterado(e.alteradoEm)}`}</span>
          )}
          <span style={{ flex: 1 }} />
          <Button size="small" onClick={() => setVerPrevia((v) => !v)}>
            Ver como chega
          </Button>
          {e.podeTestar && (
            <EnviarTesteEnvioBotao
              tipo={e.tipo}
              nome={e.nome}
              escolherCanal={e.tipo === TIPO_ITENS_VENCIDOS}
              rotulo="Enviar teste…"
            />
          )}
        </div>
        {verPrevia && <PreviaInline envio={e} />}
      </div>
    </div>
  );
}

// ---------- bloco do tipo 6 (documento para assinar, na hora) ----------

function BlocoDocumentoAssinar(props: PropsBloco) {
  const { e, executar, ocupado } = props;
  const opcoes = e.opcoes ?? 0;
  const salvar = (mudanca: Partial<SalvarEnvioAutomatico>) =>
    executar(() => api.enviosAgendados.salvar(e.tipo, { ...corpoDe(e), ...mudanca }));

  return (
    <div className="ea-envio vinho">
      <div className="ea-cab">
        <Switch
          checked={e.ligado}
          disabled={ocupado}
          aria-label={`Ligar ${e.nome}`}
          onChange={(_, d) => void salvar({ ligado: d.checked })}
        />
        <div className="nome">
          <b>{e.nome || 'Documento para assinar (na hora)'}</b>
          <small>
            {e.descricao ||
              'Não tem hora marcada: sai no momento em que o documento fica pronto para assinar. A mensagem traz o nome do documento e o botão "Assinar", que abre direto a tela de assinatura. Cada envio e cada clique ficam na trilha de assinatura.'}
          </small>
        </div>
        {e.aguardandoMeta ? (
          <StatusChip tom="atencao">Aguardando a Meta</StatusChip>
        ) : (
          <StatusChip tom="ok">Modelo aprovado pela Meta</StatusChip>
        )}
      </div>

      <div className="ea-corpo">
        <Table className="ea-tab" aria-label="Documentos enviados para assinar">
          <TableHeader>
            <TableRow>
              <TableHeaderCell style={{ width: '26%' }}>Documento</TableHeaderCell>
              <TableHeaderCell style={{ width: '30%' }}>Como sai</TableHeaderCell>
              <TableHeaderCell>Ligado</TableHeaderCell>
            </TableRow>
          </TableHeader>
          <TableBody>
            {OPCOES_DOCUMENTO.map((o) => (
              <TableRow key={o.bit}>
                <TableCell>
                  <b>{o.documento}</b>
                </TableCell>
                <TableCell>{o.comoSai}</TableCell>
                <TableCell>
                  <Switch
                    checked={(opcoes & o.bit) !== 0}
                    disabled={ocupado}
                    aria-label={`${o.documento}: ligado`}
                    onChange={(_, d) => void salvar({ opcoes: d.checked ? opcoes | o.bit : opcoes & ~o.bit })}
                  />
                </TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>

        <div className="ea-texto">
          Quem recebe: o técnico e o engenheiro de segurança da obra, pela mesma tabela &quot;quem recebe, por obra&quot; e
          com a mesma pausa por obra. No clique, a pessoa ainda escolhe para quem vai. Se alguém não assinar, o resumo
          diário <b>Assinaturas pendentes</b> (acima) cobra às 08:00 até resolver.
        </div>

        <div>
          <div className="ea-sub">
            <b>Quem recebe, por obra</b>
          </div>
          <TabelaQuemRecebe {...props} />
        </div>

        <div className="ea-rodape">
          <Checkbox
            checked={e.avisarFalha}
            disabled={ocupado}
            label="Se este envio falhar, me avisar na hora (sininho e WhatsApp do Administrador)"
            onChange={(_, d) => void salvar({ avisarFalha: !!d.checked })}
          />
        </div>

        {e.alteradoPorNome && e.alteradoEm && (
          <div className="ea-rodape">
            <span>{`Alterado por ${e.alteradoPorNome} em ${rotuloAlterado(e.alteradoEm)}`}</span>
          </div>
        )}
      </div>
    </div>
  );
}

// ---------- quem recebe, por obra ----------

const CHAVE_TODAS = '__todas';

function TabelaQuemRecebe({ e, usuarios, obras, obrasLocais, aoAdicionarObraLocal, aoPausarObra, executar, ocupado }: PropsBloco) {
  const [adicionandoEm, setAdicionandoEm] = useState<string | null>(null);
  const [adicionandoObra, setAdicionandoObra] = useState(false);

  const todas: ObraEnvioAutomatico = e.obras.find((o) => o.obraId === null) ?? {
    obraId: null,
    obra: 'Todas as obras',
    pausadoAte: null,
    pessoas: [],
  };
  const porObra = e.obras.filter((o) => o.obraId !== null);
  const locais: ObraEnvioAutomatico[] = obrasLocais
    .filter((l) => !porObra.some((o) => o.obraId === l.id))
    .map((l) => ({ obraId: l.id, obra: l.nome, pausadoAte: null, pessoas: [] }));
  const linhas = [todas, ...porObra, ...locais];

  const obrasDisponiveis = obras
    .filter((o) => !linhas.some((l) => l.obraId === o.id))
    .map((o) => ({ id: o.id, rotulo: o.nome, descricao: o.codigo }));

  return (
    <Table className="ea-tab" aria-label={`Quem recebe ${e.nome}, por obra`}>
      <TableHeader>
        <TableRow>
          <TableHeaderCell style={{ width: '20%' }}>Obra</TableHeaderCell>
          <TableHeaderCell style={{ width: '20%' }}>Situação da obra</TableHeaderCell>
          <TableHeaderCell>Pessoas (● WhatsApp com autorização)</TableHeaderCell>
        </TableRow>
      </TableHeader>
      <TableBody>
        {linhas.map((linha) => {
          const chave = linha.obraId ?? CHAVE_TODAS;
          const pausada = linha.obraId !== null && !!linha.pausadoAte;
          const opcoesPessoas = usuarios
            .filter((u) => !linha.pessoas.some((p) => p.usuarioId === u.id))
            .map((u) => ({ id: u.id, rotulo: u.nome.trim(), descricao: u.email }));
          return (
            <TableRow key={chave} className={pausada ? 'pausada' : undefined}>
              <TableCell>
                <b>{linha.obraId === null ? 'Todas as obras' : linha.obra}</b>
              </TableCell>
              <TableCell>
                {linha.obraId === null ? (
                  <StatusChip tom="neutro">Consolidado</StatusChip>
                ) : pausada ? (
                  <span style={{ display: 'inline-flex', gap: 6, alignItems: 'center', flexWrap: 'wrap' }}>
                    <StatusChip tom="neutro" className="ea-pau">{`Pausada até ${ddmm(linha.pausadoAte)}`}</StatusChip>
                    <button
                      type="button"
                      className="ea-atalho"
                      disabled={ocupado}
                      onClick={() =>
                        void executar(
                          () => api.enviosAgendados.tirarPausaObra(e.tipo, linha.obraId as string, false),
                          `${linha.obra}: pausa retirada.`,
                        )
                      }
                    >
                      tirar
                    </button>
                  </span>
                ) : (
                  <span style={{ display: 'inline-flex', gap: 6, alignItems: 'center', flexWrap: 'wrap' }}>
                    <StatusChip tom="ok">Enviando</StatusChip>
                    <button
                      type="button"
                      className="ea-atalho"
                      disabled={ocupado}
                      onClick={() => aoPausarObra(linha.obraId as string, linha.obra)}
                    >
                      pausar até…
                    </button>
                  </span>
                )}
              </TableCell>
              <TableCell>
                <div style={{ padding: '4px 0' }}>
                  {linha.pessoas.map((p) => (
                    <span key={p.usuarioId} className="ea-pessoa">
                      {p.nome}{' '}
                      {p.whatsAppOk ? (
                        <span className="w ok2" title={p.telefoneFinal ? `WhatsApp ok · final ${p.telefoneFinal}` : 'WhatsApp ok'}>
                          ● WhatsApp
                        </span>
                      ) : (
                        <span className="w no" title={TITULO_SEM_WHATSAPP}>
                          ● sem WhatsApp
                        </span>
                      )}
                      <button
                        type="button"
                        className="rm"
                        disabled={ocupado}
                        aria-label={`Remover ${p.nome} de ${linha.obra}`}
                        title="Remover"
                        onClick={() =>
                          void executar(() => api.enviosAgendados.removerDestinatario(e.tipo, p.usuarioId, linha.obraId))
                        }
                      >
                        ×
                      </button>
                    </span>
                  ))}
                  {adicionandoEm === chave ? (
                    <span className="ea-addbox">
                      <SeletorPesquisavel
                        opcoes={opcoesPessoas}
                        valor=""
                        placeholder="Digite o nome…"
                        vazio="Nenhum usuário ativo"
                        aria-label={`Adicionar pessoa em ${linha.obra}`}
                        aoMudar={(id) => {
                          if (!id) return;
                          setAdicionandoEm(null);
                          void executar(() => api.enviosAgendados.adicionarDestinatario(e.tipo, id, linha.obraId));
                        }}
                      />
                      <button type="button" className="ea-atalho" onClick={() => setAdicionandoEm(null)}>
                        cancelar
                      </button>
                    </span>
                  ) : (
                    <button type="button" className="ea-add" disabled={ocupado} onClick={() => setAdicionandoEm(chave)}>
                      + pessoa
                    </button>
                  )}
                </div>
              </TableCell>
            </TableRow>
          );
        })}
        <TableRow>
          <TableCell colSpan={3}>
            {adicionandoObra ? (
              <span className="ea-addbox">
                <SeletorPesquisavel
                  opcoes={obrasDisponiveis}
                  valor=""
                  placeholder="Digite a obra…"
                  vazio="Todas as obras já estão na tabela"
                  aria-label="Adicionar obra"
                  aoMudar={(id) => {
                    const obra = obras.find((o) => o.id === id);
                    if (!obra) return;
                    setAdicionandoObra(false);
                    aoAdicionarObraLocal({ id: obra.id, nome: obra.nome });
                    setAdicionandoEm(obra.id);
                  }}
                />
                <button type="button" className="ea-atalho" onClick={() => setAdicionandoObra(false)}>
                  cancelar
                </button>
              </span>
            ) : (
              <button type="button" className="ea-add" disabled={ocupado} onClick={() => setAdicionandoObra(true)}>
                + obra
              </button>
            )}
          </TableCell>
        </TableRow>
      </TableBody>
    </Table>
  );
}

// ---------- último envio, pessoa por pessoa ----------

function UltimoEnvio({ e }: { e: EnvioAutomatico }) {
  return (
    <div>
      <b style={{ fontSize: 13 }}>Último envio, pessoa por pessoa</b>
      <div className="ea-entrega">
        {e.ultimoEnvio.map((u, i) => (
          <span key={`${u.nome}-${i}`} className="ea-ent" title={u.erro ?? undefined}>
            {u.nome} ·{' '}
            {u.status === 'abriu' ? (
              <span className="l">✓✓ abriu o link</span>
            ) : u.status === 'lido' ? (
              <span className="l">✓✓ lido</span>
            ) : u.status === 'entregue' ? (
              <span className="e">✓ entregue</span>
            ) : u.status === 'falhou' ? (
              <span className="f">✗ não chegou</span>
            ) : (
              <span className="n">enviado</span>
            )}
          </span>
        ))}
      </div>
    </div>
  );
}

// ---------- campo de hora (abre o relógio no clique) ----------

function CampoHoraRelogio({
  value,
  onChange,
  onBlur,
  onKeyDown,
  disabled,
  'aria-label': ariaLabel,
}: {
  value: string;
  onChange: (v: string) => void;
  onBlur: () => void;
  onKeyDown: (ev: KeyboardEvent<HTMLInputElement>) => void;
  disabled?: boolean;
  'aria-label': string;
}) {
  return (
    <Input
      type="time"
      value={value}
      disabled={disabled}
      aria-label={ariaLabel}
      style={{ cursor: 'pointer', width: 120 }}
      onClick={(ev) => {
        const el = ev.currentTarget.querySelector('input') ?? (ev.target as HTMLInputElement);
        try {
          (el as HTMLInputElement).showPicker?.();
        } catch {
          /* navegador sem showPicker: o ícone do relógio continua funcionando */
        }
      }}
      onChange={(_, d) => onChange(d.value)}
      onBlur={onBlur}
      onKeyDown={onKeyDown}
    />
  );
}

// ---------- diálogos ----------

function DialogoPausaObra({
  obra,
  aoFechar,
  aoConfirmar,
}: {
  obra: string;
  aoFechar: () => void;
  aoConfirmar: (ate: string, todosEnvios: boolean) => void;
}) {
  const [ate, setAte] = useState('');
  const [todos, setTodos] = useState(false);
  return (
    <Dialog open onOpenChange={(_, d) => !d.open && aoFechar()}>
      <DialogSurface style={{ maxWidth: 440 }}>
        <DialogBody>
          <DialogTitle>{`Pausar ${obra}`}</DialogTitle>
          <DialogContent style={{ display: 'grid', gap: 12 }}>
            <Text style={{ textAlign: 'justify' }}>
              Nada sai para esta obra até a data escolhida (obra parada, férias coletivas). No dia seguinte, volta sozinha.
            </Text>
            <Field label="Pausar até">
              <CampoDataCalendario value={ate} onChange={setAte} />
            </Field>
            <Checkbox checked={todos} label="Aplicar a todos os envios" onChange={(_, d) => setTodos(!!d.checked)} />
          </DialogContent>
          <DialogActions>
            <Button appearance="secondary" onClick={aoFechar}>
              Cancelar
            </Button>
            <Button appearance="primary" disabled={!ate} onClick={() => aoConfirmar(ate, todos)}>
              Pausar
            </Button>
          </DialogActions>
        </DialogBody>
      </DialogSurface>
    </Dialog>
  );
}

function PreviaInline({ envio }: { envio: EnvioAutomatico }) {
  const [previa, setPrevia] = useState<PreviaEnvioAutomatico | null>(null);
  const [erro, setErro] = useState<string | null>(null);

  useEffect(() => {
    let vivo = true;
    api.enviosAgendados
      .previa(envio.tipo)
      .then((p) => vivo && setPrevia(p))
      .catch((e: unknown) => vivo && setErro(e instanceof Error ? e.message : 'Não foi possível montar a prévia.'));
    return () => {
      vivo = false;
    };
  }, [envio.tipo]);

  return (
    <div style={{ display: 'grid', gap: 6 }}>
      {erro ? (
        <FeedbackInline tom="erro">{erro}</FeedbackInline>
      ) : !previa ? (
        <Carregando variante="lista" linhas={2} />
      ) : (
        <div className="ea-prev">
          <div className="bal">
            {previa.imagemBase64 && <img src={`data:image/png;base64,${previa.imagemBase64}`} alt={previa.titulo} />}
            <b>{previa.titulo}</b>
            <div className="txt">{previa.texto}</div>
            {envio.horario && <div className="hora">{envio.horario}</div>}
          </div>
          {previa.botao && <div className="botao">{previa.botao}</div>}
          {previa.aviso && <div className="aviso">{previa.aviso}</div>}
        </div>
      )}
    </div>
  );
}
