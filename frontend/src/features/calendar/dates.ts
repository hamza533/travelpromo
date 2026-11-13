// Calendar days are plain "YYYY-MM-DD" keys in the agency's time zone. The arithmetic runs on UTC
// midnights so the browser's own zone and DST never shift a day.

export type DayKey = string;

const toDate = (key: DayKey) => new Date(`${key}T00:00:00Z`);
const toKey = (date: Date): DayKey => date.toISOString().slice(0, 10);

export function addDays(key: DayKey, days: number): DayKey {
  const d = toDate(key);
  d.setUTCDate(d.getUTCDate() + days);
  return toKey(d);
}

export function addMonths(key: DayKey, months: number): DayKey {
  const d = toDate(`${key.slice(0, 7)}-01`);
  d.setUTCMonth(d.getUTCMonth() + months);
  return toKey(d);
}

/** Weeks start on Monday. */
export function startOfWeek(key: DayKey): DayKey {
  const dow = (toDate(key).getUTCDay() + 6) % 7;
  return addDays(key, -dow);
}

export function weekDays(key: DayKey): DayKey[] {
  const start = startOfWeek(key);
  return Array.from({ length: 7 }, (_, i) => addDays(start, i));
}

/** Whole weeks covering the month of `key` (4–6 rows). */
export function monthDays(key: DayKey): DayKey[] {
  const first = `${key.slice(0, 7)}-01`;
  const start = startOfWeek(first);
  const end = addDays(addMonths(first, 1), -1);
  const days: DayKey[] = [];
  for (let day = start; day <= end || days.length % 7 !== 0; day = addDays(day, 1)) days.push(day);
  return days;
}

export const sameMonth = (a: DayKey, b: DayKey) => a.slice(0, 7) === b.slice(0, 7);

export function formatDay(key: DayKey, options: Intl.DateTimeFormatOptions): string {
  return new Intl.DateTimeFormat(undefined, { timeZone: 'UTC', ...options }).format(toDate(key));
}

/** "09:30" → "9:30 AM" in the user's locale. */
export function formatTime(hhmm: string): string {
  const [h, m] = hhmm.split(':').map(Number);
  return new Intl.DateTimeFormat(undefined, { timeZone: 'UTC', hour: 'numeric', minute: '2-digit' }).format(Date.UTC(2000, 0, 1, h, m));
}
