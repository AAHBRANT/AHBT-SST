// Regras puras do teto diário de análises e do reconhecimento facial da câmera (Fase 0).
// Sem React nem rede, para poder testar com node --test.

export const TETO_ANALISES_MIN = 1;
export const TETO_ANALISES_MAX = 100000;

export const MENSAGEM_LIMITE_DIARIO = 'Teto diário de análises atingido. A análise volta amanhã.';

export const TEXTO_RECONHECIMENTO_FACIAL =
  'Identifica o trabalhador pelo rosto (galeria facial da obra). Só ligue após validação do jurídico/DPO e com aviso de monitoramento no local. Desligado, o alerta sai sem nome e você pode vincular o trabalhador manualmente.';

export const AJUDA_TETO_ANALISES =
  'Vazio usa o padrão do sistema. Ao atingir o teto, a câmera para de analisar até 00:00 (Brasília) e o grupo das câmeras recebe um aviso.';

export const MENSAGEM_TETO_INVALIDO = `Informe um número inteiro de ${TETO_ANALISES_MIN} a ${TETO_ANALISES_MAX} ou deixe vazio para usar o padrão.`;

export type LeituraTeto = { valido: true; valor: number | null } | { valido: false };

// Texto digitado: vazio = padrão (null); só inteiro de 1 a 100000 vale.
export function lerTetoAnalises(texto: string): LeituraTeto {
  const t = texto.trim();
  if (t === '') return { valido: true, valor: null };
  if (!/^\d+$/.test(t)) return { valido: false };
  const n = Number(t);
  return n >= TETO_ANALISES_MIN && n <= TETO_ANALISES_MAX ? { valido: true, valor: n } : { valido: false };
}

export interface CamposTetoEnvio {
  tetoAnalisesDia: number | null;
  usarTetoPadrao?: boolean;
}

// Monta o que vai na API. Na atualização, esvaziar um valor que existia manda usarTetoPadrao: true.
export function camposTetoParaEnvio(valor: number | null, tetoAnterior: number | null | undefined, edicao: boolean): CamposTetoEnvio {
  if (valor === null && edicao && tetoAnterior != null) return { tetoAnalisesDia: null, usarTetoPadrao: true };
  return { tetoAnalisesDia: valor };
}

interface ConsumoDia {
  analisesHoje?: number;
  tetoAnalisesDiaEfetivo?: number;
  tetoAtingidoHoje?: boolean;
}

// "Hoje: 12 de 500"; teto 0 (ou ausente) = sem limite: "Hoje: 12".
export function rotuloAnalisesHoje(c: ConsumoDia): string {
  const x = Math.max(0, c.analisesHoje ?? 0);
  const y = c.tetoAnalisesDiaEfetivo ?? 0;
  return y > 0 ? `Hoje: ${x} de ${y}` : `Hoje: ${x}`;
}

// Selo "Teto diário atingido": confia no servidor e, por segurança, também quando o consumo já passou do teto.
export function deveMostrarSeloTeto(c: ConsumoDia): boolean {
  if (c.tetoAtingidoHoje === true) return true;
  const y = c.tetoAnalisesDiaEfetivo ?? 0;
  return y > 0 && (c.analisesHoje ?? 0) >= y;
}

export type TomSituacao = 'ok' | 'alerta' | 'atencao';

export interface SituacaoMensagem {
  rotulo: string;
  tom: TomSituacao;
}

// Situação do quadro que não é nem limpo nem ocorrência. Situação desconhecida nunca vira "ok".
export function mensagemDaSituacao(situacao: string): SituacaoMensagem | null {
  if (situacao === 'limite_diario') return { rotulo: MENSAGEM_LIMITE_DIARIO, tom: 'atencao' };
  if (situacao === 'limpo' || situacao === 'ocorrencia') return null;
  return { rotulo: 'Análise não concluída', tom: 'atencao' };
}
