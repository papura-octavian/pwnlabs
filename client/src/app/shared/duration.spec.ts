import { formatDuration } from './duration';

describe('formatDuration', () => {
  it('says how long a session is, in words', () => {
    expect([50, 60, 90, 1440, 2 * 1440, 3 * 1440 + 61].map(formatDuration)).toEqual([
      '50 minutes', '1 hour', '1 hour 30 minutes', '24 hours', '2 days', '3 days 1 hour 1 minute',
    ]);
  });
});
