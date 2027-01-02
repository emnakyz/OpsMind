// What the evaluations share: a session at the real API, and documents that are ready and embedded.
import fs from 'node:fs';

const waitMinutes = 10;
const pause = (seconds) => new Promise((resolve) => setTimeout(resolve, seconds * 1000));

export async function signIn(origin) {
  const { OPSMIND_EMAIL: email, OPSMIND_PASSWORD: password } = process.env;
  if (!email || !password) throw new Error('Set OPSMIND_EMAIL and OPSMIND_PASSWORD to an account of a tenant for tests.');
  let cookie = '';

  /** @returns The response and the milliseconds it took. Waits when the API says that there were too many requests. */
  async function call(method, path, body, headers = { 'Content-Type': 'application/json' }) {
    for (;;) {
      const start = performance.now();
      const response = await fetch(origin + path, { method, body, headers: { ...headers, Cookie: cookie } });
      if (response.status !== 429) {
        if (!response.ok) throw new Error(`${method} ${path}: ${response.status} ${await response.text()}`);
        const json = await response.json();
        return { json, response, milliseconds: performance.now() - start };
      }
      await pause(5);
    }
  }

  const { json: session, response } = await call('POST', '/api/v1/session', JSON.stringify({ email, password }));
  cookie = response.headers.getSetCookie().at(-1).split(';')[0];

  const search = async (query) => (await call('POST', '/api/v1/search', JSON.stringify({ query }))).json;
  const list = async () => (await call('GET', '/api/v1/documents')).json;

  async function waitFor(what, isDone) {
    for (const end = Date.now() + waitMinutes * 60_000; !(await isDone()); await pause(2)) {
      if (Date.now() > end) throw new Error(`Gave up waiting until ${what}. Is the worker running with the same settings as the API?`);
    }
  }

  /** @param folders URLs of folders with documents. @returns The names of other documents of the tenant. */
  async function upload(folders, { meaning = true } = {}) {
    const files = new Map(folders.flatMap((folder) => fs.readdirSync(folder).filter((name) => name !== 'README.md').map((name) => [name, new URL(name, folder)])));
    const known = new Set((await list()).map((document) => document.name));
    for (const [name, file] of files) {
      if (!known.has(name)) {
        await call('POST', '/api/v1/documents', fs.readFileSync(file), { 'Content-Type': 'application/octet-stream', 'X-File-Name': encodeURIComponent(name) });
      }
    }

    await waitFor('the samples are ready', async () => {
      const mine = (await list()).filter((document) => files.has(document.name));
      const failed = mine.find((document) => document.status === 'Failed');
      if (failed) throw new Error(`${failed.name} failed: ${failed.failure}`);
      return mine.every((document) => document.status === 'Ready');
    });

    if (meaning) {
      await waitFor('the API reaches the model', async () => (await search('test')).meaningSearched);
      // A section asked with its own text is found by meaning as soon as it has its vector.
      for (const { id, name } of (await list()).filter((document) => files.has(document.name))) {
        const last = (await call('GET', `/api/v1/documents/${id}/sections`)).json.at(-1).text.slice(0, 300);
        await waitFor(`${name} is embedded`, async () => (await search(last)).results.some((hit) => hit.documentId === id && hit.matchedBy.includes('Meaning')));
      }
    }

    return [...known].filter((name) => !files.has(name));
  }

  return { session, call, upload };
}
