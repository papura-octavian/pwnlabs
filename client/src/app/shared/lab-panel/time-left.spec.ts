import { formatTimeLeft } from './time-left';

describe('formatTimeLeft', () => {
  it('shows whole minutes while there is time', () => {
    expect(formatTimeLeft((41 * 60 + 12) * 1000)).toBe('41 min left');
    expect(formatTimeLeft(65 * 60 * 1000)).toBe('1 h 5 min left');
    expect(formatTimeLeft(60 * 60 * 1000)).toBe('1 h left');
  });

  it('shows the seconds in the last minutes', () => {
    expect(formatTimeLeft((4 * 60 + 9) * 1000)).toBe('4:09 left');
  });

  it('says Expired at zero or below', () => {
    expect(formatTimeLeft(0)).toBe('Expired');
    expect(formatTimeLeft(-5000)).toBe('Expired');
  });
});
