// Feeds AGENT_DASHBOARD.html. No dependencies, no server; output stays in the git-ignored .agent-dashboard/ folder.
//
//   node eng/agent-dashboard.mjs agents.sec name=Security status=Running task="Threat model" -- tasks.0.4 status=Completed
//   node eng/agent-dashboard.mjs watch
//
// state.js holds what the coordinator reports. live.js holds what can be measured: last pushed commit,
// token usage and agent activity. They are separate files so that `watch` can never overwrite a report.
import { execFileSync } from 'node:child_process';
import { existsSync, mkdirSync, readdirSync, readFileSync, renameSync, statSync, writeFileSync } from 'node:fs';
import { homedir } from 'node:os';
import { basename, dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const root = dirname(dirname(fileURLToPath(import.meta.url)));
const outDir = join(root, '.agent-dashboard');
const sections = ['agents', 'tasks', 'blockers', 'tests', 'security', 'milestones', 'release'];
const statuses = ['Pending', 'Running', 'Reviewing', 'Testing', 'Blocked', 'Completed', 'Failed'];

const fileFor = name => join(outDir, `${name}.js`);

function read(name) {
  if (!existsSync(fileFor(name))) return {};
  return JSON.parse(readFileSync(fileFor(name), 'utf8').replace(/^window\.\w+ = /, '').replace(/;\s*$/, ''));
}

function write(name, value) {
  mkdirSync(outDir, { recursive: true });
  // Rename is atomic, so the page never loads a half-written file.
  // An own file for each process: a report can run while the watcher measures.
  const temporary = `${fileFor(name)}.${process.pid}.tmp`;
  writeFileSync(temporary, `window.${name} = ${JSON.stringify(value, null, 1)};\n`);
  // Windows refuses while another process or the browser has the file open, which takes milliseconds.
  for (let attempt = 1; ; attempt++) {
    try {
      return renameSync(temporary, fileFor(name));
    } catch (error) {
      if (attempt === 50 || !['EPERM', 'EBUSY', 'EACCES'].includes(error.code)) throw error;
      Atomics.wait(new Int32Array(new SharedArrayBuffer(4)), 0, 0, 20);
    }
  }
}

function report(args) {
  const state = read('state');
  const now = new Date().toISOString();
  let entry;
  for (const arg of args) {
    if (arg === '--') continue;
    const [, key, value] = arg.match(/^(\w+)=(.*)$/s) ?? [];
    if (!key) {
      const [section, ...id] = arg.split('.');
      if (!sections.includes(section) || !id.length) throw new Error(`Expected <section>.<id>, got "${arg}"`);
      entry = ((state[section] ??= {})[id.join('.')] ??= { startedAt: now });
      entry.updatedAt = now;
      continue;
    }
    if (!entry) throw new Error(`"${arg}" has no preceding <section>.<id>`);
    if (key === 'status' && !statuses.includes(value)) throw new Error(`Unknown status "${value}"`);
    // Work that was only queued starts now, not when it was listed.
    if (key === 'status' && entry.status === 'Pending' && value !== 'Pending') entry.startedAt = now;
    entry[key] = value;
  }
  state.updatedAt = now;
  write('state', state);
}

const emptyUsage = () => ({ input: 0, cacheWrite: 0, cacheRead: 0, output: 0 });

function usageOf(transcript) {
  // One response spans several lines with the same message id; only the last usage per id counts.
  const byMessage = new Map();
  for (const line of readFileSync(transcript, 'utf8').split('\n')) {
    if (!line.includes('"usage"')) continue;
    try {
      const { message } = JSON.parse(line);
      if (message?.usage) byMessage.set(message.id, message.usage);
    } catch { /* the last line may still be being written */ }
  }
  const total = emptyUsage();
  for (const usage of byMessage.values()) {
    total.input += usage.input_tokens ?? 0;
    total.cacheWrite += usage.cache_creation_input_tokens ?? 0;
    total.cacheRead += usage.cache_read_input_tokens ?? 0;
    total.output += usage.output_tokens ?? 0;
  }
  return total;
}

function transcripts() {
  const dir = join(homedir(), '.claude', 'projects', root.replace(/[^a-zA-Z0-9]/g, '-'));
  if (!existsSync(dir)) return null;
  const main = readdirSync(dir).filter(f => f.endsWith('.jsonl')).map(f => join(dir, f))
    .sort((a, b) => statSync(b).mtimeMs - statSync(a).mtimeMs)[0];
  if (!main) return null;
  const subDir = join(main.replace(/\.jsonl$/, ''), 'subagents');
  const subagents = existsSync(subDir) ? readdirSync(subDir).filter(f => f.endsWith('.jsonl')).map(f => join(subDir, f)) : [];
  return { main, subagents };
}

function measure() {
  const live = { measuredAt: new Date().toISOString(), commit: null, usage: null, agents: {} };
  try {
    const [hash, date, subject] = execFileSync('git', ['log', '-1', '--format=%h%x1f%cI%x1f%s', '@{upstream}'],
      { cwd: root, encoding: 'utf8', stdio: ['ignore', 'pipe', 'ignore'] }).trim().split('\x1f');
    live.commit = { hash, date, subject };
  } catch { /* no upstream: shown as N/A */ }

  const files = transcripts();
  if (files) {
    const subagents = emptyUsage();
    for (const file of files.subagents) {
      const usage = usageOf(file);
      for (const key in subagents) subagents[key] += usage[key];
      live.agents[basename(file, '.jsonl').replace(/^agent-/, '')] = { lastActivityAt: statSync(file).mtime.toISOString(), usage };
    }
    live.usage = { coordinator: usageOf(files.main), subagents };
  }
  write('live', live);
}

const args = process.argv.slice(2);
if (args[0] === 'watch') {
  measure();
  setInterval(measure, 15_000);
} else {
  if (args.length) report(args);
  measure();
}
