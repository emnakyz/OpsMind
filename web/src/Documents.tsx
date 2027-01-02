import { useEffect, useRef, useState } from 'react';
import { deleteDocument, failureOf, loadSections, type DocumentInfo, type Failure } from './api';
import { Excerpt } from './Excerpt';
import { Finder } from './Finder';
import { clock } from './format';
import { useLanguage } from './i18n';
import { Notice } from './Notice';
import { UploadPanel } from './UploadPanel';
import { useDocuments } from './useDocuments';
import { useLoad } from './useLoad';
import type { Uploads } from './useUploads';

export function Documents({ canAnswer, uploads }: { canAnswer: boolean; uploads: Uploads }) {
  const { t, language } = useLanguage();
  const [query, setQuery] = useState('');
  const { list, outdated, inWork, refresh } = useDocuments(uploads.items.filter(({ state }) => state === 'stored').length);
  const [doomed, setDoomed] = useState<DocumentInfo | null>(null);
  const [deletedName, setDeletedName] = useState<string | null>(null);
  const heading = useRef<HTMLHeadingElement>(null);

  useEffect(() => {
    document.title = t.documentsPageTitle;
    return () => { document.title = t.pageTitle; };
  }, [t]);

  function onDeleted({ name }: DocumentInfo) {
    setDeletedName(name);
    // The button that had the focus is about to disappear.
    heading.current?.focus();
    void refresh();
  }

  return (
    <>
      <Finder key={language} canAnswer={canAnswer} query={query} onQuery={setQuery} />
      <div className="wrap documents">
        <UploadPanel uploads={uploads} />
        <section aria-labelledby="list-title">
          <h2 id="list-title" ref={heading} tabIndex={-1}>{t.documentList}</h2>
          <div role="status" className="because">
            {deletedName !== null && <p><bdi>{t.deleted(deletedName)}</bdi></p>}
            {inWork > 0 && <p>{t.documentsInWork(inWork)}</p>}
            {outdated && <p>{t.listOutdated} {t.failure[outdated]}</p>}
          </div>
          {list.state === 'loading' ? <Notice title={t.loadingDocuments} busy />
            : list.state === 'failed'
              ? <Notice title={t.documentsFailed} detail={t.failure[list.failure]} onRetry={() => { heading.current?.focus(); void refresh(); }} />
              : list.value.length === 0 ? <Notice title={t.noDocuments} detail={t.noDocumentsDetail} />
                : <ul>{list.value.map((document) => <DocumentItem key={document.id} document={document} onDelete={() => setDoomed(document)} />)}</ul>}
        </section>
      </div>
      {doomed && <DeleteDialog document={doomed} onClose={() => setDoomed(null)} onDeleted={() => onDeleted(doomed)} />}
    </>
  );
}

function DocumentItem({ document, onDelete }: { document: DocumentInfo; onDelete: () => void }) {
  const { t, date } = useLanguage();
  const { id, name, kind, status, failure, language, sections, uploadedAtUtc, uploadedBy } = document;
  const [open, setOpen] = useState(false);
  return (
    <li className="document">
      <div className="document-head">
        <div>
          <h3>{status === 'Ready'
            ? <button type="button" className="open" aria-expanded={open} onClick={() => setOpen(!open)}><bdi>{name}</bdi></button>
            : <bdi>{name}</bdi>}
          </h3>
          <p className="meta">
            <span className={`status ${status}`}>{t.documentStatus[status]}</span>
            <span>{t.documentKind[kind]}</span>
            {language && <span>{new Intl.DisplayNames(t.locale, { type: 'language' }).of(language)}</span>}
            {status === 'Ready' && <span>{t.sectionCount(sections)}</span>}
            <span>{date(uploadedAtUtc)} <time dateTime={uploadedAtUtc}>{clock(uploadedAtUtc)}</time> UTC</span>
            {uploadedBy && <bdi>{t.uploadedBy(uploadedBy)}</bdi>}
          </p>
          {failure && <p>{t.documentFailure[failure]}</p>}
        </div>
        <button type="button" aria-label={t.deleteNamed(name)} onClick={onDelete}>{t.delete}</button>
      </div>
      {open && <Sections id={id} />}
    </li>
  );
}

// A document can have 10,000 sections, too many to draw at once.
const SECTIONS_PER_STEP = 50;

function Sections({ id }: { id: string }) {
  const { t } = useLanguage();
  const { result, retry } = useLoad(id, loadSections);
  const [shown, setShown] = useState(SECTIONS_PER_STEP);
  const part = useRef<HTMLDivElement>(null);
  const remaining = result.state === 'ready' ? result.value.length - shown : 0;
  return (
    <div ref={part} tabIndex={-1}>
      {result.state === 'ready' ? (
        <ol className="excerpts">
          {result.value.slice(0, shown).map(({ number, place, text }) => <Excerpt key={number} place={place} text={text} />)}
        </ol>
      )
        : result.state === 'failed' ? <Notice title={t.sectionsFailed} detail={t.failure[result.failure]} onRetry={() => { part.current?.focus(); retry(); }} />
          : <Notice title={t.loadingSections} busy />}
      {remaining > 0 && <button type="button" onClick={() => setShown(shown + SECTIONS_PER_STEP)}>{t.moreSections(remaining)}</button>}
    </div>
  );
}

function DeleteDialog({ document, onClose, onDeleted }: { document: DocumentInfo; onClose: () => void; onDeleted: () => void }) {
  const { t, language } = useLanguage();
  const dialog = useRef<HTMLDialogElement>(null);
  const [busy, setBusy] = useState(false);
  const [failure, setFailure] = useState<Failure | null>(null);

  useEffect(() => dialog.current?.showModal(), []);

  async function remove() {
    if (busy) return;
    setBusy(true);
    setFailure(null);
    try {
      await deleteDocument(document.id, language);
    } catch (error) {
      const reason = failureOf(error);
      // Somebody else was faster: it is gone, as wanted.
      if (reason !== 'documentNotFound') {
        setFailure(reason);
        setBusy(false);
        return;
      }
    }
    // Closing gives the focus back to the button, so it comes before the focus moves on.
    dialog.current?.close();
    onDeleted();
  }

  return (
    <dialog ref={dialog} aria-labelledby="delete-title" aria-describedby="delete-detail" onClose={onClose} onCancel={(event) => { if (busy) event.preventDefault(); }}>
      <h2 id="delete-title">{t.deleteQuestion}</h2>
      <div id="delete-detail">
        <p><strong><bdi>{document.name}</bdi></strong></p>
        <p>{t.deleteDetail}</p>
      </div>
      <p className="failure" role="alert">{failure && t.failure[failure]}</p>
      <div className="controls">
        <button type="button" onClick={() => { if (!busy) dialog.current?.close(); }} aria-disabled={busy}>{t.cancel}</button>
        <button type="button" className="danger" aria-disabled={busy} onClick={() => void remove()}>{busy ? t.deleting : t.delete}</button>
      </div>
    </dialog>
  );
}
