import { useEffect, useRef, useState } from 'react';
import { ACCEPTED_FILES } from './api';
import { useLanguage } from './i18n';
import type { Uploads } from './useUploads';

export function UploadPanel({ uploads: { items, paused, add } }: { uploads: Uploads }) {
  const { t } = useLanguage();
  const [over, setOver] = useState(false);
  const input = useRef<HTMLInputElement>(null);

  // A file that misses the area would otherwise replace this page.
  useEffect(() => {
    const refuse = (event: DragEvent) => {
      if (event.defaultPrevented || !event.dataTransfer?.types.includes('Files')) return;
      event.preventDefault();
      event.dataTransfer.dropEffect = 'none';
    };
    addEventListener('dragover', refuse);
    addEventListener('drop', refuse);
    return () => {
      removeEventListener('dragover', refuse);
      removeEventListener('drop', refuse);
    };
  }, []);

  return (
    <section aria-labelledby="upload-title">
      <h2 id="upload-title">{t.upload}</h2>
      <div
        className={over ? 'drop over' : 'drop'}
        onDragOver={(event) => { event.preventDefault(); setOver(true); }}
        onDragLeave={(event) => { if (!event.currentTarget.contains(event.relatedTarget as Node | null)) setOver(false); }}
        onDrop={(event) => { event.preventDefault(); setOver(false); add(event.dataTransfer.files); }}
      >
        {/* The native control speaks the language of the browser, not the one that was chosen here. */}
        <button type="button" aria-describedby="upload-limits" onClick={() => input.current?.click()}>{t.chooseFiles}</button> {t.dropFiles}
        <input ref={input} type="file" multiple hidden accept={ACCEPTED_FILES.join()} onChange={(event) => {
          add(event.target.files ?? []);
          // Otherwise choosing the same file again does nothing.
          event.target.value = '';
        }} />
        <p id="upload-limits" className="because">{t.uploadLimits}</p>
      </div>
      <div role="status">{paused && <p className="because">{t.failure.uploadsBusy}</p>}</div>
      <ul className="uploads" aria-live="polite">
        {items.map(({ id, name, state, failure }) => (
          <li key={id} aria-atomic="true">
            <strong><bdi>{name}</bdi></strong>
            {state === 'failed' ? <span className="failure">{t.failure[failure!]}</span> : <span>{t.uploadState[state]}</span>}
          </li>
        ))}
      </ul>
    </section>
  );
}
