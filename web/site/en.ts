import type { SiteMessages } from './tr';

export const en: SiteMessages = {
  headline: 'Replay an incident with only what you knew at the time',
  intro:
    'OpsMind rewinds an IT incident minute by minute. For every moment it shows the evidence at hand, the open hypotheses and what is still missing. Without enough evidence it names no cause.',
  openDemo: 'Open the demo',
  viewSource: 'Source code',
  tryIt: 'Drag the timeline. This is the product itself.',
  promises: 'It does not pretend to be certain',
  promise: [
    ['Evidence, not percentages', 'Instead of an invented confidence score, every hypothesis stands next to the evidence that supports it, contradicts it or is still missing. Each piece links to its own record.'],
    ['No hindsight', 'The analysis for 14:08 cannot see the log line from 14:09. In a review, “why did nobody notice?” is then asked about what could really be seen.'],
    ['A person has the last word', 'Every step that changes a system is marked and waits for a person to approve it. OpsMind suggests what to investigate and never intervenes by itself.'],
  ],
  statusTitle: 'What works today and what comes next',
  statusIntro: 'OpsMind is early in development. This is plainly what is ready and what is not.',
  working: 'Working',
  workingItems: [
    'Incident Replay: timeline, evidence, hypotheses, turning points',
    'Rule-based analysis and similar past incidents',
    'Interface, API and analysis texts in Turkish and English',
    'Tests that guard module boundaries, CI and a secret scan',
  ],
  planned: 'Planned',
  plannedItems: [
    'Authentication and tenant isolation',
    'Answers with sources from PDF, DOCX, Markdown and log files',
    'Search across Turkish and English documents',
    'Investigation supported by a language model, and approved tool calls',
  ],
  runTitle: 'Run it on your own computer',
  runIntro: 'You need the .NET 10 SDK and Node.js. No account or API key.',
  sourceLabel: 'Setup commands',
  footer: 'All incidents, systems and logs are synthetic. The demo sends no data anywhere.',
  roadmap: 'Roadmap',
  security: 'Security',
  contributing: 'Contributing',
};
