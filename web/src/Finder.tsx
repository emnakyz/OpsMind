import { useState } from 'react';
import { askDocuments, searchDocuments, type Answer, type SearchResult } from './api';
import { Excerpt } from './Excerpt';
import { useLanguage } from './i18n';
import { useQuestion } from './useQuestion';

interface Props {
  canAnswer: boolean;
  /** Kept by the parent, which rebuilds this part when the language changes. */
  query: string;
  onQuery: (query: string) => void;
}

type Found = { answer: Answer } | { search: SearchResult };

export function Finder({ canAnswer, query, onQuery }: Props) {
  const { t, language } = useLanguage();
  const { current, slow, start } = useQuestion<Found>();
  // What the shown result belongs to. The input may already hold the next question.
  const [asked, setAsked] = useState<{ answering: boolean; text: string } | null>(null);
  const answering = asked?.answering ?? false;
  const text = query.trim();
  const modelAtWork = current.state === 'asking' && answering;

  function ask() {
    if (!text || modelAtWork) return;
    setAsked({ answering: true, text });
    void start(async (signal) => ({ answer: await askDocuments(text, language, signal) }));
  }

  // Also while the model works: nobody has to wait minutes for it to search.
  function search() {
    if (!text) return;
    setAsked({ answering: false, text });
    void start(async (signal) => ({ search: await searchDocuments(text, language, signal) }));
  }

  const answer = current.state === 'ready' && 'answer' in current.value ? current.value.answer : null;
  const result = current.state === 'ready' && 'search' in current.value ? current.value.search : null;

  return (
    <>
      <section className="stage finder" aria-labelledby="documents-title">
        <div className="wrap">
          <h1 id="documents-title">{t.pages.documents}</h1>
          <p className="facts">{t.documentsIntro(canAnswer)}</p>
          <form role="search" onSubmit={(event) => { event.preventDefault(); if (canAnswer) ask(); else search(); }}>
            <label className="visually-hidden" htmlFor="query">{t.query}</label>
            <input id="query" value={query} maxLength={300} placeholder={canAnswer ? t.queryExample : undefined} autoComplete="off" onChange={(event) => onQuery(event.target.value)} />
            {canAnswer && <button type="submit" className="primary" aria-disabled={modelAtWork || !text}>{t.askButton}</button>}
            <button type={canAnswer ? 'button' : 'submit'} className={canAnswer ? undefined : 'primary'} aria-disabled={!text} onClick={canAnswer ? search : undefined}>{t.search}</button>
          </form>
          {canAnswer && <p className="because">{t.answerNote}</p>}
        </div>
      </section>
      <div className="wrap documents">
        <section className="findings" aria-label={answering ? t.answer : t.searchResults}>
          {asked && <h2>{answering ? t.answer : t.searchResults}</h2>}
          {asked && <p className="asked">{answering ? t.yourQuestion : t.searchedFor}: <bdi>{asked.text}</bdi></p>}
          <div role="status">
            {current.state === 'asking' && <p>{!answering ? t.searching : slow ? t.modelStarting : t.modelReading}</p>}
            {current.state === 'failed' && <p className="failure">{current.detail ?? t.failure[current.failure]}</p>}
            {answer && <AnswerText answer={answer} />}
            {result && <p>{t.found(result.results.length)}</p>}
            {(answer ?? result)?.meaningSearched === false && <p className="because">{t.wordsOnly}</p>}
          </div>
          {answer && <Sources answer={answer} />}
          {result && (
            <ol className="excerpts">
              {result.results.map(({ documentName, place, text, matchedBy, ...origin }, index) => (
                <Excerpt key={index} name={documentName} origin={origin} place={place} text={text} note={matchedBy.map((match) => t.matched[match]).join(', ')} />
              ))}
            </ol>
          )}
        </section>
      </div>
    </>
  );
}

const sourceId = (number: number) => `source-${number}`;

function showSource(number: number) {
  const source = document.getElementById(sourceId(number));
  // Focus moves too, so that keyboard and screen reader users arrive at the source.
  source?.focus({ preventScroll: true });
  source?.scrollIntoView({ block: 'center' });
}

function AnswerText({ answer: { outcome, sentences, sources } }: { answer: Answer }) {
  const { t } = useLanguage();
  if (outcome === 'NotKnown') return <p>{sources.length === 0 ? t.answerNothingFound : t.answerNotKnown}</p>;
  if (outcome === 'Discarded') return <p>{t.answerDiscarded}</p>;
  return (
    <ul className="answer">
      {sentences.map(({ text, sources: cited }, index) => (
        <li key={index}>
          {text}{' '}
          <span className="citations">
            {cited.map((number) => (
              <button key={number} type="button" onClick={() => showSource(number)}
                aria-label={t.showSource(number, sources.find((source) => source.number === number)?.documentName ?? '')}>{number}</button>
            ))}
          </span>
        </li>
      ))}
    </ul>
  );
}

// A hostile document can talk the model into citing another source, so the sources that were not cited are shown as well (ADR 0011).
function Sources({ answer: { outcome, sentences, sources } }: { answer: Answer }) {
  const { t } = useLanguage();
  const cited = new Set(sentences.flatMap((sentence) => sentence.sources));
  const used = sources.filter(({ number }) => cited.has(number));
  const unused = sources.filter(({ number }) => !cited.has(number));
  const list = (some: Answer['sources']) => (
    <ul className="excerpts">
      {some.map(({ number, documentName, place, text, ...origin }) => (
        <Excerpt key={number} id={sourceId(number)} number={number} name={documentName} origin={origin} place={place} text={text} />
      ))}
    </ul>
  );
  return (
    <>
      {used.length > 0 && <><h2>{t.usedSources}</h2>{list(used)}</>}
      {unused.length > 0 && (
        <>
          <h2>{outcome === 'Answered' ? t.unusedSources : t.givenSources}</h2>
          {outcome === 'Answered' && <p className="because">{t.unusedSourcesNote}</p>}
          {list(unused)}
        </>
      )}
    </>
  );
}
