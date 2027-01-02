// Scores recorded answers against the golden set (ADR 0012). Pure functions, so that CI can check them without a model.
import { createHash } from 'node:crypto';
import fs from 'node:fs';

const root = new URL('../', import.meta.url);
export const DOCUMENT_FOLDERS = ['docs/samples/', 'eng/golden/documents/'];

// Set before the first measurement. Shares of the questions.
export const TARGETS = { found: 0.9, correct: 0.8, supported: 0.8, refused: 0.8 };
export const MEASURES = {
  found: 'The search gave the model every fact',
  correct: 'The answer states every fact',
  supported: 'Every stated fact is in a source its sentence cites',
  refused: 'Refused, because no document has the answer',
};

/**
 * What can change an answer, apart from the questions. A recording made with other versions of these files says nothing about the current ones.
 * shortcut: a list kept by hand, and it cannot see an API that was not built again; replace it when the API can report its own version.
 */
const INPUTS = [
  ...DOCUMENT_FOLDERS.flatMap((folder) => documentsIn(folder).map((name) => folder + name)),
  ...['Answerer.cs', 'AnswerCheck.cs', 'SourceText.cs', 'ModelQueue.cs', 'Embedder.cs'].map((name) => `src/Modules/OpsMind.Modules.AiOrchestration/${name}`),
  ...['Chunker.cs', 'DocumentSearch.cs', 'EmbeddingWorker.cs', ...documentsIn('src/Modules/OpsMind.Modules.Documents/Parsing/').map((name) => `Parsing/${name}`)]
    .map((name) => `src/Modules/OpsMind.Modules.Documents/${name}`),
  ...['AnswerEndpoint.cs', 'SearchEndpoint.cs', 'DocumentEmbedder.cs'].map((name) => `src/OpsMind.Api/${name}`),
  'Directory.Packages.props',
  'eng/ollama.ps1',
];

export function documentsIn(folder) {
  return fs.readdirSync(new URL(folder, root)).filter((name) => name !== 'README.md').sort();
}

export const loadQuestions = () => JSON.parse(read('eng/golden/questions.json'));

const read = (path) => fs.readFileSync(new URL(path, root), 'utf8');
// Without carriage returns, because Git writes them on Windows only.
const hash = (text) => createHash('sha256').update(text.replaceAll('\r', '')).digest('hex').slice(0, 12);

/** Of the questions only what the model sees, so that an accepted spelling can be added without a new recording. */
export const fingerprint = () => ({
  'eng/golden/questions.json': hash(JSON.stringify(loadQuestions().map(({ id, language, question }) => [id, language, question]))),
  ...Object.fromEntries(INPUTS.map((path) => [path, hash(read(path))])),
});

/** Passages that are in no document of the set: somebody changed the recording, or it was made with other documents. */
export function foreignPassages(passages) {
  const loose = (text) => text.replace(/\s+/g, ' ').trim();
  const texts = new Map(DOCUMENT_FOLDERS.flatMap((folder) => documentsIn(folder).map((name) => [name, loose(read(folder + name))])));
  return passages.filter(({ document, text }) => !texts.get(document)?.includes(loose(text)));
}

export function changedSince(recorded) {
  const now = fingerprint();
  return [...new Set([...Object.keys(now), ...Object.keys(recorded)])].filter((path) => now[path] !== recorded[path]);
}

const plain = (text) => text.replace(/[İIı]/g, 'i').toLowerCase().replace(/\s+/g, ' ');
const escaped = (text) => text.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');

/** Endings are allowed, as Turkish adds them to words and numbers, but "15" is neither in "150" nor in "2015" or "15,5". */
export const states = (text, spellings) => spellings.some((spelling) =>
  new RegExp(`(?<![\\p{L}\\p{N}]|\\p{N}[.,:])${escaped(plain(spelling))}${/\d$/.test(spelling) ? '(?![.,:]?\\p{N})' : ''}`, 'u').test(plain(text)));

/** @param answer A recorded answer; `sources` are positions in `passages`, in the order the model saw them. */
export function scoreAnswer(question, answer, passages) {
  const { document, facts = [], never = [] } = question;
  const { outcome, sentences } = answer;
  const given = answer.sources.map((position) => passages[position]);
  const cited = (sentence) => sentence.sources.map((number) => given[number - 1]);
  const result = { discarded: outcome === 'Discarded' };
  if (!document) return { ...result, refused: outcome === 'NotKnown' };

  const right = given.filter((passage) => passage?.document.startsWith(document));
  const text = sentences.map((sentence) => sentence.text).join(' ');
  const correct = outcome === 'Answered' && facts.every((fact) => states(text, fact)) && !never.some((wrong) => states(text, [wrong]));
  return {
    ...result,
    found: facts.every((fact) => right.some((passage) => states(passage.text, fact))),
    correct,
    supported: correct && facts.every((fact) => sentences.some((sentence) =>
      states(sentence.text, fact) && cited(sentence).some((passage) => passage?.document.startsWith(document) && states(passage.text, fact)))),
  };
}

/** @returns Per split the measures as { count, of }, and the questions that failed one. */
export function scoreRun(questions, run) {
  const splits = {};
  for (const split of ['dev', 'test']) {
    const mine = questions.filter((question) => question.split === split);
    const measures = Object.fromEntries(Object.keys(MEASURES).map((name) => [name, { count: 0, of: 0 }]));
    const failures = {};
    const missing = [];
    let discarded = 0;
    for (const question of mine) {
      const answer = run.answers[question.id];
      // Counted as wrong: leaving out a hard question must not improve the result.
      const score = answer
        ? scoreAnswer(question, answer, run.passages)
        : question.document ? { found: false, correct: false, supported: false } : { refused: false };
      if (!answer) missing.push(question.id);
      discarded += score.discarded === true;
      for (const name of Object.keys(MEASURES).filter((name) => name in score)) {
        measures[name].count += score[name];
        measures[name].of++;
        if (!score[name]) (failures[question.id] ??= []).push(name);
      }
    }
    splits[split] = { measures, failures, missing, discarded, recorded: mine.length > missing.length };
  }
  return splits;
}

/** Nothing measured is not good enough either. */
export const isBelow = (name, { count, of }) => of === 0 || count / of < TARGETS[name];
