/** "YYYY-MM-DDTHH:mm" (the value format of <input type="datetime-local">) for an instant in a time zone. */
export function toLocalInputValue(date: Date, timeZone: string): string {
  const parts = Object.fromEntries(
    new Intl.DateTimeFormat('en-CA', {
      timeZone,
      year: 'numeric',
      month: '2-digit',
      day: '2-digit',
      hour: '2-digit',
      minute: '2-digit',
      hourCycle: 'h23',
    })
      .formatToParts(date)
      .map((p) => [p.type, p.value]),
  );
  return `${parts.year}-${parts.month}-${parts.day}T${parts.hour}:${parts.minute}`;
}

/** The next quarter hour, at least `minutesAhead` from now — a sensible default schedule slot. */
export function defaultScheduleValue(timeZone: string, minutesAhead = 60): string {
  const slot = new Date(Date.now() + minutesAhead * 60_000);
  slot.setMinutes(Math.ceil(slot.getMinutes() / 15) * 15, 0, 0);
  return toLocalInputValue(slot, timeZone);
}

/** Formats an instant in the agency's time zone, e.g. "Thu, Nov 6, 9:30 AM". */
export function formatInZone(iso: string, timeZone: string): string {
  return new Intl.DateTimeFormat(undefined, { timeZone, weekday: 'short', month: 'short', day: 'numeric', hour: 'numeric', minute: '2-digit' }).format(
    new Date(iso),
  );
}
