import type { EventKind, TimelineEvent, TurningPoint } from './api';
import { clock } from './format';
import { useLanguage, type Messages } from './i18n';

const LANES: { name: keyof Messages['lanes']; kinds: EventKind[] }[] = [
  { name: 'changes', kinds: ['Deployment'] },
  { name: 'alerts', kinds: ['Alert'] },
  { name: 'metrics', kinds: ['Metric'] },
  { name: 'logs', kinds: ['Log'] },
  { name: 'people', kinds: ['HumanAction', 'Resolution'] },
];
const MINUTE = 60_000;

interface Props {
  events: TimelineEvent[];
  turningPoints: TurningPoint[];
  start: number;
  end: number;
  now: number;
  onMove: (moment: number) => void;
}

// The drawing is decoration for a native range input that lies on top of it, which brings keyboard, touch and
// screen reader support. The evidence list holds the same events as text.
export function Timeline({ events, turningPoints, start, end, now, onMove }: Props) {
  const { t } = useLanguage();
  const left = (at: number) => ({ left: `${((at - start) / (end - start)) * 100}%` });
  const state = (timestamp: string) => (Date.parse(timestamp) <= now ? 'known' : 'unknown');
  const known = events.filter((event) => state(event.timestampUtc) === 'known').length;
  const tickMinutes = [5, 10, 15, 30, 60, 120].find((minutes) => (end - start) / (minutes * MINUTE) <= 4) ?? 240;
  const ticks = [];
  for (let at = start; at <= end; at += tickMinutes * MINUTE) ticks.push(at);

  return (
    <div className="timeline">
      <div className="lane-labels" aria-hidden="true">
        {LANES.map(({ name }) => <span key={name}>{t.lanes[name]}</span>)}
      </div>
      <div className="plot">
        <input
          type="range"
          aria-label={t.moment}
          aria-valuetext={t.momentValue(clock(now), known)}
          min={start}
          max={end}
          step={MINUTE}
          value={now}
          onChange={(event) => onMove(event.target.valueAsNumber)}
        />
        <div aria-hidden="true">
          <div className="elapsed" style={{ width: left(now).left }} />
          {LANES.map(({ name, kinds }) => (
            <div className="lane" key={name}>
              {events.filter((event) => kinds.includes(event.kind)).map((event) => (
                <i key={event.evidenceId} className={`dot ${state(event.timestampUtc)} ${event.severity}`} style={left(Date.parse(event.timestampUtc))} />
              ))}
            </div>
          ))}
          <div className="ticks">
            {ticks.map((at) => <span key={at} style={left(at)}>{clock(at)}</span>)}
          </div>
          {turningPoints.filter((point) => state(point.timestampUtc) === 'known').map((point) => (
            <i key={`${point.hypothesisId} ${point.timestampUtc}`} className="turn" style={left(Date.parse(point.timestampUtc))} />
          ))}
          <div className="playhead" style={left(now)} />
        </div>
      </div>
    </div>
  );
}
