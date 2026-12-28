import type { Analysis, Hypothesis } from './api';
import { shortId, statusText } from './format';

interface Props {
  analysis: Analysis;
  onCite: (evidenceId: string) => void;
}

const supported = ({ hypotheses }: Analysis) => hypotheses.find(({ status }) => status === 'Supported');

export const verdictOf = (analysis: Analysis) => supported(analysis)?.title ?? 'Not enough evidence to name a cause';

const ORDER = { Supported: 0, Open: 1, Contradicted: 2 };

export function AnalysisPanel({ analysis, onCite }: Props) {
  const { hypotheses, missingEvidence, recommendedSteps, similarIncidents } = analysis;
  const cause = supported(analysis);
  const cite = (ids: string[]) => <Citations ids={ids} onCite={onCite} />;

  return (
    <section className="analysis" aria-label="Analysis">
      <div className={`verdict ${analysis.outcome}`}>
        <h2>{verdictOf(analysis)}</h2>
        <p>
          {cause ? 'Every piece of evidence this rule requires has been seen, and nothing contradicts it.'
            : hypotheses.length === 0 ? 'Nothing recorded so far points to a cause the rules know.'
              : 'OpsMind does not guess. This is what is still missing:'}
        </p>
        {!cause && hypotheses.length > 0 && <ul>{missingEvidence.map((text) => <li key={text}>{text}</li>)}</ul>}
      </div>

      {hypotheses.length > 0 && (
        <>
          <h2>Hypotheses</h2>
          <ul className="hypotheses">
            {hypotheses.toSorted((a, b) => ORDER[a.status] - ORDER[b.status]).map((hypothesis) => (
              <HypothesisItem key={hypothesis.id} hypothesis={hypothesis} cite={cite} />
            ))}
          </ul>
        </>
      )}

      {recommendedSteps.length > 0 && (
        <>
          <h2>Suggested next steps</h2>
          <ul className="steps">
            {recommendedSteps.map((step) => (
              <li key={step.id}>
                <p>{step.description}</p>
                <p className="because">
                  {step.requiresApproval && <strong className="approval">Changes a system: a person must approve it</strong>}
                  <span>Because of {cite(step.evidenceIds)}</span>
                </p>
              </li>
            ))}
          </ul>
        </>
      )}

      {similarIncidents.length > 0 && (
        <>
          <h2>Seen before</h2>
          <ul className="similar">
            {similarIncidents.map((past) => (
              <li key={past.incidentId}>
                <h3>{past.incidentId}: {past.title}</h3>
                <p>Recorded cause: {past.recordedCause}</p>
                <p className="because">In common: {past.sharedSignals.map(({ signal }) => signal.replaceAll('-', ' ')).join(', ')}</p>
              </li>
            ))}
          </ul>
        </>
      )}
    </section>
  );
}

function HypothesisItem({ hypothesis, cite }: { hypothesis: Hypothesis; cite: (ids: string[]) => React.ReactNode }) {
  const { title, status, supportingEvidenceIds: supporting, contradictingEvidenceIds: contradicting } = hypothesis;
  return (
    <li>
      <span className={`status ${status}`}>{statusText[status]}</span>
      <h3>{title}</h3>
      {supporting.length > 0 && <p className="because">For: {cite(supporting)}</p>}
      {contradicting.length > 0 && <p className="because">Against: {cite(contradicting)}</p>}
    </li>
  );
}

function Citations({ ids, onCite }: { ids: string[]; onCite: (id: string) => void }) {
  return (
    <span className="citations">
      {ids.map((id) => (
        <button key={id} type="button" aria-label={`Show evidence ${shortId(id)}`} onClick={() => onCite(id)}>{shortId(id)}</button>
      ))}
    </span>
  );
}
