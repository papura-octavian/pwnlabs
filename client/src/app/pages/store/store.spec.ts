import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ActivatedRoute, Router, provideRouter } from '@angular/router';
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
  const titles = (page: HTMLElement) => [...page.querySelectorAll('.name a')].map((a) => a.textContent);
  const showInstalled = (page: HTMLElement) => page.querySelector<HTMLInputElement>('.bar input[type=checkbox]');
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
    const word = [...page.querySelectorAll<HTMLButtonElement>('app-room-filter button')].find((b) => b.textContent!.includes('update-available'))!;
    expect(word.textContent).toMatch(/update-available\s*1/);
    word.click();
    fixture.detectChanges();
    expect(titles(page)).toEqual(['c']);

    showInstalled(page)!.click();
    fixture.componentInstance['line'].set('installed update-available ');
    fixture.detectChanges();
    expect(titles(page)).toEqual(['c']);
    fixture.componentInstance['line'].set('installed -update-available ');
    fixture.detectChanges();
    expect(titles(page)).toEqual(['b']);
  });

  it('hides the installed rooms until they are asked for', () => {
    const { fixture, page } = open([
      room('a'), room('b', { state: 'Installed', roomSlug: 'b' }), room('c', { state: 'Update', roomSlug: 'c' }), room('d', { state: 'Failed' }),
    ]);
    expect(titles(page)).toEqual(['a', 'c', 'd']);
    expect(page.querySelector('.count')!.textContent).toContain('3 of 3');

    showInstalled(page)!.click();
    fixture.detectChanges();
    expect(titles(page)).toEqual(['a', 'b', 'c', 'd']);

    showInstalled(page)!.click();
    fixture.detectChanges();
    expect(titles(page)).toEqual(['a', 'c', 'd']);
  });

  it('has nothing to show or hide when no room is installed', () => {
    expect(showInstalled(open([room('a')]).page)).toBeNull();
  });

  it('says that the rooms that fit are installed already', () => {
    const { fixture, page } = open([room('a'), room('shop', { state: 'Installed', roomSlug: 'shop' })]);
    fixture.componentInstance['line'].set('shop ');
    fixture.detectChanges();
    expect(page.querySelector('.none')!.textContent).toContain('You have already installed what fits these words.');

    button(page, 'Show installed')!.click();
    fixture.detectChanges();
    expect(titles(page)).toEqual(['shop']);
  });

  it('says that every room is installed already', () => {
    const { page } = open([room('shop', { state: 'Installed', roomSlug: 'shop' })]);
    expect(page.querySelector('.none')!.textContent).toContain('You have already installed every room.');
  });

  it('keeps the choice in the address, next to the words', () => {
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    const { fixture, page } = open([room('a'), room('b', { state: 'Installed', roomSlug: 'b' })]);
    showInstalled(page)!.click();
    expect(navigate.mock.lastCall![1]!.queryParams).toMatchObject({ q: null, installed: 1 });
    fixture.componentInstance['setLine']('web ');
    expect(navigate.mock.lastCall![1]!.queryParams).toMatchObject({ q: 'web', installed: 1 });
  });

  it('reads the choice from the address', () => {
    TestBed.inject(ActivatedRoute).snapshot.queryParams = { installed: '1' };
    const { page } = open([room('b', { state: 'Installed', roomSlug: 'b' })]);
    expect(showInstalled(page)!.checked).toBe(true);
    expect(titles(page)).toEqual(['b']);
  });

  it('shows one page of rooms, as large as it was asked for', () => {
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    const { fixture, page } = open(Array.from({ length: 30 }, (_, i) => room(`r${String(i).padStart(2, '0')}`)));
    const press = (text: string) => {
      button(page, text)!.click();
      fixture.detectChanges();
    };
    expect(titles(page).length).toBe(24);
    expect(page.querySelector('app-pager')!.textContent).toContain('1 to 24 of 30 rooms');
    expect(button(page, 'Previous')!.disabled).toBe(true);

    press('Next');
    expect(titles(page)).toEqual(['r24', 'r25', 'r26', 'r27', 'r28', 'r29']);
    expect(button(page, 'Next')!.disabled).toBe(true);
    expect(navigate.mock.lastCall![1]!.queryParams).toMatchObject({ page: 2 });

    // Another size starts again from the first page.
    press('12');
    expect(titles(page).length).toBe(12);
    expect(navigate.mock.lastCall![1]!.queryParams).toMatchObject({ per: 12, page: null });

    press('All');
    expect(titles(page).length).toBe(30);
    expect(button(page, 'Next')).toBeUndefined();
  });

  it('opens on the page and in the order of the address', () => {
    TestBed.inject(ActivatedRoute).snapshot.queryParams = { per: '12', page: '2', sort: 'points' };
    const { page } = open(Array.from({ length: 14 }, (_, i) => room(`r${i}`, { points: i })));
    expect(titles(page)).toEqual(['r1', 'r0']);
  });

  it('puts the newest rooms first and marks the ones that came after the store opened', () => {
    vi.setSystemTime(new Date('2026-12-28T10:00:00Z'));
    const { fixture, page } = open([
      room('first', { added: '2026-12-24T20:29:58Z' }), room('last', { added: '2026-12-25T12:30:00Z', points: 60 }),
      room('later', { added: '2026-12-25T12:16:00Z', points: 90 }), room('unknown'),
    ]);
    expect(page.textContent).not.toContain('added');
    button(page, 'Newest first')!.click();
    fixture.detectChanges();
    expect(titles(page)).toEqual(['last', 'later', 'first', 'unknown']);
    expect([...page.querySelectorAll('li')].map((li) => !!li.querySelector('.new'))).toEqual([true, true, false, false]);
    expect(page.querySelector('.name + p')!.textContent).toContain('added 25 Dec');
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
