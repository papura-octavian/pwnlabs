const MINUTE = 60_000;
// Below this the seconds matter; above it a clock that runs only draws the eye.
const SECONDS_FROM_MS = 10 * MINUTE;

// "41 min left", "2 h 5 min left", or "4:59 left" near the end.
export function formatTimeLeft(remainingMs: number): string {
  if (remainingMs < SECONDS_FROM_MS) {
    const clock = formatClock(remainingMs);
    return clock ? `${clock} left` : 'Expired';
  }
  const minutes = Math.round(remainingMs / MINUTE);
  const hours = Math.floor(minutes / 60);
  return [hours && `${hours} h`, minutes % 60 && `${minutes % 60} min`, 'left'].filter(Boolean).join(' ');
}

// "41:12" or "1:05:00"; null when no time is left.
export function formatClock(remainingMs: number): string | null {
  const totalSeconds = Math.max(0, Math.floor(remainingMs / 1000));
  if (totalSeconds === 0) {
    return null;
  }

  const hours = Math.floor(totalSeconds / 3600);
  const minutes = Math.floor((totalSeconds % 3600) / 60);
  const seconds = totalSeconds % 60;
  const pad = (n: number) => String(n).padStart(2, '0');

  const clock = hours > 0 ? `${hours}:${pad(minutes)}:${pad(seconds)}` : `${minutes}:${pad(seconds)}`;
  return clock;
}
