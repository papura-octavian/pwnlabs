// "41:12 left", or "1:05:00 left" when an hour or more remains.
export function formatTimeLeft(remainingMs: number): string {
  const clock = formatClock(remainingMs);
  return clock ? `${clock} left` : 'Expired';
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
