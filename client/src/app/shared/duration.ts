const UNITS: [string, number][] = [['day', 24 * 60], ['hour', 60], ['minute', 1]];

// "50 minutes", "1 hour 30 minutes", "24 hours", "3 days".
export function formatDuration(minutes: number): string {
  // One day reads better in hours.
  const units = minutes < 2 * 24 * 60 ? UNITS.slice(1) : UNITS;
  const parts: string[] = [];
  let rest = minutes;
  for (const [name, size] of units) {
    const count = Math.floor(rest / size);
    rest -= count * size;
    if (count) {
      parts.push(`${count} ${name}${count === 1 ? '' : 's'}`);
    }
  }
  return parts.join(' ') || '0 minutes';
}
