import { useLanguage } from './i18n';

interface Props {
  title: string;
  detail?: string;
  busy?: boolean;
  onRetry?: () => void;
}

export function Notice({ title, detail, busy, onRetry }: Props) {
  const { t } = useLanguage();
  return (
    <div className="notice" role={onRetry ? 'alert' : undefined} aria-busy={busy}>
      <p className="lead">{title}</p>
      {detail && <p>{detail}</p>}
      {onRetry && <button type="button" onClick={onRetry}>{t.tryAgain}</button>}
    </div>
  );
}
