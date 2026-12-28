import type { Analysis, Hypothesis } from './api';
import { shortId } from './format';
import { useLanguage } from './i18n';

interface Props {
  analysis: Analysis;
  onCite: (evidenceId: string) => void;
}

const supported = ({ hypotheses }: Analysis) => hypotheses.find(({ status }) => status === 'Supported');

export const verdictOf = (analysis: Analysis) => supported(analysis)?.title;

const ORDER = { Supported: 0, Open: 1, Contradicted: 2 };

export function AnalysisPanel({ analysis, onCite }: Props) {
  const { t } = useLanguage();
  const { hypotheses, missingEvidence, recommendedSteps, similarIncidents } = analysis;
  const cause = supported(analysis);
  const cite = (ids: string[]) => <Citations ids={ids} onCite={onCite} />;

  return (
    <section className="analysis" aria-label={t.analysis}>
      <div className={`verdict ${analysis.outcome}`}>
        <h2>{cause?.title ?? t.noCause}</h2>
        <p>
          {cause ? t.causeDetail
            : hypotheses.length === 0 ? t.nothingKnown
              : t.stillMissing}
        </p>
        {!cause && hypotheses.length > 0 && <ul>{missingEvidence.map((text) => <li key={text}>{text}</li>)}</ul>}
      </div>

      {hypotheses.length > 0 && (
        <>
          <h2>{t.hypotheses}</h2>
          <ul className="hypotheses">
            {hypotheses.toSorted((a, b) => ORDER[a.status] - ORDER[b.status]).map((hypothesis) => (
              <HypothesisItem key={hypothesis.id} hypothesis={hypothesis} cite={cite} />
            ))}
          </ul>
        </>
      )}

      {recommendedSteps.length > 0 && (
        <>
          <h2>{t.steps}</h2>
          <ul className="steps">
            {recommendedSteps.map((step) => (
              <li key={step.id}>
                <p>{step.description}</p>
                <p className="because">
                  {step.requiresApproval && <strong className="approval">{t.approval}</strong>}
                  <span>{t.basedOn} {cite(step.evidenceIds)}</span>
                </p>
              </li>
            ))}
          </ul>
        </>
      )}

      {similarIncidents.length > 0 && (
        <>
          <h2>{t.similar}</h2>
          <ul className="similar">
            {similarIncidents.map((past) => (
              <li key={past.incidentId}>
                <h3>{past.incidentId}: {past.title}</h3>
                <p>{t.recordedCause} {past.recordedCause}</p>
                <p className="because">{t.inCommon} {past.sharedSignals.map(({ label }) => label).join(', ')}</p>
              </li>
            ))}
          </ul>
        </>
      )}
    </section>
  );
}

function HypothesisItem({ hypothesis, cite }: { hypothesis: Hypothesis; cite: (ids: string[]) => React.ReactNode }) {
  const { t } = useLanguage();
  const { title, status, supportingEvidenceIds: supporting, contradictingEvidenceIds: contradicting } = hypothesis;
  return (
    <li>
      <span className={`status ${status}`}>{t.status[status]}</span>
      <h3>{title}</h3>
      {supporting.length > 0 && <p className="because">{t.supporting} {cite(supporting)}</p>}
      {contradicting.length > 0 && <p className="because">{t.contradicting} {cite(contradicting)}</p>}
    </li>
  );
}

function Citations({ ids, onCite }: { ids: string[]; onCite: (id: string) => void }) {
  const { t } = useLanguage();
  return (
    <span className="citations">
      {ids.map((id) => (
        <button key={id} type="button" aria-label={t.showEvidence(shortId(id))} onClick={() => onCite(id)}>{shortId(id)}</button>
      ))}
    </span>
  );
}
