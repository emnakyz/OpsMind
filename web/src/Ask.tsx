import { useEffect, useRef, useState } from 'react';
import { askModel, failureOf, type Explanation, type Failure } from './api';
import { Citations } from './Citations';
import { clock } from './format';
import { useLanguage } from './i18n';

interface Props {
  incidentId: string;
  /** The moment of the latest known evidence. The answer belongs to it, so the parent rebuilds this part for another one. */
  at: string;
  /** Kept by the parent, so that a question can be asked again at another moment. */
  question: string;
  onQuestion: (question: string) => void;
  onCite: (evidenceId: string) => void;
}

type State = { state: 'idle' } | { state: 'asking' } | { state: 'failed'; failure: Failure } | { state: 'ready'; explanation: Explanation };

const SLOW_AFTER_MS = 8000;

export function Ask({ incidentId, at, question, onQuestion, onCite }: Props) {
  const { t, language } = useLanguage();
  const [current, setCurrent] = useState<State>({ state: 'idle' });
  const [slow, setSlow] = useState(false);
  const running = useRef<AbortController>(null);
  const asking = current.state === 'asking';

  // Leaving the moment also stops the model, which can answer only one question at a time.
  useEffect(() => () => running.current?.abort(), []);

  useEffect(() => {
    if (!asking) return;
    const timer = setTimeout(() => setSlow(true), SLOW_AFTER_MS);
    return () => {
      clearTimeout(timer);
      setSlow(false);
    };
  }, [asking]);

  async function ask(text: string | null) {
    if (asking) return;
    const controller = new AbortController();
    running.current = controller;
    setCurrent({ state: 'asking' });
    try {
      const explanation = await askModel(incidentId, at, text, language, controller.signal);
      setCurrent({ state: 'ready', explanation });
    } catch (error) {
      if (!controller.signal.aborted) setCurrent({ state: 'failed', failure: failureOf(error) });
    }
  }

  return (
    <section className="ask" aria-labelledby="ask-title">
      <h2 id="ask-title">{t.ask} <small>{t.experimental}</small></h2>
      <form onSubmit={(event) => { event.preventDefault(); if (question.trim()) void ask(question.trim()); }}>
        <label className="visually-hidden" htmlFor="question">{t.yourQuestion}</label>
        <input id="question" value={question} maxLength={300} placeholder={t.questionExample} autoComplete="off" onChange={(event) => onQuestion(event.target.value)} />
        <button type="submit" aria-disabled={asking || !question.trim()}>{t.askButton}</button>
        <button type="button" aria-disabled={asking} onClick={() => void ask(null)}>{t.summarize}</button>
      </form>
      <div role="status">
        {asking && <p>{slow ? t.modelStarting : t.modelThinking}</p>}
        {current.state === 'failed' && <p className="failure">{t.failure[current.failure]}</p>}
        {current.state === 'ready' && current.explanation.outcome === 'NotKnown' && <p>{t.notKnown(clock(at))}</p>}
        {current.state === 'ready' && current.explanation.outcome === 'Discarded' && <p>{t.discarded}</p>}
        {current.state === 'ready' && current.explanation.outcome === 'Answered' && (
          <ul className="answer">
            {current.explanation.sentences.map(({ text, evidenceIds }) => (
              <li key={text}>
                {text}{' '}
                {evidenceIds.length > 0 ? <Citations ids={evidenceIds} onCite={onCite} /> : <em>{t.noEvidenceCited}</em>}
              </li>
            ))}
          </ul>
        )}
      </div>
      <p className="because">{t.askNote}</p>
    </section>
  );
}
