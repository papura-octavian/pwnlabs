import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { StoreRoom } from '../../core/api/store.model';
import { Store } from './store';

const URL = '/api/v1/store';
const room = (slug: string, change: Partial<StoreRoom> = {}): StoreRoom => ({
  slug, title: slug, description: 'd', author: 'pwnlabs', category: 'Web', difficulty: 'Easy', points: 20, version: 1, hasImage: true,
  state: 'Available', roomSlug: null, resources: { memoryMb: 40, maxMemoryMb: 128, maxCpu: 0.5 }, ...change,
});

describe('Store', () => {
  let http: HttpTestingController;

  function open(rooms: StoreRoom[], offline = false) {
    const fixture = TestBed.createComponent(Store);
    const answer = (list: StoreRoom[]) => {
      http.expectOne(URL).flush({ checkedAt: new Date().toISOString(), offline, rooms: list });
      fixture.detectChanges();
    };
    answer(rooms);
    return { fixture, answer, page: fixture.nativeElement as HTMLElement };
  }
  const button = (page: HTMLElement, text: string) => [...page.querySelectorAll('button')].find((b) => b.textContent!.trim() === text);

  beforeEach(() => {
    vi.useFakeTimers();
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])] });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => vi.useRealTimers());

  it('installs a room and asks again until it is ready', () => {
    const { page, answer } = open([room('shop')]);
    expect(page.querySelector('img')!.getAttribute('src')).toBe('/api/v1/store/shop/image?v=1');

    button(page, 'Install')!.click();
    const request = http.expectOne(`${URL}/install`);
    expect(request.request.body).toEqual({ slugs: ['shop'] });
    request.flush([{ slug: 'shop', error: null }]);
    answer([room('shop', { state: 'Installing' })]);
    expect(page.textContent).toContain('Installing 1 room. You can leave this page.');

    vi.advanceTimersByTime(3000);
    answer([room('shop', { state: 'Installed', roomSlug: 'shop' })]);
    expect(page.querySelector('.name .success')!.textContent).toBe('Installed');
    vi.advanceTimersByTime(30000);
    http.expectNone(URL);
  });

  it('finds the rooms with a newer version', () => {
    const { fixture, page } = open([room('a'), room('b', { state: 'Installed', roomSlug: 'b' }), room('c', { state: 'Update', roomSlug: 'c' })]);
    const titles = () => [...page.querySelectorAll('.name a')].map((a) => a.textContent);
    const word = [...page.querySelectorAll<HTMLButtonElement>('app-room-filter button')].find((b) => b.textContent!.includes('update-available'))!;
    expect(word.textContent).toMatch(/update-available\s*1/);
    word.click();
    fixture.detectChanges();
    expect(titles()).toEqual(['c']);

    fixture.componentInstance['line'].set('installed update-available ');
    fixture.detectChanges();
    expect(titles()).toEqual(['c']);
    fixture.componentInstance['line'].set('installed -update-available ');
    fixture.detectChanges();
    expect(titles()).toEqual(['b']);
  });

  it('installs together only the rooms that are not there yet', () => {
    const { page } = open([room('a'), room('b'), room('c', { state: 'Installed', roomSlug: 'c' }), room('d', { state: 'Update', roomSlug: 'd' })]);
    expect(button(page, 'Update')).toBeTruthy();
    button(page, 'Install all 2')!.click();
    expect(http.expectOne(`${URL}/install`).request.body).toEqual({ slugs: ['a', 'b'] });
  });

  it('sends a long list in parts', () => {
    const { page } = open(Array.from({ length: 120 }, (_, i) => room(`r${i}`)));
    button(page, 'Install all 120')!.click();
    const first = http.expectOne(`${URL}/install`);
    expect(first.request.body.slugs.length).toBe(100);
    first.flush([]);
    expect(http.expectOne(`${URL}/install`).request.body.slugs.length).toBe(20);
  });

  it('says why a room could not be installed', () => {
    const { page, answer } = open([room('shop')]);
    button(page, 'Install')!.click();
    http.expectOne(`${URL}/install`).flush([{ slug: 'shop', error: 'The package does not match its checksum.' }]);
    answer([room('shop')]);
    expect(page.querySelector('.error')!.textContent).toContain('does not match its checksum');
  });

  it('shows the last list when the store does not answer, without installing', () => {
    const { page } = open([room('shop'), room('b')], true);
    expect(page.querySelector('[role=alert]')!.textContent).toContain('The store does not answer');
    expect(button(page, 'Install')!.disabled).toBe(true);
    expect(button(page, 'Install all 2')).toBeUndefined();
  });
});
