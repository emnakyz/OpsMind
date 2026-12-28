import { useCallback, useEffect, useState } from 'react';
import { RequestError, type Failure } from './api';
import { useLanguage } from './i18n';

export type Loaded<T> =
  | { state: 'loading' }
  | { state: 'ready'; value: T }
  | { state: 'failed'; failure: Failure };

type Load<T> = (key: string, language: string, signal: AbortSignal) => Promise<T>;
type Results<T> = ReadonlyMap<string, Loaded<T>>;

const LOADING = { state: 'loading' } as const;

// Results are remembered per key and language, and a result is only ever returned for the key it was loaded for.
// For the analysis this is a product rule: conclusions from a later moment must never appear at an earlier one.
// `ahead` is loaded too but not returned, so that playback can wait for it before it moves on.
export function useLoad<T>(requestedKey: string | null, load: Load<T>, requestedAhead: string | null = null) {
  const { language } = useLanguage();
  const inLanguage = (id: string | null) => (id === null ? null : `${language} ${id}`);
  const key = inLanguage(requestedKey);
  const ahead = inLanguage(requestedAhead);
  const [results, setResults] = useState<Results<T>>(new Map());
  useRequest(key, results, setResults, load);
  useRequest(ahead, results, setResults, load);

  const forget = useCallback((failedKey: string | null) => setResults((all) => {
    if (failedKey === null || all.get(failedKey)?.state !== 'failed') return all;
    const rest = new Map(all);
    rest.delete(failedKey);
    return rest;
  }), []);

  // A failure is not remembered: coming back to the same key tries again.
  useEffect(() => () => forget(key), [key, forget]);

  return {
    result: (key === null ? undefined : results.get(key)) ?? LOADING,
    aheadSettled: ahead !== null && results.has(ahead),
    retry: () => forget(key),
  };
}

function useRequest<T>(
  key: string | null,
  results: Results<T>,
  setResults: React.Dispatch<React.SetStateAction<Results<T>>>,
  load: Load<T>,
) {
  const settled = key === null || results.has(key);

  useEffect(() => {
    if (settled) return;
    const controller = new AbortController();
    const settle = (result: Loaded<T>) => {
      if (!controller.signal.aborted) setResults((all) => new Map(all).set(key, result));
    };
    const [language, id] = [key.slice(0, key.indexOf(' ')), key.slice(key.indexOf(' ') + 1)];
    load(id, language, controller.signal).then(
      (value) => settle({ state: 'ready', value }),
      (error: unknown) => settle({ state: 'failed', failure: failureOf(error) }),
    );
    return () => controller.abort();
    // `load` may be a new function on every render; the key identifies the request.
  }, [key, settled]);
}

function failureOf(error: unknown): Failure {
  if (!navigator.onLine) return 'offline';
  // fetch reports an unreachable server as a TypeError.
  if (error instanceof TypeError) return 'unreachable';
  return error instanceof RequestError ? error.failure : 'unexpected';
}
