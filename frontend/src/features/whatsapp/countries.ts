/** Countries WhatsApp chat links understand local numbers for (matches the server's list). */
export const COUNTRY_CODES = [
  'PK', 'IN', 'BD', 'LK', 'NP', 'AF', 'IR', 'AE', 'SA', 'QA', 'OM', 'KW', 'BH', 'JO', 'EG', 'TR', 'MA', 'TN', 'KE', 'TZ',
  'ZA', 'NG', 'GB', 'IE', 'FR', 'DE', 'IT', 'ES', 'PT', 'NL', 'BE', 'CH', 'AT', 'SE', 'NO', 'DK', 'FI', 'PL', 'GR', 'US',
  'CA', 'MX', 'BR', 'AR', 'CL', 'CO', 'PE', 'AU', 'NZ', 'SG', 'MY', 'ID', 'TH', 'VN', 'PH', 'CN', 'HK', 'JP', 'KR', 'MV',
  'UZ', 'KZ', 'RU',
] as const;

/** [code, name] sorted by name in the viewer's language. */
export function countryOptions(): [string, string][] {
  let names: Intl.DisplayNames | null = null;
  try {
    names = new Intl.DisplayNames(undefined, { type: 'region' });
  } catch {
    names = null;
  }
  return COUNTRY_CODES.map((c): [string, string] => [c, names?.of(c) ?? c]).sort((a, b) => a[1].localeCompare(b[1]));
}
