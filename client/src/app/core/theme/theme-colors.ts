// The four things a user picks. Every other colour of the platform is worked out from them.
export interface Theme {
  background: string;
  accent: string;
  text: string;
  // How strong the neon light around the accent is, from 0 to 100.
  glow: number;
}

export interface Preset extends Theme {
  name: string;
}

export const PRESETS: readonly Preset[] = [
  { name: 'Red', background: '#0c0c0e', accent: '#ff2e43', text: '#ebe9ea', glow: 0 },
  { name: 'Dark', background: '#13171e', accent: '#5b8def', text: '#dde4ee', glow: 0 },
  { name: 'Light', background: '#f4f6f9', accent: '#2b5fcf', text: '#17202b', glow: 0 },
  { name: 'Red neon', background: '#0c0c0e', accent: '#ff2e43', text: '#ebe9ea', glow: 70 },
  { name: 'Terminal', background: '#07100b', accent: '#3dff8b', text: '#d5eedd', glow: 45 },
  { name: 'Ultraviolet', background: '#120c1f', accent: '#b678ff', text: '#e8e0f5', glow: 55 },
  { name: 'Amber', background: '#14100a', accent: '#ffb31a', text: '#f1e6d2', glow: 30 },
  { name: 'Deep sea', background: '#06181c', accent: '#22d3c5', text: '#d6eceb', glow: 0 },
  { name: 'Rose', background: '#f8f1f4', accent: '#c2185b', text: '#2a1820', glow: 0 },
];

// Who never picked a theme gets this one. Its colours also stand in styles.scss, for the moment before Angular starts.
export const DEFAULT = PRESETS[0];
export const DARK = PRESETS[1];
export const LIGHT = PRESETS[2];

// Body text on its background, as WCAG AA asks.
const MIN_CONTRAST = 4.5;

export type CssVariables = Record<`--${string}`, string>;

export function sameTheme(a: Theme, b: Theme): boolean {
  return a.background === b.background && a.accent === b.accent && a.text === b.text && a.glow === b.glow;
}

export function isTheme(value: unknown): value is Theme {
  const theme = value as Theme | null;
  const isColor = (color: unknown) => typeof color === 'string' && /^#[0-9a-f]{6}$/i.test(color);
  return !!theme && isColor(theme.background) && isColor(theme.accent) && isColor(theme.text) && typeof theme.glow === 'number';
}

export function isDark(theme: Theme): boolean {
  return luminance(theme.background) < 0.18;
}

// The CSS variables of styles.scss for this theme. Colours that hold text are moved towards
// white or black until they can be read, so no choice of the user hides a part of the page.
export function cssVariables({ background, accent, text, glow }: Theme): CssVariables {
  const dark = luminance(background) < 0.18;
  const ink = readable(text, [background], 7);
  const surface = dark ? mix(background, ink, 0.05) : mix(background, '#ffffff', 0.75);
  const accentSoft = mix(surface, accent, 0.18);
  const raised = mix(background, ink, 0.1);
  const onPage = (color: string) => readable(color, [background, surface, raised, accentSoft], MIN_CONTRAST);
  const fill = readable(accent, [background, surface], 2);
  const light = (strength: number) => `rgba(${channels(fill).join(', ')}, ${((strength * glow) / 100).toFixed(2)})`;
  const signals = signalColors(hue(accent), dark);

  return {
    '--bg': background,
    '--surface': surface,
    '--raised': raised,
    '--border': mix(background, ink, 0.17),
    '--text': ink,
    '--muted': onPage(mix(ink, background, 0.38)),
    '--accent': fill,
    '--on-accent': contrast(fill, '#0b0b0d') >= contrast(fill, '#ffffff') ? '#0b0b0d' : '#ffffff',
    '--accent-soft': accentSoft,
    '--link': onPage(accent),
    '--success': onPage(signals.success),
    '--on-success': dark ? '#0b0b0d' : '#ffffff',
    '--danger': onPage(signals.danger),
    '--warning': onPage(signals.warning),
    '--track': mix(surface, accent, 0.45),
    '--now-line': glow > 0 ? fill : mix(ink, background, 0.55),
    '--glow-mark': glow > 0 ? `0 0 14px ${light(0.9)}` : 'none',
    '--glow-text': glow > 0 ? `0 0 26px ${light(0.75)}` : 'none',
    '--glow-button': glow > 0 ? `0 0 18px ${light(0.55)}` : 'none',
  };
}

// A warning must not look like a link: near red, amber or green accents it takes another colour.
function signalColors(accentHue: number | null, dark: boolean) {
  const near = (from: number, to: number) => accentHue !== null && accentHue >= from && accentHue < to;
  const red = near(0, 24) || near(330, 360);
  const amber = near(24, 62);
  const green = near(90, 165);

  return dark
    ? {
        danger: red ? '#ff9f43' : '#ee7d7d',
        warning: red ? '#f4e06a' : amber ? '#f7ea9a' : '#e3b566',
        success: green ? '#8fd3ff' : '#6cc28a',
      }
    : {
        danger: red ? '#994800' : '#b4332f',
        warning: red || amber ? '#6b5600' : '#8a5a00',
        success: green ? '#0b6aa0' : '#1d7a43',
      };
}

function readable(color: string, grounds: string[], min: number): string {
  const end = luminance(grounds[0]) < 0.18 ? '#ffffff' : '#000000';
  for (let step = 0; step < 20; step++) {
    const candidate = mix(color, end, step / 20);
    if (grounds.every((ground) => contrast(candidate, ground) >= min)) {
      return candidate;
    }
  }
  return end;
}

function channels(color: string): number[] {
  return [1, 3, 5].map((i) => parseInt(color.slice(i, i + 2), 16));
}

function mix(from: string, to: string, share: number): string {
  const target = channels(to);
  return '#' + channels(from).map((v, i) => Math.round(v + (target[i] - v) * share).toString(16).padStart(2, '0')).join('');
}

// Relative luminance and contrast, as WCAG defines them.
function luminance(color: string): number {
  const [r, g, b] = channels(color).map((v) => (v / 255 <= 0.03928 ? v / 255 / 12.92 : ((v / 255 + 0.055) / 1.055) ** 2.4));
  return 0.2126 * r + 0.7152 * g + 0.0722 * b;
}

export function contrast(a: string, b: string): number {
  const [low, high] = [luminance(a), luminance(b)].sort((x, y) => x - y);
  return (high + 0.05) / (low + 0.05);
}

// In degrees; null for a grey.
function hue(color: string): number | null {
  const [r, g, b] = channels(color);
  const max = Math.max(r, g, b);
  const spread = max - Math.min(r, g, b);
  if (spread < 25) {
    return null;
  }
  const sector = max === r ? (g - b) / spread : max === g ? (b - r) / spread + 2 : (r - g) / spread + 4;
  return (sector * 60 + 360) % 360;
}
