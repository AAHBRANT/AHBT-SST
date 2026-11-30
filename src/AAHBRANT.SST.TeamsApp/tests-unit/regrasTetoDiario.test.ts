// Regras do teto diário de análises (Fase 0). Rodar: node --test tests-unit/
import { test } from 'node:test';
import assert from 'node:assert/strict';
import {
  camposTetoParaEnvio,
  deveMostrarSeloTeto,
  lerTetoAnalises,
  MENSAGEM_LIMITE_DIARIO,
  mensagemDaSituacao,
  rotuloAnalisesHoje,
} from '../src/pages/cameras/regrasTetoDiario.ts';

test('rótulo com teto mostra "Hoje: X de Y"', () => {
  assert.equal(rotuloAnalisesHoje({ analisesHoje: 12, tetoAnalisesDiaEfetivo: 500 }), 'Hoje: 12 de 500');
});

test('teto 0 significa sem limite', () => {
  assert.equal(rotuloAnalisesHoje({ analisesHoje: 12, tetoAnalisesDiaEfetivo: 0 }), 'Hoje: 12');
  assert.equal(deveMostrarSeloTeto({ analisesHoje: 99999, tetoAnalisesDiaEfetivo: 0, tetoAtingidoHoje: false }), false);
});

test('resposta antiga sem os campos não quebra', () => {
  assert.equal(rotuloAnalisesHoje({}), 'Hoje: 0');
  assert.equal(deveMostrarSeloTeto({}), false);
});

test('selo aparece com teto atingido', () => {
  assert.equal(deveMostrarSeloTeto({ analisesHoje: 500, tetoAnalisesDiaEfetivo: 500, tetoAtingidoHoje: true }), true);
  assert.equal(deveMostrarSeloTeto({ analisesHoje: 499, tetoAnalisesDiaEfetivo: 500, tetoAtingidoHoje: false }), false);
});

test('análises acima do teto mostram o número real e o selo', () => {
  assert.equal(rotuloAnalisesHoje({ analisesHoje: 520, tetoAnalisesDiaEfetivo: 500 }), 'Hoje: 520 de 500');
  assert.equal(deveMostrarSeloTeto({ analisesHoje: 520, tetoAnalisesDiaEfetivo: 500, tetoAtingidoHoje: false }), true);
});

test('situação limite_diario vira aviso de atenção com a mensagem pedida', () => {
  const m = mensagemDaSituacao('limite_diario');
  assert.equal(m?.rotulo, 'Teto diário de análises atingido. A análise volta amanhã.');
  assert.equal(m?.rotulo, MENSAGEM_LIMITE_DIARIO);
  assert.equal(m?.tom, 'atencao');
});

test('situação desconhecida nunca vira ok; limpo e ocorrência seguem o fluxo normal', () => {
  assert.equal(mensagemDaSituacao('qualquer_coisa')?.tom, 'atencao');
  assert.equal(mensagemDaSituacao('falha')?.tom, 'atencao');
  assert.equal(mensagemDaSituacao('limpo'), null);
  assert.equal(mensagemDaSituacao('ocorrencia'), null);
});

test('lerTetoAnalises valida de 1 a 100000 e vazio usa o padrão', () => {
  assert.deepEqual(lerTetoAnalises(''), { valido: true, valor: null });
  assert.deepEqual(lerTetoAnalises('  '), { valido: true, valor: null });
  assert.deepEqual(lerTetoAnalises('1'), { valido: true, valor: 1 });
  assert.deepEqual(lerTetoAnalises('100000'), { valido: true, valor: 100000 });
  assert.deepEqual(lerTetoAnalises('0'), { valido: false });
  assert.deepEqual(lerTetoAnalises('100001'), { valido: false });
  assert.deepEqual(lerTetoAnalises('2,5'), { valido: false });
  assert.deepEqual(lerTetoAnalises('-3'), { valido: false });
});

test('esvaziar teto existente na atualização manda usarTetoPadrao', () => {
  assert.deepEqual(camposTetoParaEnvio(null, 300, true), { tetoAnalisesDia: null, usarTetoPadrao: true });
  assert.deepEqual(camposTetoParaEnvio(null, null, true), { tetoAnalisesDia: null });
  assert.deepEqual(camposTetoParaEnvio(null, undefined, true), { tetoAnalisesDia: null });
  assert.deepEqual(camposTetoParaEnvio(null, 300, false), { tetoAnalisesDia: null });
  assert.deepEqual(camposTetoParaEnvio(200, 300, true), { tetoAnalisesDia: 200 });
});
