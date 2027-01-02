import { useEffect, useRef, useState } from 'react';
import { failureOf, uploadDocument, type Failure } from './api';
import { useLanguage } from './i18n';

export interface Upload {
  id: number;
  name: string;
  state: 'waiting' | 'uploading' | 'stored' | 'exists' | 'failed';
  failure?: Failure;
}

// The server accepts no more at once from one tenant.
const MAX_RUNNING = 2;

// The limits of the server count per minute.
const FIRST_PAUSE_MS = 5000;
const LONGEST_PAUSE_MS = 60_000;

const isActive = ({ state }: Upload) => state === 'waiting' || state === 'uploading';

export function useUploads() {
  const { language } = useLanguage();
  const [items, setItems] = useState<Upload[]>([]);
  const waiting = useRef<{ id: number; file: File }[]>([]);
  const running = useRef(0);
  const lastId = useRef(0);
  const session = useRef<AbortController>(null);
  const [paused, setPaused] = useState(false);
  const pause = useRef<{ timer?: ReturnType<typeof setTimeout>; next: number }>({ next: FIRST_PAUSE_MS });

  useEffect(() => {
    session.current = new AbortController();
    return () => {
      // The next account on this page must never receive the files of this one.
      session.current?.abort();
      waiting.current = [];
      clearTimeout(pause.current.timer);
    };
  }, []);

  const update = (id: number, change: Partial<Upload>) => setItems((all) => all.map((item) => (item.id === id ? { ...item, ...change } : item)));

  function work() {
    while (running.current < MAX_RUNNING && !pause.current.timer && waiting.current.length > 0) void send(waiting.current.shift()!);
  }

  async function send(next: { id: number; file: File }) {
    const { id, file } = next;
    const { signal } = session.current!;
    running.current++;
    update(id, { state: 'uploading' });
    try {
      update(id, { state: await uploadDocument(file, language, signal) ? 'stored' : 'exists' });
      pause.current.next = FIRST_PAUSE_MS;
    } catch (error) {
      if (signal.aborted) return;
      const failure = failureOf(error);
      if (failure === 'uploadsBusy') {
        waiting.current.unshift(next);
        update(id, { state: 'waiting' });
        rest();
      } else {
        update(id, { state: 'failed', failure });
      }
    } finally {
      running.current--;
    }
    work();
  }

  // For the whole queue: the limits belong to the address and the tenant, so the next file would be refused as well.
  function rest() {
    // Both running files can be refused; that is one pause.
    if (pause.current.timer) return;
    setPaused(true);
    pause.current.timer = setTimeout(() => {
      pause.current.timer = undefined;
      setPaused(false);
      work();
    }, pause.current.next);
    pause.current.next = Math.min(pause.current.next * 2, LONGEST_PAUSE_MS);
  }

  function add(files: Iterable<File>) {
    const added = Array.from(files, (file) => ({ id: ++lastId.current, file }));
    if (added.length === 0) return;
    waiting.current.push(...added);
    // Results of earlier files make room for the new ones.
    setItems((all) => [...all.filter(isActive), ...added.map(({ id, file }) => ({ id, name: file.name, state: 'waiting' as const }))]);
    work();
  }

  return { items, paused, add };
}

export type Uploads = ReturnType<typeof useUploads>;
