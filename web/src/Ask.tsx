import { askModel, type Explanation } from './api';
import { Citations } from './Citations';
import { clock } from './format';
import { useLanguage } from './i18n';
import { useQuestion } from './useQuestion';

interface Props {
  incidentId: string;
  /** The moment of the latest known evidence. The answer belongs to it, so the parent rebuilds this part for another one. */
  at: string;
  /** Kept by the parent, so that a question can be asked again at another moment. */
  question: string;
  onQuestion: (question: string) => void;
  onCite: (evidenceId: string) => void;
}

export function Ask({ incidentId, at, question, onQuestion, onCite }: Props) {
  const { t, language } = useLanguage();
  // Leaving the moment also stops the model, which can answer only one question at a time.
  const { current, slow, start } = useQuestion<Explanation>();
  const asking = current.state === 'asking';

  function ask(text: string | null) {
    if (!asking) void start((signal) => askModel(incidentId, at, text, language, signal));
  }

  return (
    <section className="ask" aria-labelledby="ask-title">
      <h2 id="ask-title">{t.ask} <small>{t.experimental}</small></h2>
      <form onSubmit={(event) => { event.preventDefault(); if (question.trim()) ask(question.trim()); }}>
        <label className="visually-hidden" htmlFor="question">{t.yourQuestion}</label>
        <input id="question" value={question} maxLength={300} placeholder={t.questionExample} autoComplete="off" onChange={(event) => onQuestion(event.target.value)} />
        <button type="submit" aria-disabled={asking || !question.trim()}>{t.askButton}</button>
        <button type="button" aria-disabled={asking} onClick={() => ask(null)}>{t.summarize}</button>
      </form>
      <div role="status">
        {asking && <p>{slow ? t.modelStarting : t.modelThinking}</p>}
        {current.state === 'failed' && <p className="failure">{t.failure[current.failure]}</p>}
        {current.state === 'ready' && current.value.outcome === 'NotKnown' && <p>{t.notKnown(clock(at))}</p>}
        {current.state === 'ready' && current.value.outcome === 'Discarded' && <p>{t.discarded}</p>}
        {current.state === 'ready' && current.value.outcome === 'Answered' && (
          <ul className="answer">
            {current.value.sentences.map(({ text, evidenceIds }) => (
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
