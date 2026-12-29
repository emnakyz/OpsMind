import { shortId } from './format';
import { useLanguage } from './i18n';

export function Citations({ ids, onCite }: { ids: string[]; onCite: (id: string) => void }) {
  const { t } = useLanguage();
  return (
    <span className="citations">
      {ids.map((id) => (
        <button key={id} type="button" aria-label={t.showEvidence(shortId(id))} onClick={() => onCite(id)}>{shortId(id)}</button>
      ))}
    </span>
  );
}
