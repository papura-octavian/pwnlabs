import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { AuthStore } from '../auth/auth-store';
import { fakeToken } from '../auth/token-claims';
import { DARK, DEFAULT, LIGHT, PRESETS } from './theme-colors';
import { THEME_STORAGE_KEY, ThemeStore } from './theme-store';

const URL = '/api/v1/users/me/theme';
const { name: _, ...RED } = PRESETS.find((p) => p.name === 'Red neon')!;

describe('ThemeStore', () => {
  let http: HttpTestingController;
  const root = document.documentElement;

  beforeEach(() => {
    localStorage.clear();
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
  });
  afterEach(() => {
    http.verify();
    localStorage.clear();
  });

  function signIn(claims = {}) {
    TestBed.inject(AuthStore).setToken(fakeToken({ sub: 'ana', role: 'Student', ...claims }));
    TestBed.tick();
  }

  it('starts in red, also on a device that asks for light pages', () => {
    vi.stubGlobal('matchMedia', () => ({ matches: true }));
    expect(TestBed.inject(ThemeStore).theme()).toEqual(DEFAULT);
    expect(root.style.getPropertyValue('--accent')).toBe('#ff2e43');
    expect(root.style.getPropertyValue('--glow-mark')).toBe('none');
    vi.unstubAllGlobals();
  });

  it('starts with the theme kept in the browser and applies it to <html>', () => {
    localStorage.setItem(THEME_STORAGE_KEY, JSON.stringify({ theme: RED }));

    expect(TestBed.inject(ThemeStore).theme()).toEqual(RED);
    expect(root.dataset['theme']).toBe('dark');
    expect(root.style.getPropertyValue('--accent')).toBe('#ff2e43');
  });

  it('understands the word kept by the old light and dark switch', () => {
    localStorage.setItem(THEME_STORAGE_KEY, 'light');

    expect(TestBed.inject(ThemeStore).theme()).toEqual(LIGHT);
    expect(root.dataset['theme']).toBe('light');
  });

  it('falls back when the browser holds something that is not a theme', () => {
    localStorage.setItem(THEME_STORAGE_KEY, JSON.stringify({ theme: { ...RED, accent: 'red;' } }));
    expect(TestBed.inject(ThemeStore).theme()).toEqual(DEFAULT);
  });

  it('a preview changes the page, and cancelling it brings the saved theme back', () => {
    localStorage.setItem(THEME_STORAGE_KEY, 'dark');
    const store = TestBed.inject(ThemeStore);

    store.preview(RED);
    expect(root.style.getPropertyValue('--bg')).toBe(RED.background);
    expect(localStorage.getItem(THEME_STORAGE_KEY)).toBe('dark');

    store.cancelPreview();
    expect(root.style.getPropertyValue('--bg')).toBe(DARK.background);
  });

  it('takes the theme of the account after sign-in', () => {
    const store = TestBed.inject(ThemeStore);
    signIn();

    http.expectOne(URL).flush(RED);

    expect(store.theme()).toEqual(RED);
    expect(JSON.parse(localStorage.getItem(THEME_STORAGE_KEY)!).css['--accent']).toBe('#ff2e43');
  });

  it('save sends the theme to the account and keeps it in the browser', () => {
    const store = TestBed.inject(ThemeStore);
    signIn();
    http.expectOne(URL).flush(null);

    store.preview(RED);
    store.save().subscribe();
    const request = http.expectOne(URL);
    expect(request.request.method).toBe('PUT');
    expect(request.request.body).toEqual(RED);
    request.flush(null);

    store.cancelPreview();
    expect(store.theme()).toEqual(RED);
  });

  it('signing out keeps the theme, without the one being tried', () => {
    const store = TestBed.inject(ThemeStore);
    signIn();
    http.expectOne(URL).flush(RED);
    store.preview(LIGHT);

    TestBed.inject(AuthStore).clear();
    TestBed.tick();

    expect(store.theme()).toEqual(RED);
    expect(root.style.getPropertyValue('--bg')).toBe(RED.background);
    expect(JSON.parse(localStorage.getItem(THEME_STORAGE_KEY)!).theme).toEqual(RED);
  });

  it('an account without a theme does not get the one of the person before', () => {
    const store = TestBed.inject(ThemeStore);
    signIn();
    http.expectOne(URL).flush(RED);
    TestBed.inject(AuthStore).clear();
    TestBed.tick();

    signIn({ sub: 'dan' });
    http.expectOne(URL).flush(null);

    expect(store.theme()).toEqual(DEFAULT);
    expect(localStorage.getItem(THEME_STORAGE_KEY)).toBeNull();
  });

  it('asks for nothing while the generated password is not changed', () => {
    TestBed.inject(ThemeStore);
    signIn({ mustChangePassword: 'true' });
    http.expectNone(URL);
  });
});
