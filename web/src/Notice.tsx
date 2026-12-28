interface Props {
  title: string;
  detail?: string;
  busy?: boolean;
  onRetry?: () => void;
}

export function Notice({ title, detail, busy, onRetry }: Props) {
  return (
    <div className="notice" role={onRetry ? 'alert' : undefined} aria-busy={busy}>
      <p className="lead">{title}</p>
      {detail && <p>{detail}</p>}
      {onRetry && <button type="button" onClick={onRetry}>Try again</button>}
    </div>
  );
}
