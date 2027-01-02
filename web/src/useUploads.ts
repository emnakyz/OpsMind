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

const isActive = ({ state }: Upload) => state === 'waiting' || state === 'uploading';

export function useUploads() {
  const { language } = useLanguage();
  const [items, setItems] = useState<Upload[]>([]);
  const waiting = useRef<{ id: number; file: File }[]>([]);
  const running = useRef(0);
  const lastId = useRef(0);
  const session = useRef<AbortController>(null);

  useEffect(() => {
    session.current = new AbortController();
    return () => {
      // The next account on this page must never receive the files of this one.
      session.current?.abort();
      waiting.current = [];
    };
  }, []);

  const update = (id: number, change: Partial<Upload>) => setItems((all) => all.map((item) => (item.id === id ? { ...item, ...change } : item)));

  async function work() {
    if (running.current >= MAX_RUNNING) return;
    running.current++;
    for (let next = waiting.current.shift(); next; next = waiting.current.shift()) {
      const { id, file } = next;
      update(id, { state: 'uploading' });
      try {
        update(id, { state: await uploadDocument(file, language, session.current!.signal) ? 'stored' : 'exists' });
      } catch (error) {
        update(id, { state: 'failed', failure: failureOf(error) });
      }
    }
    running.current--;
  }

  function add(files: Iterable<File>) {
    const added = Array.from(files, (file) => ({ id: ++lastId.current, file }));
    if (added.length === 0) return;
    waiting.current.push(...added);
    // Results of earlier files make room for the new ones.
    setItems((all) => [...all.filter(isActive), ...added.map(({ id, file }) => ({ id, name: file.name, state: 'waiting' as const }))]);
    for (let worker = 0; worker < MAX_RUNNING; worker++) void work();
  }

  return { items, add };
}

export type Uploads = ReturnType<typeof useUploads>;
