import { useEffect, useRef, useState } from 'react';
import type { Failure } from './api';
import { useLanguage } from './i18n';

interface Props {
  expired: boolean;
  onSignIn: (email: string, password: string) => Promise<Failure | null>;
}

export function SignIn({ expired, onSignIn }: Props) {
  const { t } = useLanguage();
  const [failure, setFailure] = useState<Failure | null>(null);
  const [busy, setBusy] = useState(false);
  const password = useRef<HTMLInputElement>(null);

  // After a rejection the password is what the user corrects first.
  useEffect(() => {
    if (failure) password.current?.select();
  }, [failure]);

  async function submit(form: FormData) {
    if (busy) return;
    setBusy(true);
    setFailure(null);
    const result = await onSignIn(String(form.get('email')).trim(), String(form.get('password')));
    // On success this form is already gone.
    if (result) {
      setFailure(result);
      setBusy(false);
    }
  }

  return (
    <section className="sign-in">
      <h1>{t.signIn}</h1>
      <p className="because">{expired ? t.sessionExpired : t.signInIntro}</p>
      <form onSubmit={(event) => { event.preventDefault(); void submit(new FormData(event.currentTarget)); }}>
        <label htmlFor="email">{t.email}</label>
        <input id="email" name="email" type="email" autoComplete="username" required maxLength={256} />
        <label htmlFor="password">{t.password}</label>
        <input id="password" name="password" type="password" autoComplete="current-password" required maxLength={256} ref={password}
          aria-describedby={failure ? 'sign-in-failure' : undefined} />
        <p id="sign-in-failure" className="failure" role="alert">{failure && t.failure[failure]}</p>
        <button type="submit" className="primary" aria-disabled={busy}>{busy ? t.signingIn : t.signIn}</button>
      </form>
    </section>
  );
}
