import { useLayoutEffect } from 'react';
import { Brand } from '../src/Brand';
import { useLanguage, type Language } from '../src/i18n';
import { LanguagePicker } from '../src/LanguagePicker';
import { ThemeToggle } from '../src/ThemeToggle';
import { en } from './en';
import { LiveReplay } from './LiveReplay';
import { tr, type SiteMessages } from './tr';

const MESSAGES: Record<Language, SiteMessages> = { tr, en };
const REPOSITORY = 'https://github.com/emnakyz/OpsMind';
const SETUP = `git clone ${REPOSITORY}.git
cd OpsMind/web
npm ci
npm run build
cd ..
dotnet run --project src/OpsMind.Api`;

export function Landing() {
  const { language } = useLanguage();
  const m = MESSAGES[language];
  const demo = `${import.meta.env.BASE_URL}demo/`;

  useLayoutEffect(() => {
    document.title = `OpsMind: ${m.headline}`;
    document.querySelector('meta[name="description"]')?.setAttribute('content', m.intro);
  }, [m]);

  return (
    <>
      <header className="top">
        <Brand />
        <div className="preferences"><LanguagePicker /><ThemeToggle /></div>
      </header>
      <main>
        <section className="stage hero">
          <div className="wrap">
            <h1>{m.headline}</h1>
            <p className="intro">{m.intro}</p>
            <p className="calls">
              <a className="call primary" href={demo}>{m.openDemo}</a>
              <a className="call" href={REPOSITORY}>{m.viewSource}</a>
            </p>
            <LiveReplay hint={m.tryIt} />
          </div>
        </section>

        <section className="wrap band">
          <h2>{m.promises}</h2>
          <div className="promises">
            {m.promise.map(([title, text]) => (
              <article key={title}><h3>{title}</h3><p>{text}</p></article>
            ))}
          </div>
        </section>

        <section className="tinted">
          <div className="wrap band">
            <h2>{m.statusTitle}</h2>
            <p className="under">{m.statusIntro}</p>
            <div className="states">
              <div><h3>{m.working}</h3><ul className="done">{m.workingItems.map((item) => <li key={item}>{item}</li>)}</ul></div>
              <div><h3>{m.planned}</h3><ul className="open">{m.plannedItems.map((item) => <li key={item}>{item}</li>)}</ul></div>
            </div>
          </div>
        </section>

        <section className="wrap band run">
          <div>
            <h2>{m.runTitle}</h2>
            <p className="under">{m.runIntro}</p>
          </div>
          <pre tabIndex={0} aria-label={m.sourceLabel}><code>{SETUP}</code></pre>
        </section>
      </main>
      <footer>
        <div className="wrap foot">
          <p>{m.footer}</p>
          <nav>
            <a href={`${REPOSITORY}/blob/main/docs/progress/roadmap.md`}>{m.roadmap}</a>
            <a href={`${REPOSITORY}/blob/main/SECURITY.md`}>{m.security}</a>
            <a href={`${REPOSITORY}/blob/main/CONTRIBUTING.md`}>{m.contributing}</a>
          </nav>
        </div>
      </footer>
    </>
  );
}
