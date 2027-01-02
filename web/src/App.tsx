import { useState } from 'react';
import type { Failure } from './api';
import { Brand } from './Brand';
import { useLanguage } from './i18n';
import { LanguagePicker } from './LanguagePicker';
import { Notice } from './Notice';
import { useSession } from './session';
import { SignIn } from './SignIn';
import { ThemeToggle } from './ThemeToggle';
import { Workspace } from './Workspace';

export function App() {
  const { t, language } = useLanguage();
  const { current, retry, signIn, signOut } = useSession(language);
  const [signOutFailure, setSignOutFailure] = useState<Failure | null>(null);

  if (current.state === 'ready' && (current.session.mode === 'Demo' || current.session.user)) {
    const { user } = current.session;
    return (
      <Workspace
        key={user?.email}
        canAsk={current.session.explanations}
        documents={current.session.mode === 'Accounts' ? { canAnswer: current.session.answers } : null}
        account={user && (
          <div className="account">
            <span className="who">{user.displayName}<small>{user.tenantName}</small></span>
            <button type="button" className="quiet" onClick={async () => setSignOutFailure(await signOut())}>{t.signOut}</button>
            {/* A failed sign-out must never look like a successful one. */}
            {signOutFailure && <p role="alert">{t.signOutFailed}</p>}
          </div>
        )}
      />
    );
  }

  return (
    <>
      <header className="top">
        <Brand />
        <div className="preferences"><LanguagePicker /><ThemeToggle /></div>
      </header>
      <main>
        {current.state === 'ready' ? <SignIn expired={current.expired} onSignIn={signIn} />
          : current.state === 'failed' ? <Notice title={t.startFailed} detail={t.failure[current.failure]} onRetry={retry} />
            : <Notice title={t.starting} busy />}
      </main>
    </>
  );
}
