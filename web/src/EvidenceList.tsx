import { useEffect, useRef } from 'react';
import type { Hypothesis, TimelineEvent } from './api';
import { clock, shortId } from './format';
import { useLanguage } from './i18n';

interface Props {
  events: TimelineEvent[];
  complete: boolean;
  hypotheses: Hypothesis[];
  /** A new object for every click, so that citing the same evidence twice works twice. */
  highlighted: { evidenceId: string } | null;
}

export function EvidenceList({ events, complete, hypotheses, highlighted }: Props) {
  const { t } = useLanguage();
  const target = useRef<HTMLLIElement>(null);

  useEffect(() => {
    // Focus moves too, so that keyboard and screen reader users arrive at the cited evidence.
    target.current?.focus({ preventScroll: true });
    target.current?.scrollIntoView({ block: 'center' });
  }, [highlighted]);

  return (
    <section className="evidence" aria-label={t.evidence}>
      <h2>{t.knownSoFar}</h2>
      <p className="because">{t.newestFirst}{!complete && ` ${t.futureHidden}`}</p>
      <ol>
        {events.toReversed().map((event) => {
          const id = event.evidenceId;
          const cited = id === highlighted?.evidenceId;
          const roles = hypotheses.flatMap(({ title, supportingEvidenceIds, contradictingEvidenceIds }) => [
            ...(supportingEvidenceIds.includes(id) ? [t.supports(title)] : []),
            ...(contradictingEvidenceIds.includes(id) ? [t.contradicts(title)] : []),
          ]);
          return (
            <li key={id} ref={cited ? target : undefined} tabIndex={-1} className={cited ? 'cited' : undefined}>
              <p className="meta">
                <time dateTime={event.timestampUtc}>{clock(event.timestampUtc)}</time>
                <span>{shortId(id)}</span>
                <span>{event.source}</span>
                {event.severity !== 'Info' && <span className={`severity ${event.severity}`}>{t.severity[event.severity]}</span>}
              </p>
              <p className="message">{event.message}</p>
              {roles.map((role) => <p key={role} className="because">{role}</p>)}
            </li>
          );
        })}
      </ol>
    </section>
  );
}
