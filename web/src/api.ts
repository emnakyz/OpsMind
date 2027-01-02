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

// Mirrors the public contracts of OpsMind.Modules.Documents. Names, headings and texts come from files that anybody in the tenant can upload.
export interface DocumentInfo extends Origin {
  id: string;
  name: string;
  kind: 'Pdf' | 'Docx' | 'Markdown' | 'Text';
  status: 'Pending' | 'Processing' | 'Ready' | 'Failed';
  failure: 'Unreadable' | 'NoText' | 'TooLong' | 'TimedOut' | 'Crashed' | 'QuotaExceeded' | null;
  language: string | null;
  sections: number;
}

/** Two documents can have the same name, so wherever one is quoted the user also sees where it came from. */
export interface Origin {
  uploadedAtUtc: string;
  uploadedBy: string | null;
}

export interface Place {
  page?: number;
  /** Empty for the text before the first heading. */
  heading?: string;
  fromLine?: number;
  toLine?: number;
}

export interface DocumentSection {
  number: number;
  place: Place;
  text: string;
}

export interface SearchResult {
  /** False when only words were searched. */
  meaningSearched: boolean;
  results: (Origin & { documentId: string; documentName: string; place: Place; text: string; matchedBy: ('Words' | 'Meaning')[] })[];
}

export interface Answer {
  outcome: Explanation['outcome'];
  sentences: { text: string; sources: number[] }[];
  /** Everything the model was given, also without an answer. */
  sources: (Origin & { number: number; documentId: string; documentName: string; place: Place; text: string })[];
  meaningSearched: boolean;
}

export type Failure =
  | 'offline' | 'unreachable' | 'notFound' | 'tooMany' | 'signInRejected' | 'signedOut' | 'modelUnavailable' | 'modelBusy' | 'unexpected'
  | 'documentNotFound' | 'documentName' | 'documentType' | 'documentTooLarge' | 'documentTooSlow' | 'documentQuota' | 'uploadsBusy';

export class RequestError extends Error {
  readonly failure: Failure;
  /** What the server said, in the language of the request. */
  readonly detail: string | undefined;

  constructor(failure: Failure, detail?: string) {
    super(failure);
    this.failure = failure;
    this.detail = detail;
  }
}

// The public website has no server; scripts/export-demo.mjs saves the answers of the API as files.
export const EXPORTED = import.meta.env.MODE === 'site';

const urlOf = (path: string, language: string) => (EXPORTED
  ? `${import.meta.env.BASE_URL}demo-data/${language}${path || '/index'}.json`
  : `/api/v1/incidents${path}`);

async function request(url: string, language: string, failures: Partial<Record<number, Failure>>, init: RequestInit = {}) {
  const response = await fetch(url, { ...init, headers: { ...init.headers, 'Accept-Language': language } });
  if (response.status === 401) {
    dispatchEvent(new Event('opsmind:signed-out'));
    throw new RequestError('signedOut');
  }
  if (!response.ok) {
    const problem: { detail?: unknown } | null = await response.json().catch(() => null);
    throw new RequestError(failures[response.status] ?? 'unexpected', typeof problem?.detail === 'string' ? problem.detail : undefined);
  }
  return response;
}

const post = (body: object, signal: AbortSignal): RequestInit =>
  ({ method: 'POST', signal, headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(body) });

const get = async <T>(path: string, language: string, signal: AbortSignal): Promise<T> =>
  (await request(urlOf(path, language), language, { 404: 'notFound', 429: 'tooMany' }, { signal })).json();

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

export const askModel = async (id: string, at: string, question: string | null, language: string, signal: AbortSignal): Promise<Explanation> =>
  (await request(
    `/api/v1/incidents/${encodeURIComponent(id)}/explanation`, language, { 429: 'modelBusy', 503: 'modelUnavailable' }, post({ at, question }, signal),
  )).json();

const DOCUMENTS = '/api/v1/documents';

export const ACCEPTED_FILES = ['.pdf', '.docx', '.md', '.markdown', '.txt', '.log'];
const MAX_FILE_BYTES = 20 * 1024 * 1024;

export const listDocuments = async (language: string, signal: AbortSignal): Promise<DocumentInfo[]> =>
  (await request(DOCUMENTS, language, { 429: 'tooMany' }, { signal })).json();

export const loadSections = async (id: string, language: string, signal: AbortSignal): Promise<DocumentSection[]> =>
  (await request(`${DOCUMENTS}/${encodeURIComponent(id)}/sections`, language, { 404: 'documentNotFound', 429: 'tooMany' }, { signal })).json();

export const deleteDocument = (id: string, language: string) =>
  request(`${DOCUMENTS}/${encodeURIComponent(id)}`, language, { 404: 'documentNotFound', 429: 'tooMany' }, { method: 'DELETE' });

/** Returns false when the same file is there already. */
export async function uploadDocument(file: File, language: string, signal: AbortSignal) {
  // Checked here first, because the server closes the connection of a file that is too large and no reason arrives.
  if (!ACCEPTED_FILES.some((ending) => file.name.toLowerCase().endsWith(ending))) throw new RequestError('documentType');
  if (file.size > MAX_FILE_BYTES) throw new RequestError('documentTooLarge');
  const { status } = await request(DOCUMENTS, language, {
    400: 'documentName', 408: 'documentTooSlow', 409: 'documentQuota', 413: 'documentTooLarge', 415: 'documentType', 429: 'uploadsBusy',
  }, {
    method: 'POST',
    signal,
    headers: { 'Content-Type': 'application/octet-stream', 'X-File-Name': encodeURIComponent(file.name) },
    body: file,
  });
  return status === 201;
}

export const searchDocuments = async (query: string, language: string, signal: AbortSignal): Promise<SearchResult> =>
  (await request('/api/v1/search', language, { 429: 'tooMany' }, post({ query }, signal))).json();

export const askDocuments = async (question: string, language: string, signal: AbortSignal): Promise<Answer> =>
  (await request('/api/v1/answers', language, { 429: 'tooMany' }, post({ question }, signal))).json();
