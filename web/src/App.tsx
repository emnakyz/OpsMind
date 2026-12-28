import { useEffect, useRef, useState } from 'react';
import { listIncidents, loadIncident } from './api';
import { Notice } from './Notice';
import { ReplayScreen } from './ReplayScreen';
import { ThemeToggle } from './ThemeToggle';
import { useLoad } from './useLoad';

const requestedIncident = () => new URLSearchParams(location.search).get('incident');

export function App() {
  const { result: list, retry: retryList } = useLoad('incidents', (_, signal) => listIncidents(signal));
  const [selected, setSelected] = useState(requestedIncident);
  const incidentId = selected ?? (list.state === 'ready' ? list.value[0]?.id : undefined) ?? null;
  const { result: incident, retry: retryIncident } = useLoad(incidentId, loadIncident);
  const main = useRef<HTMLElement>(null);

  useEffect(() => {
    const onPopState = () => setSelected(requestedIncident());
    addEventListener('popstate', onPopState);
    return () => removeEventListener('popstate', onPopState);
  }, []);

  function select(id: string) {
    history.pushState(null, '', `?incident=${encodeURIComponent(id)}`);
    setSelected(id);
  }

  // A shared link opens its incident even when the list is unavailable.
  const failed = incident.state === 'failed' ? { message: incident.message, retry: retryIncident }
    : list.state === 'failed' && !incidentId ? { message: list.message, retry: retryList }
      : null;

  function retryFailed() {
    // The button that had the focus is about to disappear.
    main.current?.focus();
    failed?.retry();
  }

  return (
    <>
      <header className="top">
        <a className="brand" href="/"><img src="/logo.svg" alt="" width="36" height="36" />OpsMind</a>
        {list.state === 'ready' && list.value.length > 0 && (
          <label className="picker">
            <span>Incident</span>
            <select value={incidentId ?? ''} onChange={(event) => select(event.target.value)}>
              {!list.value.some(({ id }) => id === incidentId) && <option value={incidentId ?? ''}>{incidentId}</option>}
              {list.value.map(({ id, title }) => <option key={id} value={id}>{id}: {title}</option>)}
            </select>
          </label>
        )}
        <ThemeToggle />
      </header>
      <main ref={main} tabIndex={-1}>
        {failed ? <Notice title="The incident could not be loaded" detail={failed.message} onRetry={retryFailed} />
          : list.state === 'ready' && list.value.length === 0 && !incidentId
            ? <Notice title="No incidents yet" detail="Incidents appear here once they are recorded." />
            : incident.state === 'ready' ? <ReplayScreen key={incidentId} {...incident.value} />
              : <Notice title="Loading the incident" busy />}
      </main>
      <footer>
        <p>Demo mode: conclusions come from fixed rules, not from a language model. All incidents, systems and logs are synthetic.</p>
      </footer>
    </>
  );
}
