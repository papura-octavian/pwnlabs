import { DARK, PRESETS, Theme, contrast, cssVariables } from './theme-colors';

const TEXTS = ['--text', '--muted', '--link', '--success', '--danger', '--warning'] as const;
const GROUNDS = ['--bg', '--surface', '--raised', '--accent-soft'] as const;

// Choices that would hide the page if they were used as they are.
const AWKWARD: Theme[] = [
  { background: '#000000', accent: '#000000', text: '#000000', glow: 100 },
  { background: '#ffffff', accent: '#ffff00', text: '#ffffff', glow: 100 },
  { background: '#808080', accent: '#808080', text: '#808080', glow: 0 },
  { background: '#1a2b1f', accent: '#ff7ad9', text: '#1a2b1f', glow: 50 },
];

describe('cssVariables', () => {
  for (const theme of PRESETS) {
    it(`${theme.name}: every text can be read on every ground`, () => {
      const colors = cssVariables(theme);
      for (const text of TEXTS) {
        for (const ground of GROUNDS) {
          expect(contrast(colors[text], colors[ground]), `${text} on ${ground}`).toBeGreaterThanOrEqual(4.5);
        }
      }
      expect(contrast(colors['--on-accent'], colors['--accent'])).toBeGreaterThanOrEqual(4.5);
      expect(contrast(colors['--on-success'], colors['--success'])).toBeGreaterThanOrEqual(4.5);
    });
  }

  it('makes unreadable choices readable on the page and its panels', () => {
    for (const theme of AWKWARD) {
      const colors = cssVariables(theme);
      for (const text of TEXTS) {
        expect(contrast(colors[text], colors['--surface']), `${text}, ${JSON.stringify(theme)}`).toBeGreaterThanOrEqual(4.5);
      }
      expect(contrast(colors['--accent'], colors['--surface'])).toBeGreaterThanOrEqual(1.9);
    }
  });

  it('a red accent moves the warnings away from red', () => {
    const red = cssVariables(PRESETS.find((p) => p.name === 'Red neon')!);
    expect(red['--danger']).not.toBe(cssVariables(DARK)['--danger']);
    expect(red['--danger']).not.toBe(red['--link']);
  });

  it('has light around the accent only when there is glow', () => {
    expect(cssVariables(DARK)['--glow-mark']).toBe('none');
    expect(cssVariables({ ...DARK, glow: 50 })['--glow-mark']).toContain('rgba(91, 141, 239, 0.45)');
  });
});
