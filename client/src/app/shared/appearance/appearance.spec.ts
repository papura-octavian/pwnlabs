import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { AuthStore } from '../../core/auth/auth-store';
import { fakeToken } from '../../core/auth/token-claims';
import { THEME_STORAGE_KEY, ThemeStore } from '../../core/theme/theme-store';
import { Appearance } from './appearance';

describe('Appearance', () => {
  let fixture: ComponentFixture<Appearance>;
  let page: HTMLElement;
  const background = () => document.documentElement.style.getPropertyValue('--bg');

  beforeEach(async () => {
    localStorage.clear();
    localStorage.setItem(THEME_STORAGE_KEY, 'dark');
    TestBed.configureTestingModule({ imports: [Appearance], providers: [provideHttpClient(), provideHttpClientTesting()] });
    fixture = TestBed.createComponent(Appearance);
    page = fixture.nativeElement;
    await fixture.whenStable();
  });
  afterEach(() => localStorage.clear());

  const button = (text: string) => [...page.querySelectorAll('button')].find((b) => b.textContent!.trim() === text)!;

  it('a theme is shown at once and marked as current', async () => {
    button('Red neon').click();
    await fixture.whenStable();

    expect(background()).toBe('#0c0c0e');
    expect(button('Red neon').getAttribute('aria-pressed')).toBe('true');
    expect(button('Dark').getAttribute('aria-pressed')).toBe('false');
  });

  it('takes a colour of your own, and closing without saving drops it', async () => {
    const input = page.querySelector<HTMLInputElement>('#theme-background')!;
    input.value = '#101820';
    input.dispatchEvent(new Event('input'));
    expect(background()).toBe('#101820');

    page.querySelector<HTMLButtonElement>('[aria-label="Close"]')!.click();
    expect(background()).toBe('#13171e');
  });

  it('goes back to the red of the platform, without glow', async () => {
    button('Red neon').click();
    button('Back to Red').click();
    await fixture.whenStable();
    expect(button('Red').getAttribute('aria-pressed')).toBe('true');
    expect(button('Red neon').getAttribute('aria-pressed')).toBe('false');
    expect(document.documentElement.style.getPropertyValue('--glow-mark')).toBe('none');
  });

  it('says so when the colours could not be saved', async () => {
    const http = TestBed.inject(HttpTestingController);
    TestBed.inject(AuthStore).setToken(fakeToken({ sub: 'ana', role: 'Student' }));
    TestBed.tick();
    http.expectOne('/api/v1/users/me/theme').flush(null);

    button('Terminal').click();
    button('Save').click();
    http.expectOne('/api/v1/users/me/theme').flush(null, { status: 500, statusText: 'Error' });
    await fixture.whenStable();

    expect(page.querySelector('.error')).not.toBeNull();
    TestBed.inject(ThemeStore).cancelPreview();
    expect(background()).toBe('#13171e');
  });
});
