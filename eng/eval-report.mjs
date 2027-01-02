// Scores recordings of eng/answer-eval.mjs. One recording gives a report, two compare a change (A, then B):
//   node eng/eval-report.mjs [a.json] [b.json]
// Below a target, or with a recording older than the files it depends on, it warns and still succeeds: CI has no model to measure again.
// A pull request can change recordings and questions, and GitHub reads commands from the output: print text of the questions only through `safe`, text of
// a recording only through `word`, and never what the model wrote.
import fs from 'node:fs';
import { changedSince, foreignPassages, isBelow, loadQuestions, MEASURES, scoreRun, TARGETS } from './eval-score.mjs';

const files = process.argv.slice(2);
if (files.length === 0) files.push('docs/evaluations/answers.json');
const comparing = files.length > 1;
const questions = loadQuestions();
const runs = files.map((file) => JSON.parse(fs.readFileSync(file, 'utf8')));
const scores = runs.map((run) => scoreRun(questions, run));
const splits = ['test', 'dev'].filter((split) => scores.some((score) => score[split].recorded));

const word = (text) => String(text).slice(0, 100).replace(/[^\w.:/\- ]/g, '?');
const safe = (text) => String(text).replace(/\s+/g, ' ').replace(/[\\`*_<>[\]|#&]/g, '\\$&');
const percent = (share) => `${Math.round(100 * share)} %`;
const label = (index) => (comparing ? ` ${'AB'[index]}` : '');
const row = (title, target, cellOf) => `| ${title} | ${target} | ${splits.flatMap((split) => scores.map((score) => cellOf(score[split]))).join(' | ')} |`;

const lines = ['## Answers from documents', ''];
runs.forEach((run, index) => {
  const seconds = Object.values(run.answers).map((answer) => Number(answer.seconds)).sort((a, b) => a - b);
  lines.push(`Recording${label(index)}: ${word(run.recordedAt)}, ${word(run.model)} and ${word(run.embeddingModel)}, median ${seconds[seconds.length >> 1]} s, slowest ${seconds.at(-1)} s.`, '');
});
lines.push(`| Measure | Target | ${splits.flatMap((split) => scores.map((_, index) => split + label(index))).join(' | ')} |`, `|---|---|${'---|'.repeat(splits.length * runs.length)}`);
for (const [name, title] of Object.entries(MEASURES)) {
  lines.push(row(title, percent(TARGETS[name]), ({ measures: { [name]: measure } }) =>
    `${measure.count} of ${measure.of} (${percent(measure.count / measure.of)})${isBelow(name, measure) ? ' **below**' : ''}`));
}
lines.push(row('Discarded by the check', '', (split) => split.discarded), '');

for (const { id, split, question } of questions.filter((question) => splits.includes(question.split))) {
  const results = scores.map((score) => score[split].failures[id]?.join(', ') ?? '');
  if (comparing ? results[0] !== results[1] : results[0]) {
    lines.push(`- ${split} ${safe(id)}, ${safe(question)} ${results.map((failed, index) => `${label(index)} ${failed ? `not ${failed}` : 'ok'}`.trim()).join('; ')}`);
  }
}

const warnings = [];
runs.forEach((run, index) => {
  const changed = changedSince(run.inputs);
  if (changed.length && !comparing) warnings.push(`The recording was made before a change of ${changed.map(word).join(', ')}. Run eng/answer-eval.mjs again.`);
  const foreign = foreignPassages(run.passages).length;
  if (foreign) warnings.push(`Recording${label(index)} has ${foreign} passages that are in no document of the golden set.`);
});
if (!comparing) {
  for (const name of Object.keys(MEASURES)) {
    if (isBelow(name, scores[0].test.measures[name])) warnings.push(`Below the target of ${percent(TARGETS[name])}: ${MEASURES[name]}.`);
  }
  const missing = Object.values(scores[0]).flatMap((split) => split.missing);
  if (missing.length) warnings.push(`Not recorded: ${missing.map(word).join(', ')}.`);
}

console.log([...lines, ...warnings.map((warning) => `\nWarning: ${warning}`)].join('\n'));
if (process.env.GITHUB_ACTIONS) for (const warning of warnings) console.log(`::warning title=AI quality::${warning.replaceAll('%', '%25')}`);
if (process.env.GITHUB_STEP_SUMMARY) fs.appendFileSync(process.env.GITHUB_STEP_SUMMARY, `${[...lines, ...warnings.map((warning) => `\n> ${warning}`)].join('\n')}\n`);
