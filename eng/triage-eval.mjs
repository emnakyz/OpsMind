// Measures how the real model sorts the synthetic support requests of eng/golden/requests.json (ADR 0013), through the real API.
// Start the database, a model (eng/ollama.ps1 serve) and the API with Ai__Endpoint and Ai__Model. Then:
//   OPSMIND_EMAIL=... OPSMIND_PASSWORD=... node eng/triage-eval.mjs [origin] [--dev]
// --dev asks only the requests for tuning. It adds the requests to the tenant, so use one for tests.
import fs from 'node:fs';
import { signIn } from './eval-client.mjs';

const TARGET = 0.8;
const options = process.argv.slice(2);
const origin = options.find((option) => !option.startsWith('--')) ?? 'http://127.0.0.1:5080';
const requests = JSON.parse(fs.readFileSync(new URL('golden/requests.json', import.meta.url), 'utf8')).filter(({ split }) => split === 'dev' || !options.includes('--dev'));

// Written again from the table of the ADR and not taken from the API, whose rule is measured too.
const PRIORITIES = { Many: { Stopped: 'P1', Hindered: 'P2', Works: 'P3' }, Several: { Stopped: 'P2', Hindered: 'P3', Works: 'P4' }, One: { Stopped: 'P3', Hindered: 'P4', Works: 'P4' } };
function priorityOf({ category, affected, work }) {
  const priority = PRIORITIES[affected]?.[work] ?? null;
  return category === 'Security' && priority !== 'P1' ? 'P2' : priority;
}

const { call } = await signIn(origin);
const results = [];
for (const expected of requests) {
  const { id, title, description } = expected;
  const { json: created } = await call('POST', '/api/v1/requests', JSON.stringify({ title, description }));
  const { json: { proposal }, milliseconds } = await call('POST', `/api/v1/requests/${created.id}/proposal`, '{}');
  const right = {
    category: proposal.category === expected.category,
    affected: (proposal.affected ?? 'NotStated') === expected.affected,
    work: (proposal.work ?? 'NotStated') === expected.work,
    priority: proposal.priority === priorityOf(expected),
  };
  results.push({ split: expected.split, right, seconds: milliseconds / 1000 });
  const wrong = Object.keys(right).filter((name) => !right[name]);
  if (wrong.length) {
    const wanted = { ...expected, priority: priorityOf(expected) };
    console.log(`${expected.split} ${id}: ${wrong.map((name) => `${name} ${proposal[name]} instead of ${wanted[name]} ("${proposal[`${name}Quote`] ?? ''}")`).join(', ')}`);
  }
}

console.log();
for (const split of ['test', 'dev']) {
  const mine = results.filter((result) => result.split === split);
  if (!mine.length) continue;
  console.log(`${split}, ${mine.length} requests, median ${mine.map(({ seconds }) => seconds).sort((a, b) => a - b)[mine.length >> 1].toFixed(1)} s`);
  for (const name of Object.keys(mine[0].right)) {
    const count = mine.filter(({ right }) => right[name]).length;
    console.log(`  ${name}: ${count} of ${mine.length}${['category', 'priority'].includes(name) && count / mine.length < TARGET ? ', below the target' : ''}`);
  }
}
