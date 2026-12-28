import { LANGUAGES, useLanguage } from './i18n';

export function LanguagePicker() {
  const { language, setLanguage, t } = useLanguage();
  return (
    <select className="language" aria-label={t.language} value={language} onChange={(event) => setLanguage(event.target.value)}>
      {Object.entries(LANGUAGES).map(([code, { name }]) => <option key={code} value={code} lang={code}>{name}</option>)}
    </select>
  );
}
