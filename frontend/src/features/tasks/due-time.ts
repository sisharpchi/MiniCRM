function localParts(value: number, timeZone: string) {
  const format = new Intl.DateTimeFormat("sv-SE", {
    timeZone,
    year: "numeric",
    month: "2-digit",
    day: "2-digit",
    hour: "2-digit",
    minute: "2-digit",
    hourCycle: "h23",
  });
  const parts = Object.fromEntries(
    format.formatToParts(value).map(({ type, value }) => [type, value]),
  );
  return (
    parts.year.padStart(4, "0") +
    "-" +
    parts.month +
    "-" +
    parts.day +
    "T" +
    parts.hour +
    ":" +
    parts.minute
  );
}

export function toLocalDue(iso: string, zone: string) {
  return localParts(Date.parse(iso), zone);
}

export function toUtcDue(value: string, zone: string) {
  if (!/^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}$/.test(value)) return null;
  const requested = Date.parse(value + ":00Z");
  if (!Number.isFinite(requested)) return null;
  const adjustment = (instant: number) =>
    requested - Date.parse(localParts(instant, zone) + ":00Z");
  const candidate = requested + adjustment(requested);
  const adjusted = candidate + adjustment(candidate);
  // Reject wall-clock values skipped by a daylight-saving change.
  return localParts(adjusted, zone) === value
    ? new Date(adjusted).toISOString()
    : null;
}
