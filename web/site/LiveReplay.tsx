import { useState } from 'react';
import { verdictOf } from '../src/AnalysisPanel';
import { loadAnalysis, loadIncident, type Replay, type TurningPoint } from '../src/api';
import { clock } from '../src/format';
import { useLanguage } from '../src/i18n';
import { Timeline } from '../src/Timeline';
import { useLoad } from '../src/useLoad';

const INCIDENT = 'INC-2041';

// The product's own timeline and conclusions, in the smallest form that shows the idea.
export function LiveReplay({ hint }: { hint: string }) {
  const { result } = useLoad(INCIDENT, loadIncident);
  // Kept here, because the part below is rebuilt when the language changes.
  const [moment, setMoment] = useState<number | null>(null);
  return (
    <div className="live">
      {result.state === 'ready' && <Live {...result.value} hint={hint} moment={moment} onMove={setMoment} />}
    </div>
  );
}

interface LiveProps extends Replay {
  turningPoints: TurningPoint[];
  hint: string;
  moment: number | null;
  onMove: (moment: number) => void;
}

function Live({ events, turningPoints, hint, moment, onMove }: LiveProps) {
  const { t } = useLanguage();
  const start = Date.parse(events[0]!.timestampUtc);
  const end = Date.parse(events.at(-1)!.timestampUtc);
  const now = moment ?? Date.parse(turningPoints[0]!.timestampUtc);
  const latest = events.findLast((event) => Date.parse(event.timestampUtc) <= now)!;
  const next = turningPoints.find((point) => Date.parse(point.timestampUtc) > now);
  const { result: analysis } = useLoad(latest.timestampUtc, (at, language, signal) => loadAnalysis(INCIDENT, at, language, signal));

  return (
    <>
      <div className="moment">
        <p>{t.question[0]}<strong><time dateTime={new Date(now).toISOString()}>{clock(now)}</time> UTC</strong>{t.question[1]}</p>
        <div className="controls">
          <button type="button" aria-disabled={now >= end} onClick={() => onMove(next ? Date.parse(next.timestampUtc) : end)}>{t.nextTurningPoint}</button>
        </div>
      </div>
      <Timeline events={events} turningPoints={turningPoints} start={start} end={end} now={now} onMove={onMove} />
      <p className="hint">{hint}</p>
      <div className="outcome">
        <div>
          <p className="label">{t.knownSoFar}</p>
          <p>{clock(latest.timestampUtc)} {latest.source}: {latest.message}</p>
        </div>
        <div role="status">
          {analysis.state === 'ready' && (
            <>
              <p className="verdict-line">{verdictOf(analysis.value) ?? t.noCause}</p>
              <ul>
                {analysis.value.hypotheses.map(({ id, title, status }) => (
                  <li key={id}><span className={`status ${status}`}>{t.status[status]}</span> {title}</li>
                ))}
              </ul>
            </>
          )}
        </div>
      </div>
    </>
  );
}
