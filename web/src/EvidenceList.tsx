import { useEffect, useRef } from 'react';
import type { Hypothesis, TimelineEvent } from './api';
import { clock, shortId } from './format';

interface Props {
  events: TimelineEvent[];
  complete: boolean;
  hypotheses: Hypothesis[];
  /** A new object for every click, so that citing the same evidence twice works twice. */
  highlighted: { evidenceId: string } | null;
}

export function EvidenceList({ events, complete, hypotheses, highlighted }: Props) {
  const target = useRef<HTMLLIElement>(null);

  useEffect(() => {
    // Focus moves too, so that keyboard and screen reader users arrive at the cited evidence.
    target.current?.focus({ preventScroll: true });
    target.current?.scrollIntoView({ block: 'center' });
  }, [highlighted]);

  return (
    <section className="evidence" aria-label="Evidence">
      <h2>Known so far</h2>
      <p className="because">Newest first.{!complete && ' What happens later stays hidden.'}</p>
      <ol>
        {events.toReversed().map((event) => {
          const id = event.evidenceId;
          const cited = id === highlighted?.evidenceId;
          const roles = hypotheses.flatMap(({ title, supportingEvidenceIds, contradictingEvidenceIds }) => [
            ...(supportingEvidenceIds.includes(id) ? [`For: ${title}`] : []),
            ...(contradictingEvidenceIds.includes(id) ? [`Against: ${title}`] : []),
          ]);
          return (
            <li key={id} ref={cited ? target : undefined} tabIndex={-1} className={cited ? 'cited' : undefined}>
              <p className="meta">
                <time dateTime={event.timestampUtc}>{clock(event.timestampUtc)}</time>
                <span>{shortId(id)}</span>
                <span>{event.source}</span>
                {event.severity !== 'Info' && <span className={`severity ${event.severity}`}>{event.severity}</span>}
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
