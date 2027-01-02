// An OpenAI-compatible server for the end-to-end tests. The same request always gets the same answer, and no model is involved.
import { createServer } from 'node:http';

const DIMENSIONS = 1024;

// Texts about the same topic point in the same direction, in either language. Everything else points somewhere of its own.
const TOPICS = [/certif|sertifika/i, /\bvpn\b/i, /payment|ödeme/i];

function embed(text) {
  const vector = new Float32Array(DIMENSIONS);
  TOPICS.forEach((topic, index) => { if (topic.test(text)) vector[index] = 1; });
  if (!vector.includes(1)) {
    const hash = [...text].reduce((sum, character) => (sum * 31 + character.codePointAt(0)) % 900, 7);
    vector[TOPICS.length + hash] = 1;
  }
  return vector;
}

// What the server asks is in Answerer.cs: numbered sources, then the question.
function answer(messages) {
  const english = messages[0].content.includes('Answer in English');
  const request = messages[1].content;
  const question = request.slice(request.lastIndexOf('\nQuestion: '));
  const sources = request.split(/^Source \d+$/m).slice(1);
  const numberOf = (part) => sources.findIndex((source) => source.includes(part)) + 1;
  const say = (text, source) => ({ relevant: [source], answerable: true, sentences: [{ text, sources: [source] }] });

  if (/yenilenir|renewed/.test(question)) {
    return say(english ? 'Certificates are renewed 30 days before they expire.' : 'Sertifikalar, süreleri dolmadan 30 gün önce yenilenir.', numberOf('30 days before'));
  }
  // A source that was never given: the server must discard it.
  if (/uydur/.test(question)) return say('Uydurulmuş bir yanıt.', 99);
  if (/bakım/.test(question)) return say('Önce <img src=x onerror=alert(1)> <b>bakım</b> ekibini arayın.', numberOf('onerror'));
  return { relevant: [], answerable: false, sentences: [{ text: 'Not known.', sources: [] }] };
}

function respond(path, body) {
  if (path.endsWith('/embeddings')) {
    return {
      object: 'list',
      model: body.model,
      data: [body.input].flat().map((text, index) => {
        const vector = embed(text);
        return { object: 'embedding', index, embedding: body.encoding_format === 'base64' ? Buffer.from(vector.buffer).toString('base64') : [...vector] };
      }),
      usage: { prompt_tokens: 1, total_tokens: 1 },
    };
  }
  return {
    id: 'fake',
    object: 'chat.completion',
    created: 0,
    model: body.model,
    choices: [{ index: 0, finish_reason: 'stop', message: { role: 'assistant', content: JSON.stringify(answer(body.messages)) } }],
    usage: { prompt_tokens: 1, completion_tokens: 1, total_tokens: 2 },
  };
}

export const startFakeModel = (port) => createServer(async (request, response) => {
  const chunks = [];
  for await (const chunk of request) chunks.push(chunk);
  response.setHeader('Content-Type', 'application/json');
  response.end(JSON.stringify(respond(request.url, JSON.parse(Buffer.concat(chunks).toString('utf8')))));
}).listen(port, '127.0.0.1');
