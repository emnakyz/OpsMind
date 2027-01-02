import { useEffect, useRef, useState } from 'react';
import { failureOf, RequestError, type Failure } from './api';

export type Asked<T> =
  | { state: 'idle' }
  | { state: 'asking' }
  | { state: 'failed'; failure: Failure; detail?: string }
  | { state: 'ready'; value: T };

const SLOW_AFTER_MS = 8000;

/** One request at a time that the user starts. A new one or leaving the screen stops the one before, and with it the model. */
export function useQuestion<T>() {
  const [current, setCurrent] = useState<Asked<T>>({ state: 'idle' });
  const [slow, setSlow] = useState(false);
  const running = useRef<AbortController>(null);

  useEffect(() => () => running.current?.abort(), []);

  useEffect(() => {
    if (current.state !== 'asking') return;
    const timer = setTimeout(() => setSlow(true), SLOW_AFTER_MS);
    return () => {
      clearTimeout(timer);
      setSlow(false);
    };
  }, [current]);

  async function start(request: (signal: AbortSignal) => Promise<T>) {
    running.current?.abort();
    const { signal } = running.current = new AbortController();
    setCurrent({ state: 'asking' });
    try {
      const value = await request(signal);
      if (!signal.aborted) setCurrent({ state: 'ready', value });
    } catch (error) {
      if (!signal.aborted) setCurrent({ state: 'failed', failure: failureOf(error), detail: error instanceof RequestError ? error.detail : undefined });
    }
  }

  return { current, slow, start };
}
