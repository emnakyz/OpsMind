import type { HypothesisStatus } from './api';

const time = new Intl.DateTimeFormat('en-GB', { hour: '2-digit', minute: '2-digit', timeZone: 'UTC' });
const day = new Intl.DateTimeFormat('en-GB', { day: 'numeric', month: 'long', year: 'numeric', timeZone: 'UTC' });

export const clock = (at: number | string) => time.format(new Date(at));
export const date = (at: string) => day.format(new Date(at));
export const shortId = (evidenceId: string) => evidenceId.slice(evidenceId.lastIndexOf('-') + 1);

export const statusText: Record<HypothesisStatus, string> = {
  Open: 'Open question',
  Supported: 'Supported',
  Contradicted: 'Ruled out',
};
