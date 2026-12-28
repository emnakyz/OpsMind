const base = import.meta.env.BASE_URL;

export const Brand = () => (
  <a className="brand" href={base}><img src={`${base}logo.svg`} alt="" width="36" height="36" />OpsMind</a>
);
