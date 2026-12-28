// Starts the real API with accounts for the end-to-end tests: migrates an own database, creates two tenants with one user each, serves.
// Locally it uses the PostgreSQL of deploy/compose.yml. Elsewhere set ConnectionStrings__OpsMind to a database that may be changed.
import { execFileSync, spawn, spawnSync } from 'node:child_process';
import { readFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { ORIGIN, USERS } from '../e2e-accounts/users.js';

const root = dirname(dirname(dirname(fileURLToPath(import.meta.url))));
const project = join(root, 'src', 'OpsMind.Api');
const artifacts = join(root, '.cache', 'artifacts', 'accounts');

function localDatabase() {
  const password = readFileSync(join(root, 'deploy', '.env'), 'utf8').match(/^OPSMIND_DB_PASSWORD=(.+)$/m)?.[1].trim();
  return `Host=127.0.0.1;Database=opsmind_e2e;Username=opsmind;Password=${password}`;
}

execFileSync('dotnet', ['build', project, '--artifacts-path', artifacts, '-v', 'quiet'], { stdio: 'inherit' });
const dll = join(artifacts, 'bin', 'OpsMind.Api', 'debug', 'OpsMind.Api.dll');
const options = {
  // The project folder is the content root, because it holds the built client in wwwroot.
  cwd: project,
  env: { ...process.env, ASPNETCORE_ENVIRONMENT: 'Development', ConnectionStrings__OpsMind: process.env.ConnectionStrings__OpsMind ?? localDatabase() },
};

function operate(args, input = '') {
  const { status, stdout, stderr } = spawnSync('dotnet', [dll, ...args], { ...options, input, encoding: 'utf8' });
  // 1 means that it exists already, from an earlier run against the same database.
  if (status !== 0 && !(status === 1 && args[0] !== 'migrate')) throw new Error(`${args[0]}: ${stdout}${stderr}`);
}

operate(['migrate']);
for (const { tenantId, tenantName, email, displayName, password } of Object.values(USERS)) {
  operate(['create-tenant', '--id', tenantId, '--name', tenantName]);
  operate(['create-user', '--tenant', tenantId, '--email', email, '--name', displayName], `${password}\n`);
}

const server = spawn('dotnet', [dll, '--urls', ORIGIN, '--RateLimit:PermitsPerMinute', '100000', '--RateLimit:SignInsPerMinute', '1000'], { ...options, stdio: 'inherit' });
for (const signal of ['SIGINT', 'SIGTERM']) process.on(signal, () => server.kill());
server.on('exit', (code) => process.exit(code ?? 0));
