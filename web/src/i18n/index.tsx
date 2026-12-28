import { createContext, use, useLayoutEffect, useMemo, useState, type ReactNode } from 'react';
import { en } from './en';
import { tr } from './tr';

// To add a language: write its file, list it here, and add it to Language.cs and the module texts on the server.
export const LANGUAGES = {
  tr: { name: 'Türkçe', messages: tr },
  en: { name: 'English', messages: en },
};
export type Language = keyof typeof LANGUAGES;
export type { Messages } from './tr';

const DEFAULT: Language = 'tr';
const STORAGE_KEY = 'language';
const isLanguage = (value: string | null): value is Language => value !== null && Object.hasOwn(LANGUAGES, value);

function useLanguageState() {
  const [language, setLanguage] = useState<Language>(() => {
    const stored = localStorage.getItem(STORAGE_KEY);
    return isLanguage(stored) ? stored : DEFAULT;
  });
  return useMemo(() => {
    const { messages } = LANGUAGES[language];
    const day = new Intl.DateTimeFormat(messages.locale, { day: 'numeric', month: 'long', year: 'numeric', timeZone: 'UTC' });
    return {
      language,
      t: messages,
      date: (at: string) => day.format(new Date(at)),
      setLanguage(next: string) {
        if (!isLanguage(next)) return;
        localStorage.setItem(STORAGE_KEY, next);
        setLanguage(next);
      },
    };
  }, [language]);
}

const Context = createContext<ReturnType<typeof useLanguageState> | null>(null);

export function LanguageProvider({ children }: { children: ReactNode }) {
  const value = useLanguageState();

  useLayoutEffect(() => {
    document.documentElement.lang = value.language;
    document.title = value.t.pageTitle;
    document.querySelector('meta[name="description"]')?.setAttribute('content', value.t.pageDescription);
  }, [value]);

  return <Context value={value}>{children}</Context>;
}

export function useLanguage() {
  const value = use(Context);
  if (!value) throw new Error('useLanguage needs a LanguageProvider.');
  return value;
}
