// Writes every answer the demo can ask for as a file, so that the public demo runs without a server.
// The answers come from the real API: the website can never show a conclusion that the product would not give.
import { execFileSync, spawn } from 'node:child_process';
import { mkdirSync, readdirSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const web = dirname(dirname(fileURLToPath(import.meta.url)));
const root = dirname(web);
const artifacts = join(root, '.cache', 'artifacts', 'site');
const origin = 'http://127.0.0.1:5091';
const languages = readdirSync(join(web, 'src', 'i18n')).filter((name) => /^[a-z]{2}\.ts$/.test(name)).map((name) => name.slice(0, 2));

execFileSync('dotnet', ['build', join(root, 'src', 'OpsMind.Api'), '-c', 'Release', '--artifacts-path', artifacts], { stdio: 'inherit' });
const bin = join(artifacts, 'bin', 'OpsMind.Api', 'release');
const api = spawn('dotnet', ['OpsMind.Api.dll', '--urls', origin, '--RateLimit:PermitsPerMinute', '1000000'], { cwd: bin, stdio: 'ignore' });

async function get(path, language) {
  const response = await fetch(`${origin}/api/v1/incidents${path}`, { headers: { 'Accept-Language': language } });
  if (!response.ok) throw new Error(`${path}: status ${response.status}`);
  if (response.headers.get('content-language') !== language) throw new Error(`${path}: not answered in ${language}`);
  return response.json();
}

try {
  for (let attempt = 0; ; attempt++) {
    if (await fetch(`${origin}/health/ready`).then((r) => r.ok, () => false)) break;
    if (attempt === 60) throw new Error('The API did not start.');
    await new Promise((resolve) => setTimeout(resolve, 500));
  }

  let files = 0;
  for (const language of languages) {
    const save = (path, value) => {
      const file = join(web, 'dist-site', 'demo-data', language, `${path}.json`);
      mkdirSync(dirname(file), { recursive: true });
      writeFileSync(file, JSON.stringify(value));
      files++;
    };
    const incidents = await get('', language);
    save('index', incidents);
    for (const { id } of incidents) {
      const replay = await get(`/${id}/replay`, language);
      save(`${id}/replay`, replay);
      save(`${id}/turning-points`, await get(`/${id}/turning-points`, language));
      // The client only asks for moments at which evidence arrived.
      for (const at of new Set(replay.events.map((event) => event.timestampUtc))) {
        save(`${id}/analysis/${Date.parse(at)}`, await get(`/${id}/analysis?at=${encodeURIComponent(at)}`, language));
      }
    }
  }
  console.log(`Exported ${files} files in ${languages.join(', ')}.`);
} finally {
  api.kill();
}
