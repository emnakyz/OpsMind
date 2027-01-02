// Records the answers of the real models to the golden set (ADR 0012), through the real API.
// Start the database, a model (eng/ollama.ps1 serve), the API and the worker (process-documents), both with Ai__Endpoint, Ai__EmbeddingModel and Ai__Model,
// all built from the current files, and use a tenant without documents. Then:
//   OPSMIND_EMAIL=... OPSMIND_PASSWORD=... node eng/answer-eval.mjs [origin] [--dev] [--out=file]
// --dev asks only the questions for tuning. Without --out the recording is docs/evaluations/answers.json, which CI scores.
// The limit of 10 answers per minute makes it wait. RateLimit__AnswersPerMinute=1000 and RateLimit__SearchesPerMinute=1000 for the API avoid that.
import { execFileSync } from 'node:child_process';
import fs from 'node:fs';
import { fileURLToPath } from 'node:url';
import { signIn } from './eval-client.mjs';
import { DOCUMENT_FOLDERS, fingerprint, loadQuestions } from './eval-score.mjs';

const root = new URL('../', import.meta.url);
const options = process.argv.slice(2);
const origin = options.find((option) => !option.startsWith('--')) ?? 'http://127.0.0.1:5080';
const out = options.find((option) => option.startsWith('--out='))?.slice('--out='.length) ?? fileURLToPath(new URL('docs/evaluations/answers.json', root));
const questions = loadQuestions().filter(({ split }) => split === 'dev' || !options.includes('--dev'));
// The API does not say which models it uses.
const { Ai__Model: model = 'not stated', Ai__EmbeddingModel: embeddingModel = 'not stated' } = process.env;

const { session, call, upload } = await signIn(origin);
if (!session.answers) throw new Error('The API has no language model. Start it with Ai__Endpoint and Ai__Model.');
// Documents from before could have been split by an older version, and the text of others would end up in the recording.
if ((await call('GET', '/api/v1/documents')).json.length) throw new Error('The tenant has documents already. Use one without.');
const inputs = fingerprint();
await upload(DOCUMENT_FOLDERS.map((folder) => new URL(folder, root)));

// Passages repeat in many answers, so each is written once.
const passages = [];
function positionOf({ documentName: document, text }) {
  const known = passages.findIndex((passage) => passage.document === document && passage.text === text);
  return known >= 0 ? known : passages.push({ document, text }) - 1;
}

const answers = {};
for (const { id, language, question } of questions) {
  const { json, milliseconds } = await call('POST', '/api/v1/answers', JSON.stringify({ question }), { 'Content-Type': 'application/json', 'Accept-Language': language });
  if (!json.meaningSearched) throw new Error(`The search model stopped answering at: ${id}`);
  const { outcome, sentences, sources } = json;
  answers[id] = { outcome, seconds: Number((milliseconds / 1000).toFixed(1)), sentences, sources: sources.map(positionOf) };
  console.log(`${id}: ${outcome}, ${answers[id].seconds} s`);
}

fs.writeFileSync(out, `${JSON.stringify({ recordedAt: new Date().toISOString().slice(0, 10), model, embeddingModel, inputs, passages, answers }, null, 1)}\n`);
console.log();
execFileSync(process.execPath, [fileURLToPath(new URL('eval-report.mjs', import.meta.url)), out], { stdio: 'inherit' });
