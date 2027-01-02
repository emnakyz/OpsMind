import { useEffect, useRef, useState, type MouseEvent, type ReactNode } from 'react';
import { listIncidents, loadIncident } from './api';
import { Brand } from './Brand';
import { Documents } from './Documents';
import { useLanguage } from './i18n';
import { LanguagePicker } from './LanguagePicker';
import { Notice } from './Notice';
import { ReplayScreen } from './ReplayScreen';
import { ThemeToggle } from './ThemeToggle';
import { useLoad } from './useLoad';
import { useUploads } from './useUploads';

interface Props {
  account: ReactNode;
  canAsk: boolean;
  /** Null without accounts: the demo has no documents. */
  documents: { canAnswer: boolean } | null;
}

type Page = 'incidents' | 'documents';

const requestedIncident = () => new URLSearchParams(location.search).get('incident');
const requestedPage = (): Page => (new URLSearchParams(location.search).get('page') === 'documents' ? 'documents' : 'incidents');

// Everything a signed-in user sees. It is rebuilt for another user, so nothing loaded for one account survives into the next.
export function Workspace({ account, canAsk, documents }: Props) {
  const { t } = useLanguage();
  const [requested, setRequested] = useState(requestedPage);
  const page = documents ? requested : 'incidents';
  const { result: list, retry: retryList } = useLoad(page === 'incidents' ? 'incidents' : null, (_, language, signal) => listIncidents(language, signal));
  const [selected, setSelected] = useState(requestedIncident);
  const incidentId = selected ?? (list.state === 'ready' ? list.value[0]?.id : undefined) ?? null;
  const { result: incident, retry: retryIncident } = useLoad(page === 'incidents' ? incidentId : null, loadIncident);
  // Here and not on the page of the documents, so that uploads go on while the user looks at an incident.
  const uploads = useUploads();
  const main = useRef<HTMLElement>(null);
  const shownPage = useRef(page);

  useEffect(() => {
    addEventListener('popstate', followAddress);
    return () => removeEventListener('popstate', followAddress);
  }, []);

  useEffect(() => {
    if (shownPage.current === page) return;
    shownPage.current = page;
    // What had the focus can be gone, and the new page should be read from its start.
    main.current?.focus({ preventScroll: true });
  }, [page]);

  function followAddress() {
    setRequested(requestedPage());
    // The chosen incident is kept for the way back from the documents.
    if (requestedPage() === 'incidents') setSelected(requestedIncident());
  }

  function openPage(event: MouseEvent<HTMLAnchorElement>, target: Page) {
    // The browser opens new tabs and windows itself.
    if (event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
    event.preventDefault();
    if (target === page) return;
    history.pushState(null, '', event.currentTarget.href);
    followAddress();
    scrollTo(0, 0);
  }

  const pageLink = (target: Page, href: string) => (
    <a href={href} aria-current={target === page ? 'page' : undefined} onClick={(event) => openPage(event, target)}>{t.pages[target]}</a>
  );

  function select(id: string) {
    history.pushState(null, '', `?incident=${encodeURIComponent(id)}`);
    setSelected(id);
  }

  // A shared link opens its incident even when the list is unavailable.
  const failed = incident.state === 'failed' ? { failure: incident.failure, retry: retryIncident }
    : list.state === 'failed' && !incidentId ? { failure: list.failure, retry: retryList }
      : null;

  function retryFailed() {
    // The button that had the focus is about to disappear.
    main.current?.focus();
    failed?.retry();
  }

  return (
    <>
      <header className="top">
        <Brand />
        {documents && (
          <nav className="pages" aria-label={t.pagesLabel}>
            {pageLink('incidents', incidentId ? `?incident=${encodeURIComponent(incidentId)}` : import.meta.env.BASE_URL)}
            {pageLink('documents', '?page=documents')}
          </nav>
        )}
        {list.state === 'ready' && list.value.length > 0 && (
          <label className="picker">
            <span>{t.incident}</span>
            <select value={incidentId ?? ''} onChange={(event) => select(event.target.value)}>
              {!list.value.some(({ id }) => id === incidentId) && <option value={incidentId ?? ''}>{incidentId}</option>}
              {list.value.map(({ id, title }) => <option key={id} value={id}>{id}: {title}</option>)}
            </select>
          </label>
        )}
        <div className="preferences">
          {account}
          <LanguagePicker />
          <ThemeToggle />
        </div>
      </header>
      <main ref={main} tabIndex={-1}>
        {page === 'documents' ? <Documents canAnswer={documents!.canAnswer} uploads={uploads} />
          : failed ? <Notice title={t.incidentFailed} detail={t.failure[failed.failure]} onRetry={retryFailed} />
            : list.state === 'ready' && list.value.length === 0 && !incidentId
              ? <Notice title={t.noIncidents} detail={t.noIncidentsDetail} />
              : incident.state === 'ready' ? <ReplayScreen key={incidentId} {...incident.value} canAsk={canAsk} />
                : <Notice title={t.loadingIncident} busy />}
      </main>
      {/* It speaks about incidents only. */}
      {page === 'incidents' && (
        <footer>
          <p>{t.demoNote}</p>
        </footer>
      )}
    </>
  );
}
