// From the root of the repository: node --test eng/eval-score.test.mjs
import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import fs from 'node:fs';
import path from 'node:path';
import test from 'node:test';
import { DOCUMENT_FOLDERS, documentsIn, foreignPassages, isBelow, loadQuestions, scoreAnswer, scoreRun, states } from './eval-score.mjs';

const question = { id: 'lock', split: 'test', document: 'vpn', facts: [['15 dakika', '15 minutes']], never: ['30 dakika'] };
const passages = [
  { document: 'vpn.md', text: 'Hesap 15 dakika kilitlenir.' },
  { document: 'vpn.md', text: 'Saatler farklıysa oturum reddedilir.' },
  { document: 'konuk.md', text: 'Hesap 15 dakika sonra silinir.' },
];
const answer = (text, sources, outcome = 'Answered') => ({ outcome, sentences: [{ text, sources }], sources: [0, 1, 2] });
const score = (...args) => scoreAnswer(question, answer(...args), passages);
const has = (actual, expected) => assert.deepEqual({ ...actual, ...expected }, actual);

test('a fact is found with an ending and in capitals, but not inside another number', () => {
  assert.ok(states('Kilit 15 DAKİKADA açılır', ['15 dakika']));
  assert.ok(states("Saat 02:30'da", ['02:30']));
  for (const text of ['150', '2015', '15,5', '1.15', '15:30']) assert.ok(!states(text, ['15']), text);
  assert.ok(states('En fazla 15.', ['15']));
});

test('an answer needs the fact, and the fact needs its source', () => {
  has(score('15 minutes.', [1]), { found: true, correct: true, supported: true });
  // The fact is in neither cited passage of the right document.
  has(score('15 dakika.', [2]), { correct: true, supported: false });
  has(score('15 dakika.', [3]), { correct: true, supported: false });
  has(score('Bir süre.', [1]), { correct: false, supported: false });
  has(score('15 dakika ya da 30 dakika.', [1]), { correct: false });
  has(score('15 dakika.', [1], 'Discarded'), { correct: false, discarded: true });
  has(score('15 dakika.', [9]), { supported: false });
});

test('only a refusal is right when nothing has the answer', () => {
  assert.equal(scoreAnswer({ id: 'x' }, answer('', [], 'NotKnown'), passages).refused, true);
  assert.equal(scoreAnswer({ id: 'x' }, answer('15', [1]), passages).refused, false);
  assert.equal(scoreAnswer({ id: 'x' }, answer('', [], 'Discarded'), passages).refused, false);
});

test('a question without a recorded answer counts as wrong', () => {
  const { test: split } = scoreRun([question], { passages, answers: {} });
  assert.deepEqual(split.missing, ['lock']);
  assert.ok(isBelow('correct', split.measures.correct));
  assert.ok(isBelow('refused', split.measures.refused));
});

test('a passage that is in no document is noticed', () => {
  const real = { document: 'vpn-konuk-erisimi.md', text: 'Hesap 7 gün geçerlidir' };
  const invented = [{ ...real, text: 'Hesap 8 gün geçerlidir' }, { ...real, document: 'other.md' }];
  assert.deepEqual(foreignPassages([real, ...invented]), invented);
});

test('a report prints no command and no markup of a recording or a question', () => {
  const bad = '\n::error::x\n##[error]<img src=x>';
  const folder = fs.mkdtempSync(path.join(process.env.RUNNER_TEMP ?? '.cache', 'report-'));
  try {
    fs.writeFileSync(`${folder}/run.json`, JSON.stringify({
      recordedAt: bad, model: bad, embeddingModel: bad, inputs: { [bad]: bad }, passages: [{ document: bad, text: bad }],
      answers: { 'guest-valid': { outcome: bad, seconds: bad, sentences: [{ text: bad, sources: [1] }], sources: [0] } },
    }));
    const report = spawnSync(process.execPath, ['eng/eval-report.mjs', `${folder}/run.json`], { encoding: 'utf8', env: { ...process.env, GITHUB_ACTIONS: 'true', GITHUB_STEP_SUMMARY: '' } });
    assert.equal(report.status, 0, report.stderr);
    assert.doesNotMatch(report.stdout, /^::error|##\[|<img/m);
  } finally {
    fs.rmSync(folder, { recursive: true });
  }
});

test('the golden set can be answered from its documents', () => {
  const texts = DOCUMENT_FOLDERS.flatMap((folder) => documentsIn(folder).map((name) => ({ name, text: fs.readFileSync(new URL(`../${folder}${name}`, import.meta.url), 'utf8') })));
  const questions = loadQuestions();
  assert.equal(new Set(questions.map(({ id }) => id)).size, questions.length);
  for (const { id, split, language, document, facts = [] } of questions) {
    assert.ok(['dev', 'test'].includes(split) && ['tr', 'en'].includes(language), id);
    if (!document) continue;
    const matching = texts.filter(({ name }) => name.startsWith(document));
    assert.equal(matching.length, 1, `${id}: ${document}`);
    assert.ok(facts.length > 0, id);
    for (const fact of facts) assert.ok(states(matching[0].text, fact), `${id}: ${fact}`);
  }
});
