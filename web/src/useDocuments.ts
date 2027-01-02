import { useCallback, useEffect, useRef, useState } from 'react';
import { failureOf, listDocuments, type DocumentInfo, type Failure } from './api';
import { useLanguage } from './i18n';
import type { Loaded } from './useLoad';

const REFRESH_MS = 3000;

const isInWork = ({ status }: DocumentInfo) => status === 'Pending' || status === 'Processing';

/** @param stored How many uploads have arrived. The list is loaded again when it changes. */
export function useDocuments(stored: number) {
  const { language } = useLanguage();
  const [list, setList] = useState<Loaded<DocumentInfo[]>>({ state: 'loading' });
  const [outdated, setOutdated] = useState<Failure | null>(null);
  const running = useRef<AbortController>(null);
  const inWork = list.state === 'ready' ? list.value.filter(isInWork).length : 0;

  const refresh = useCallback(async () => {
    // An earlier answer may still contain what was just deleted.
    running.current?.abort();
    const request = running.current = new AbortController();
    try {
      const value = await listDocuments(language, request.signal);
      if (request.signal.aborted) return;
      setList({ state: 'ready', value });
      setOutdated(null);
    } catch (error) {
      if (request.signal.aborted) return;
      const failure = failureOf(error);
      setList((current) => (current.state === 'ready' ? current : { state: 'failed', failure }));
      setOutdated(failure);
    }
    running.current = null;
  }, [language]);

  useEffect(() => {
    void refresh();
    return () => {
      running.current?.abort();
      running.current = null;
    };
  }, [refresh, stored]);

  useEffect(() => {
    if (inWork === 0) return;
    const timer = setInterval(() => { if (!document.hidden && !running.current) void refresh(); }, REFRESH_MS);
    return () => clearInterval(timer);
  }, [inWork > 0, refresh]);

  return { list, outdated: list.state === 'ready' ? outdated : null, inWork, refresh };
}
