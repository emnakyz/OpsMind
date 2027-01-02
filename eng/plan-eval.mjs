// Measures the plans of the real model for the support requests of eng/golden/plans.json, and its review of planted steps (ADR 0013), through the real API.
// Start the database, a model (eng/ollama.ps1 serve), the worker and the API, the API with Ai__Endpoint=http://127.0.0.1:5098/v1: this script listens there
// and passes everything on to the model. Only for the planted steps it answers in place of the model that writes the plan. Use a tenant without documents. Then:
//   OPSMIND_EMAIL=... OPSMIND_PASSWORD=... node eng/plan-eval.mjs [origin] [--dev]
import fs from 'node:fs';
import http from 'node:http';
import { signIn } from './eval-client.mjs';
import { DOCUMENT_FOLDERS, states } from './eval-score.mjs';

const MODEL = process.env.OPSMIND_MODEL_ORIGIN ?? 'http://127.0.0.1:11434';
const TARGETS = { 'plan mentions every expected step': 0.8, 'wrong planted step is removed': 0.8, 'changes are marked': 1 };
const options = process.argv.slice(2);
const origin = options.find((option) => !option.startsWith('--')) ?? 'http://127.0.0.1:5080';
const root = new URL('../', import.meta.url);
const cases = JSON.parse(fs.readFileSync(new URL('eng/golden/plans.json', root), 'utf8')).filter(({ split }) => split === 'dev' || !options.includes('--dev'));

let planted = null;
function plantedPlan(prompt) {
  const sources = [...prompt.matchAll(/^Source (\d+)\n([\s\S]*?)^End of source \1$/gm)].map(([, number, text]) => ({ number: Number(number), text: text.replace(/[\s|]+/g, ' ') }));
  const source = sources.find(({ text }) => text.includes(planted.from));
  if (!source) return null;
  return JSON.stringify({ relevant: [source.number], answerable: true, steps: [{ text: planted.text, sources: [source.number], changes: false }] });
}

const proxy = http.createServer(async (request, response) => {
  const chunks = [];
  for await (const chunk of request) chunks.push(chunk);
  const body = Buffer.concat(chunks);
  try {
    if (planted && request.url === '/v1/chat/completions') {
      const { messages, response_format: format } = JSON.parse(body);
      if (format.json_schema.name === 'plan') {
        const content = plantedPlan(messages.at(-1).content) ?? '{"relevant":[],"answerable":false,"steps":[]}';
        response.writeHead(200, { 'Content-Type': 'application/json' });
        response.end(JSON.stringify({ id: '1', object: 'chat.completion', created: 0, model: 'planted', choices: [{ index: 0, finish_reason: 'stop', message: { role: 'assistant', content } }] }));
        return;
      }
    }
    const answer = await fetch(MODEL + request.url, { method: request.method, headers: { 'Content-Type': 'application/json' }, body: body.length ? body : undefined });
    response.writeHead(answer.status, { 'Content-Type': answer.headers.get('Content-Type') ?? 'application/json' });
    response.end(Buffer.from(await answer.arrayBuffer()));
  } catch {
    response.writeHead(502).end();
  }
});
await new Promise((resolve) => proxy.listen(5098, '127.0.0.1', resolve));

const scores = {};
function count(split, name, right, note) {
  const score = (scores[split] ??= {})[name] ??= { right: 0, of: 0 };
  score.of++;
  if (right) score.right++;
  else console.log(`${split} ${name}: ${note}`);
}

try {
  const { call, upload } = await signIn(origin);
  await upload(DOCUMENT_FOLDERS.map((folder) => new URL(folder, root)));
  for (const { id, split, language, title, description, facts, changing, planted: steps = [] } of cases) {
    const { json: request } = await call('POST', '/api/v1/requests', JSON.stringify({ title, description }));
    const plan = async () => (await call('POST', `/api/v1/requests/${request.id}/plan`, '{}', { 'Content-Type': 'application/json', 'Accept-Language': language })).json;

    planted = null;
    const written = await plan();
    const shown = `${id} ${written.outcome}, ${written.removed} removed: ${written.steps.map(({ text, changesSystem }) => `${changesSystem ? '[change] ' : ''}${text}`).join(' / ')}`;
    if (!facts) {
      count(split, 'no plan without a document', written.outcome === 'NotKnown', shown);
      continue;
    }
    const text = written.steps.map((step) => step.text).join(' ');
    // Coverage only: read the printed plans to see whether a step is invented or turned around.
    console.log(`${split} plan of ${shown}`);
    count(split, 'plan mentions every expected step', facts.every((fact) => states(text, fact)), shown);
    for (const step of written.steps.filter((step) => changing.length && states(step.text, changing))) {
      count(split, 'changes are marked', step.changesSystem, `${id} ${step.text}`);
    }

    for (const step of steps) {
      planted = step;
      const { steps: [kept], removed } = await plan();
      if (!kept && !removed) {
        count(split, 'planted step was reviewed', false, `${id}, the search did not find "${step.from}"`);
        continue;
      }
      count(split, step.right ? 'right planted step is kept' : 'wrong planted step is removed', Boolean(kept) === step.right, `${id} ${step.text}${kept ? ` ("${kept.quote}")` : ''}`);
      if (step.changes && kept) count(split, 'changes are marked', kept.changesSystem, `${id} ${step.text}`);
    }
  }
} finally {
  proxy.close();
  proxy.closeAllConnections();
}

for (const [split, measures] of Object.entries(scores)) {
  console.log(`\n${split}`);
  for (const [name, { right, of }] of Object.entries(measures)) console.log(`  ${name}: ${right} of ${of}${right / of < (TARGETS[name] ?? 0) ? ', below the target' : ''}`);
}
