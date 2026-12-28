import { useCallback, useEffect, useState } from 'react';
import { EXPORTED, failureOf, RequestError, type Failure } from './api';

export interface User {
  displayName: string;
  email: string;
  tenantName: string;
}

export interface Session {
  mode: 'Demo' | 'Accounts';
  user: User | null;
}

export type SessionState =
  | { state: 'loading' }
  | { state: 'failed'; failure: Failure }
  // `expired` tells a user who was signed in why the sign-in form is back.
  | { state: 'ready'; session: Session; expired: boolean };

const URL = '/api/v1/session';

async function request(method: 'GET' | 'POST' | 'DELETE', language: string, body?: object) {
  const response = await fetch(URL, {
    method,
    headers: { 'Accept-Language': language, ...(body && { 'Content-Type': 'application/json' }) },
    body: body && JSON.stringify(body),
  });
  if (!response.ok) {
    throw new RequestError(response.status === 401 ? 'signInRejected' : response.status === 429 ? 'tooMany' : 'unexpected');
  }
  return response;
}

const readSession = async (language: string): Promise<Session> =>
  EXPORTED ? { mode: 'Demo', user: null } : (await request('GET', language)).json();

export function useSession(language: string) {
  const [current, setCurrent] = useState<SessionState>({ state: 'loading' });

  const load = useCallback(async (expired: boolean) => {
    try {
      const session = await readSession(language);
      setCurrent({ state: 'ready', session, expired: expired && !session.user });
    } catch (error) {
      setCurrent({ state: 'failed', failure: failureOf(error) });
    }
  }, []);

  useEffect(() => {
    void load(false);
    // Any request can find out that the session has ended.
    const onSignedOut = () => void load(true);
    addEventListener('opsmind:signed-out', onSignedOut);
    return () => removeEventListener('opsmind:signed-out', onSignedOut);
  }, [load]);

  return {
    current,
    retry() {
      setCurrent({ state: 'loading' });
      void load(false);
    },
    /** Returns why it failed, or null. */
    async signIn(email: string, password: string): Promise<Failure | null> {
      try {
        const session: Session = await (await request('POST', language, { email, password })).json();
        setCurrent({ state: 'ready', session, expired: false });
        return null;
      } catch (error) {
        return failureOf(error);
      }
    },
    async signOut(): Promise<Failure | null> {
      try {
        await request('DELETE', language);
        setCurrent({ state: 'ready', session: { mode: 'Accounts', user: null }, expired: false });
        return null;
      } catch (error) {
        return failureOf(error);
      }
    },
  };
}
