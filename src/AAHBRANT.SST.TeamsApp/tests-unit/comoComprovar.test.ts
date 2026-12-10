// "Como comprovar" a nova ação do plano da ocorrência: sugestão pelo texto e prazo por tipo.
// Rodar: node --test tests-unit/
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { prazoSugerido, sugerirComoComprovar } from '../src/pages/acidentes/comoComprovar.ts';

test('orientar/conscientizar/reforçar/comunicar/treinar equipe sugere DDS', () => {
  for (const d of ['Orientar a equipe sobre uso do cinto', 'Conscientização dos colaboradores', 'Reforçar o uso de EPI',
    'Comunicar a equipe sobre o risco', 'Treinar equipe no içamento'])
    assert.equal(sugerirComoComprovar(d), 'Dds', d);
});

test('analisar causa/discutir/alinhar/gestão/CIPA sugere Reunião', () => {
  for (const d of ['Analisar causa raiz do evento', 'Discutir o ocorrido com encarregados', 'Alinhar com a gestão da obra',
    'Levar o caso à CIPA', 'Análise de causa com a engenharia'])
    assert.equal(sugerirComoComprovar(d), 'Reuniao', d);
});

test('demais textos sugerem Inspeção; reunião tem precedência sobre DDS', () => {
  assert.equal(sugerirComoComprovar('Instalar guarda-corpo na laje'), 'Inspecao');
  assert.equal(sugerirComoComprovar(''), 'Inspecao');
  assert.equal(sugerirComoComprovar('Alinhar com a gestão e orientar a equipe'), 'Reuniao');
});

test('prazo: DDS dia seguinte, Inspeção hoje + 2, Reunião pela data agendada', () => {
  const hoje = new Date(2026, 11, 30, 15, 0); // 30/12/2026
  assert.equal(prazoSugerido('Dds', hoje), '2026-12-31');
  assert.equal(prazoSugerido('Inspecao', hoje), '2027-01-01');
  assert.equal(prazoSugerido('Reuniao', hoje, '2027-01-04T14:00:00'), '2027-01-04');
  assert.equal(prazoSugerido('Reuniao', hoje, null), '');
});
