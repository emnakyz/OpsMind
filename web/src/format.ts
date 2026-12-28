// The same 24-hour form in every supported language.
const time = new Intl.DateTimeFormat('en-GB', { hour: '2-digit', minute: '2-digit', timeZone: 'UTC' });

export const clock = (at: number | string) => time.format(new Date(at));
export const shortId = (evidenceId: string) => evidenceId.slice(evidenceId.lastIndexOf('-') + 1);
