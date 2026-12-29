// Mirrors the public contracts of OpsMind.Modules.Incidents.
export type Severity = 'Info' | 'Warning' | 'Error' | 'Critical';
export type EventKind = 'Alert' | 'Log' | 'Metric' | 'Deployment' | 'HumanAction' | 'Resolution';
export type HypothesisStatus = 'Open' | 'Supported' | 'Contradicted';

export interface IncidentSummary {
  id: string;
  title: string;
  service: string;
  severity: Severity;
  startedAtUtc: string;
  resolvedAtUtc: string;
}

export interface TimelineEvent {
  evidenceId: string;
  timestampUtc: string;
  kind: EventKind;
  source: string;
  severity: Severity;
  message: string;
}

export interface Replay {
  incident: IncidentSummary;
  events: TimelineEvent[];
}

export interface TurningPoint {
  timestampUtc: string;
  hypothesisId: string;
  hypothesisTitle: string;
  status: HypothesisStatus;
  evidenceIds: string[];
}

export interface Hypothesis {
  id: string;
  title: string;
  status: HypothesisStatus;
  supportingEvidenceIds: string[];
  contradictingEvidenceIds: string[];
  missingEvidence: string[];
}

export interface Analysis {
  asOfUtc: string;
  mode: 'RuleBasedDemo';
  outcome: 'InsufficientEvidence' | 'CauseSupported';
  hypotheses: Hypothesis[];
  missingEvidence: string[];
  similarIncidents: {
    incidentId: string;
    title: string;
    recordedCause: string;
    sharedSignals: { signal: string; label: string }[];
  }[];
  recommendedSteps: {
    id: string;
    description: string;
    evidenceIds: string[];
    requiresApproval: boolean;
  }[];
}

export interface Explanation {
  outcome: 'Answered' | 'NotKnown' | 'Discarded';
  sentences: { text: string; evidenceIds: string[] }[];
}

export type Failure = 'offline' | 'unreachable' | 'notFound' | 'tooMany' | 'signInRejected' | 'signedOut' | 'modelUnavailable' | 'modelBusy' | 'unexpected';

export class RequestError extends Error {
  readonly failure: Failure;

  constructor(failure: Failure) {
    super(failure);
    this.failure = failure;
  }
}

// The public website has no server; scripts/export-demo.mjs saves the answers of the API as files.
export const EXPORTED = import.meta.env.MODE === 'site';

const urlOf = (path: string, language: string) => (EXPORTED
  ? `${import.meta.env.BASE_URL}demo-data/${language}${path || '/index'}.json`
  : `/api/v1/incidents${path}`);

function refuseWithoutSession({ status }: Response) {
  if (status !== 401) return;
  dispatchEvent(new Event('opsmind:signed-out'));
  throw new RequestError('signedOut');
}

async function get<T>(path: string, language: string, signal: AbortSignal): Promise<T> {
  const response = await fetch(urlOf(path, language), { signal, headers: { 'Accept-Language': language } });
  refuseWithoutSession(response);
  if (!response.ok) {
    throw new RequestError(response.status === 404 ? 'notFound' : response.status === 429 ? 'tooMany' : 'unexpected');
  }
  return response.json() as Promise<T>;
}

export function failureOf(error: unknown): Failure {
  if (!navigator.onLine) return 'offline';
  // fetch reports an unreachable server as a TypeError.
  if (error instanceof TypeError) return 'unreachable';
  return error instanceof RequestError ? error.failure : 'unexpected';
}

export const listIncidents = (language: string, signal: AbortSignal) => get<IncidentSummary[]>('', language, signal);

export async function loadIncident(id: string, language: string, signal: AbortSignal) {
  const path = `/${encodeURIComponent(id)}`;
  const [replay, turningPoints] = await Promise.all([
    get<Replay>(`${path}/replay`, language, signal),
    get<TurningPoint[]>(`${path}/turning-points`, language, signal),
  ]);
  return { ...replay, turningPoints };
}

export const loadAnalysis = (id: string, at: string, language: string, signal: AbortSignal) =>
  get<Analysis>(`/${encodeURIComponent(id)}/analysis${EXPORTED ? `/${Date.parse(at)}` : `?at=${encodeURIComponent(at)}`}`, language, signal);

export async function askModel(id: string, at: string, question: string | null, language: string, signal: AbortSignal): Promise<Explanation> {
  const response = await fetch(`/api/v1/incidents/${encodeURIComponent(id)}/explanation`, {
    method: 'POST',
    signal,
    headers: { 'Accept-Language': language, 'Content-Type': 'application/json' },
    body: JSON.stringify({ at, question }),
  });
  refuseWithoutSession(response);
  if (!response.ok) {
    throw new RequestError(response.status === 503 ? 'modelUnavailable' : response.status === 429 ? 'modelBusy' : 'unexpected');
  }
  return response.json() as Promise<Explanation>;
}
