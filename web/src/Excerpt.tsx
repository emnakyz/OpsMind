import type { Origin, Place } from './api';
import { useLanguage } from './i18n';
import { Uploaded } from './Uploaded';

function PlaceText({ place: { page, heading, fromLine, toLine } }: { place: Place }) {
  const { t } = useLanguage();
  if (page !== undefined) return t.placePage(page);
  // Labelled and quoted, because a heading can read like a label of OpsMind.
  if (heading) return <>{t.placeHeading[0]}<bdi>{heading}</bdi>{t.placeHeading[1]}</>;
  return fromLine === undefined ? t.placeStart : t.placeLines(fromLine, toLine ?? fromLine);
}

interface Props {
  id?: string;
  number?: number;
  name?: string;
  origin?: Origin;
  place: Place;
  text: string;
  note?: string;
}

// Original text of a document. Anybody in the tenant can upload one, so it stays plain text, and bdi keeps its writing direction from reordering ours.
export function Excerpt({ id, number, name, origin, place, text, note }: Props) {
  return (
    <li id={id} tabIndex={id ? -1 : undefined}>
      <p className="meta">
        {number !== undefined && <strong>{number}</strong>}
        {name !== undefined && <strong><bdi>{name}</bdi></strong>}
        <span><PlaceText place={place} /></span>
        {origin && <Uploaded {...origin} />}
        {note && <span>{note}</span>}
      </p>
      <p className="message" dir="auto">{text}</p>
    </li>
  );
}
