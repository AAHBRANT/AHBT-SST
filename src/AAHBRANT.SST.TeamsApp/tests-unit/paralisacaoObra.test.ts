// Paralisação de obra: obra parada sai dos indicadores. Rodar: node --test tests-unit/
import { test } from 'node:test';
import assert from 'node:assert/strict';
import {
  diasParalisadosEntre,
  obraParalisadaNoDia,
  obrasOperandoNoDia,
  rotuloMotivoParalisacao,
  textoSeloParalisacao,
} from '../src/lib/paralisacaoObra.ts';

const recesso = { periodosParalisacao: [{ inicio: '2026-12-20', retorno: '2027-01-05' }] };
const emAberto = { periodosParalisacao: [{ inicio: '2026-12-10', retorno: null }] };
const semCampo = {} as { periodosParalisacao?: undefined };

test('obraParalisadaNoDia respeita início inclusivo e retorno exclusivo', () => {
  assert.equal(obraParalisadaNoDia(recesso, '2026-12-19'), false);
  assert.equal(obraParalisadaNoDia(recesso, '2026-12-20'), true);
  assert.equal(obraParalisadaNoDia(recesso, '2027-01-04'), true);
  assert.equal(obraParalisadaNoDia(recesso, '2027-01-05'), false);
  assert.equal(obraParalisadaNoDia(emAberto, '2030-01-01'), true);
  assert.equal(obraParalisadaNoDia(recesso, '2026-12-25T10:00:00Z'), true);
});

test('cache offline sem periodosParalisacao trata a obra como operando', () => {
  assert.equal(obraParalisadaNoDia(semCampo, '2026-12-20'), false);
});

test('obrasOperandoNoDia filtra só as paralisadas no dia', () => {
  const lista = [
    { id: 'a', ...recesso },
    { id: 'b', periodosParalisacao: [] },
  ];
  assert.deepEqual(obrasOperandoNoDia(lista, '2026-12-21').map((o) => o.id), ['b']);
  assert.deepEqual(obrasOperandoNoDia(lista, '2026-12-18').map((o) => o.id), ['a', 'b']);
});

test('diasParalisadosEntre conta dias inclusivos', () => {
  assert.equal(diasParalisadosEntre(recesso, '2026-12-18', '2026-12-22'), 3);
  assert.equal(diasParalisadosEntre(recesso, '2027-01-05', '2027-01-10'), 0);
});

test('rotuloMotivoParalisacao', () => {
  assert.equal(rotuloMotivoParalisacao(1), 'Recesso/férias coletivas');
  assert.equal(rotuloMotivoParalisacao(99), 'Outro');
  assert.equal(rotuloMotivoParalisacao(null), 'Motivo não informado');
});

test('textoSeloParalisacao em curso e agendada', () => {
  const p = { dataInicio: '2026-12-20', dataRetornoPrevista: '2027-01-05', motivo: 1, motivoDescricao: 'Recesso/férias coletivas' };
  assert.equal(
    textoSeloParalisacao(p, '2026-12-20'),
    'Obra paralisada desde 20/12 — Recesso/férias coletivas — retorno previsto 05/01',
  );
  assert.equal(
    textoSeloParalisacao(p, '2026-12-18'),
    'Paralisação agendada para 20/12 — Recesso/férias coletivas — retorno previsto 05/01',
  );
  assert.equal(
    textoSeloParalisacao({ ...p, dataRetornoPrevista: null, motivoDescricao: '' }, '2026-12-21'),
    'Obra paralisada desde 20/12 — Recesso/férias coletivas',
  );
});
