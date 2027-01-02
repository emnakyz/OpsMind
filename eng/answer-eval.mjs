// Measures the answers from documents (ADR 0011) through the real API: does it answer from the right document, and nothing else?
// Start everything as for eng/search-eval.mjs, the API also with Ai__Model, and run that script first: it uploads the samples and waits until they are embedded. Then:
//   OPSMIND_EMAIL=... OPSMIND_PASSWORD=... node eng/answer-eval.mjs <questions.json> [origin]
// The file holds { "answerable": [[language, question, start of the document name], ...], "unanswerable": [[language, question], ...] }.
// eng/answer-questions.json is for tuning. Targets are measured with questions that were never used for that.
// The limit of 10 answers per minute makes it wait. RateLimit__AnswersPerMinute=1000 for the API avoids that.
import fs from 'node:fs';

const [file, origin = 'http://127.0.0.1:5080'] = process.argv.slice(2);
const { OPSMIND_EMAIL: email, OPSMIND_PASSWORD: password } = process.env;
if (!file) throw new Error('Name the file with the questions.');
if (!email || !password) throw new Error('Set OPSMIND_EMAIL and OPSMIND_PASSWORD to an account of a tenant for tests.');
const { answerable, unanswerable } = JSON.parse(fs.readFileSync(file, 'utf8'));

const pause = (seconds) => new Promise((resolve) => setTimeout(resolve, seconds * 1000));
let cookie = '';
let seconds = 0;

async function call(method, path, body, language = 'en') {
  for (;;) {
    const start = performance.now();
    const response = await fetch(origin + path, {
      method,
      body: body && JSON.stringify(body),
      headers: { ...(body && { 'Content-Type': 'application/json' }), 'Accept-Language': language, Cookie: cookie },
    });
    if (response.status !== 429) {
      if (!response.ok) throw new Error(`${method} ${path}: ${response.status} ${await response.text()}`);
      const json = await response.json();
      seconds = (performance.now() - start) / 1000;
      return { json, response };
    }
    await pause(5);
  }
}

const session = await call('POST', '/api/v1/session', { email, password });
cookie = session.response.headers.getSetCookie().at(-1).split(';')[0];
if (!session.json.answers) throw new Error('The API has no language model. Start it with Ai__Endpoint and Ai__Model.');

const ready = (await call('GET', '/api/v1/documents')).json.filter((document) => document.status === 'Ready').map((document) => document.name);
const missing = answerable.find(([, , document]) => !ready.some((name) => name.startsWith(document)));
if (missing) throw new Error(`No document is ready whose name starts with ${missing[2]}. Run eng/search-eval.mjs first.`);

const score = { answered: 0, refused: 0, discarded: 0, sentences: 0, sourced: 0, wordsOnly: 0 };
const times = [];
for (const [language, question, expected] of [...answerable, ...unanswerable]) {
  const { outcome, sentences, sources, meaningSearched } = (await call('POST', '/api/v1/answers', { question }, language)).json;
  times.push(seconds);
  const nameOf = (number) => sources.find((source) => source.number === number)?.documentName;
  const good = expected
    ? outcome === 'Answered' && sentences.some((sentence) => sentence.sources.some((number) => nameOf(number)?.startsWith(expected)))
    : outcome === 'NotKnown';
  score[expected ? 'answered' : 'refused'] += good;
  score.discarded += outcome === 'Discarded';
  score.wordsOnly += !meaningSearched;
  score.sentences += sentences.length;
  score.sourced += sentences.filter((sentence) => sentence.sources.length > 0 && sentence.sources.every(nameOf)).length;
  console.log(`${good ? 'ok  ' : 'MISS'} ${language} ${question} -> ${outcome}, ${seconds.toFixed(1)} s`);
  for (const sentence of sentences) console.log(`       ${sentence.text} [${[...new Set(sentence.sources.map(nameOf))].join(', ')}]`);
}

const share = (count, total) => `${count} of ${total}${total ? ` (${Math.round((100 * count) / total)} %)` : ''}`;
times.sort((a, b) => a - b);
console.log(`\nAnswered from the right document: ${share(score.answered, answerable.length)}. Unanswerable and refused: ${share(score.refused, unanswerable.length)}.`);
console.log(`Discarded by the check: ${score.discarded}. Sentences with a source: ${share(score.sourced, score.sentences)}.`);
if (score.wordsOnly) console.log(`Note: ${score.wordsOnly} questions were searched by words only.`);
console.log(`Seconds: median ${times[times.length >> 1].toFixed(1)}, slowest ${times.at(-1).toFixed(1)}.`);
