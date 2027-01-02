import { spawnSync } from 'node:child_process';

/**
 * Starts the server of the accounts suite with another database. Ended after a while in case it does not refuse.
 * @param {string} connectionString
 */
export function startAccountsServer(connectionString) {
  const { status, stderr } = spawnSync(process.execPath, ['scripts/accounts-server.mjs'], {
    env: { ...process.env, ConnectionStrings__OpsMind: connectionString }, encoding: 'utf8', timeout: 10_000,
  });
  return { status, stderr };
}

/**
 * A file for setInputFiles. JavaScript, because the types of Node are not installed.
 * @param {string} name
 * @param {string} text
 */
export const textFile = (name, text) => ({ name, mimeType: 'text/plain', buffer: Buffer.from(text) });
