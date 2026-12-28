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
    sharedSignals: { signal: string }[];
  }[];
  recommendedSteps: {
    id: string;
    description: string;
    evidenceIds: string[];
    requiresApproval: boolean;
  }[];
}

async function get<T>(path: string, signal: AbortSignal): Promise<T> {
  const response = await fetch(`/api/v1/incidents${path}`, { signal });
  if (!response.ok) {
    throw new Error(
      response.status === 404 ? 'This incident does not exist.'
        : response.status === 429 ? 'Too many requests. Wait a minute and try again.'
          : `The server answered with status ${response.status}.`,
    );
  }
  return response.json() as Promise<T>;
}

export const listIncidents = (signal: AbortSignal) => get<IncidentSummary[]>('', signal);

export async function loadIncident(id: string, signal: AbortSignal) {
  const path = `/${encodeURIComponent(id)}`;
  const [replay, turningPoints] = await Promise.all([
    get<Replay>(`${path}/replay`, signal),
    get<TurningPoint[]>(`${path}/turning-points`, signal),
  ]);
  return { ...replay, turningPoints };
}

export const loadAnalysis = (id: string, at: string, signal: AbortSignal) =>
  get<Analysis>(`/${encodeURIComponent(id)}/analysis?at=${encodeURIComponent(at)}`, signal);
