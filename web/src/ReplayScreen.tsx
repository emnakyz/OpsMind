import { useEffect, useRef, useState } from 'react';
import { loadAnalysis, type Replay, type TurningPoint } from './api';
import { AnalysisPanel, verdictOf } from './AnalysisPanel';
import { Ask } from './Ask';
import { EvidenceList } from './EvidenceList';
import { clock } from './format';
import { useLanguage } from './i18n';
import { Notice } from './Notice';
import { Timeline } from './Timeline';
import { useLoad } from './useLoad';

const PLAY_INTERVAL_MS = 1100;
const MINUTE = 60_000;

interface Props extends Replay {
  turningPoints: TurningPoint[];
  canAsk: boolean;
}

export function ReplayScreen({ incident, events, turningPoints, canAsk }: Props) {
  const { t, date, language } = useLanguage();
  const start = Date.parse(events[0]!.timestampUtc);
  const end = Date.parse(events.at(-1)!.timestampUtc);
  const [now, setNow] = useState(() => initialMoment(start, end, turningPoints));
  const [playing, setPlaying] = useState(false);
  const [highlighted, setHighlighted] = useState<{ evidenceId: string } | null>(null);
  const [question, setQuestion] = useState('');
  const panel = useRef<HTMLDivElement>(null);

  const known = events.filter((event) => Date.parse(event.timestampUtc) <= now);
  const nextEvent = events[known.length];
  const passed = turningPoints.filter((point) => Date.parse(point.timestampUtc) <= now);
  const nextTurn = turningPoints[passed.length];

  // Conclusions only change when evidence arrives, so the request uses the time of the latest known event.
  const latest = known.at(-1)!.timestampUtc;
  const { result: analysis, retry, aheadSettled } = useLoad(
    latest,
    (at, language, signal) => loadAnalysis(incident.id, at, language, signal),
    playing && nextEvent ? nextEvent.timestampUtc : null,
  );

  const showInAddress = useRef(() => {});
  showInAddress.current = () => {
    const params = new URLSearchParams({ incident: incident.id, at: new Date(now).toISOString() });
    history.replaceState(null, '', `?${params}`);
  };

  useEffect(() => {
    // Browsers limit how often a page may call replaceState, and dragging moves many times a second.
    const timer = setTimeout(() => showInAddress.current(), 250);
    return () => clearTimeout(timer);
  }, [incident.id, now]);

  // When the screen closes early, because the session ended or the language changed, the last moment is kept.
  // Not when another incident or page was chosen: the address already belongs to that one.
  useEffect(() => () => {
    const address = new URLSearchParams(location.search);
    const shown = address.get('incident');
    if (address.has('page')) return;
    if (shown === null || shown === incident.id) showInAddress.current();
  }, [incident.id]);

  useEffect(() => {
    if (!playing) return;
    if (!nextEvent || analysis.state === 'failed') {
      setPlaying(false);
      return;
    }
    // Move only when the next conclusion is here: playback then never skips one and never flashes a loading message.
    if (analysis.state === 'loading' || !aheadSettled) return;
    const timer = setTimeout(() => setNow(Date.parse(nextEvent.timestampUtc)), PLAY_INTERVAL_MS);
    return () => clearTimeout(timer);
  }, [playing, nextEvent, analysis.state, aheadSettled]);

  function moveTo(moment: number) {
    setPlaying(false);
    setHighlighted(null);
    setNow(moment);
  }

  function togglePlay() {
    if (!playing && !nextEvent) setNow(start);
    setPlaying(!playing);
  }

  function retryAnalysis() {
    // The button that had the focus is about to disappear.
    panel.current?.focus();
    retry();
  }

  const cite = (evidenceId: string) => setHighlighted({ evidenceId });
  const resolved = now >= Date.parse(incident.resolvedAtUtc);

  return (
    <>
      <section className="stage" aria-label={t.timeline}>
        <div className="wrap">
          <h1>{incident.title}</h1>
          <p className="facts">
            {incident.id}, {incident.service}, {date(incident.startedAtUtc)}.{' '}
            {resolved ? t.resolved : t.ongoing(Math.round((now - start) / MINUTE))}
          </p>
          <div className="moment">
            <p>{t.question[0]}<strong><time dateTime={new Date(now).toISOString()}>{clock(now)}</time> UTC</strong>{t.question[1]}</p>
            <div className="controls">
              <button type="button" className="primary" onClick={togglePlay}>{playing ? t.pause : nextEvent ? t.play : t.replay}</button>
              {/* With no turning point left this goes to the end. Disabling it earlier would tell that the conclusion is final. */}
              <button type="button" aria-disabled={now >= end} onClick={() => moveTo(nextTurn ? Date.parse(nextTurn.timestampUtc) : end)}>
                {t.nextTurningPoint}
              </button>
            </div>
          </div>
          <Timeline events={events} turningPoints={turningPoints} start={start} end={end} now={now} onMove={moveTo} />
          {passed.length > 0 && (
            <ol className="turns" aria-label={t.turningPoints}>
              {passed.map((point) => (
                <li key={`${point.hypothesisId} ${point.timestampUtc}`}>
                  <button type="button" onClick={() => moveTo(Date.parse(point.timestampUtc))}>
                    <time dateTime={point.timestampUtc}>{clock(point.timestampUtc)}</time>
                    <span className={`status ${point.status}`}>{t.status[point.status]}</span>
                    <span className="what">{point.hypothesisTitle}</span>
                  </button>
                </li>
              ))}
            </ol>
          )}
        </div>
      </section>
      <p className="visually-hidden" role="status">{analysis.state === 'ready' ? t.conclusion(verdictOf(analysis.value) ?? t.noCause) : ''}</p>
      <div className="wrap columns">
        <div ref={panel} tabIndex={-1}>
          {analysis.state === 'ready' ? (
            <AnalysisPanel analysis={analysis.value} onCite={cite}>
              {canAsk && <Ask key={`${language} ${latest}`} incidentId={incident.id} at={latest} question={question} onQuestion={setQuestion} onCite={cite} />}
            </AnalysisPanel>
          )
            : analysis.state === 'failed' ? <Notice title={t.analysisFailed} detail={t.failure[analysis.failure]} onRetry={retryAnalysis} />
              : <Notice title={t.loadingAnalysis} busy />}
        </div>
        <EvidenceList
          events={known}
          complete={!nextEvent}
          hypotheses={analysis.state === 'ready' ? analysis.value.hypotheses : []}
          highlighted={highlighted}
        />
      </div>
    </>
  );
}

// A shared link wins. Otherwise start where the first hypothesis appears, which is more useful than an empty first minute.
function initialMoment(start: number, end: number, turningPoints: TurningPoint[]) {
  // A + that was not encoded arrives as a space.
  const at = new URLSearchParams(location.search).get('at')?.replace(' ', '+') ?? '';
  // Without an offset the browser would read the time in its own time zone.
  const requested = /T.*(Z|[+-]\d\d:\d\d)$/.test(at) ? Date.parse(at) : NaN;
  if (!Number.isNaN(requested)) {
    // shortcut: whole minutes, like the slider and the demo data; use a finer step when real events carry seconds.
    return start + Math.floor((Math.min(Math.max(requested, start), end) - start) / MINUTE) * MINUTE;
  }
  return turningPoints[0] ? Date.parse(turningPoints[0].timestampUtc) : end;
}
