import type { Place } from './api';
import { useLanguage, type Messages } from './i18n';

function placeText({ page, heading, fromLine, toLine }: Place, t: Messages) {
  if (page !== undefined) return t.placePage(page);
  if (heading) return heading;
  return fromLine === undefined ? t.placeStart : t.placeLines(fromLine, toLine ?? fromLine);
}

interface Props {
  id?: string;
  number?: number;
  name?: string;
  place: Place;
  text: string;
  note?: string;
}

// Original text of a document. Anybody in the tenant can upload one, so it stays plain text, and bdi keeps its writing direction from reordering ours.
export function Excerpt({ id, number, name, place, text, note }: Props) {
  const { t } = useLanguage();
  return (
    <li id={id} tabIndex={id ? -1 : undefined}>
      <p className="meta">
        {number !== undefined && <strong>{number}</strong>}
        {name !== undefined && <strong><bdi>{name}</bdi></strong>}
        <bdi>{placeText(place, t)}</bdi>
        {note && <span>{note}</span>}
      </p>
      <p className="message" dir="auto">{text}</p>
    </li>
  );
}
