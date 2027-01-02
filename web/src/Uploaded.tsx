import type { Origin } from './api';
import { clock } from './format';
import { useLanguage } from './i18n';

export function Uploaded({ uploadedAtUtc, uploadedBy }: Origin) {
  const { t, date } = useLanguage();
  return (
    <>
      {uploadedBy && <span>{t.uploadedBy}<bdi>{uploadedBy}</bdi></span>}
      <span>{date(uploadedAtUtc)} <time dateTime={uploadedAtUtc}>{clock(uploadedAtUtc)}</time> UTC</span>
    </>
  );
}
