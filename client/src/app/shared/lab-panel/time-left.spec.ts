import { formatTimeLeft } from './time-left';

describe('formatTimeLeft', () => {
  it('shows minutes and seconds under an hour', () => {
    expect(formatTimeLeft((41 * 60 + 12) * 1000)).toBe('41:12 left');
  });

  it('adds the hours from one hour up', () => {
    expect(formatTimeLeft((65 * 60) * 1000)).toBe('1:05:00 left');
  });

  it('says Expired at zero or below', () => {
    expect(formatTimeLeft(0)).toBe('Expired');
    expect(formatTimeLeft(-5000)).toBe('Expired');
  });
});
