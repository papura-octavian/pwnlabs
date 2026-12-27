import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { MyRoom } from '../../core/api/my-room.model';
import { Room } from '../../core/api/room.model';
import { AuthStore } from '../../core/auth/auth-store';
import { Rooms } from './rooms';

const ROOMS = '/api/v1/rooms';
const MINE = '/api/v1/my-rooms';
const room = (slug: string, change: Partial<Room> = {}): Room => ({
  slug, title: slug, description: 'd', category: 'Web', difficulty: 'Easy', points: 20, storeSlug: slug, ...change,
});
const mine = (change: Partial<MyRoom> = {}): MyRoom => ({
  slug: 'invoices', title: 'invoices', status: 'Ready', verification: 'Automatic', hasSolver: true, usable: true, log: '', storeSlug: null,
  room: room('invoices', { storeSlug: null }), ...change,
});

describe('Rooms', () => {
  let http: HttpTestingController;

  function open(rooms: Room[], own: MyRoom[] = []) {
    const fixture = TestBed.createComponent(Rooms);
    const answer = (url: string, body: unknown) => {
      http.expectOne(url).flush(body as object);
      fixture.detectChanges();
    };
    answer(ROOMS, rooms);
    answer(MINE, own);
    return { fixture, answer, page: fixture.nativeElement as HTMLElement };
  }
  const link = (page: HTMLElement, text: string) => [...page.querySelectorAll('a')].find((a) => a.textContent!.trim() === text);
  const titles = (page: HTMLElement) => [...page.querySelectorAll('.rooms .name b')].map((b) => b.textContent);
  const button = (page: HTMLElement, text: string) => [...page.querySelectorAll('button')].find((b) => b.textContent!.trim() === text)!;

  beforeEach(() => {
    vi.useFakeTimers();
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])] });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => vi.useRealTimers());

  it('marks the rooms the user has solved', () => {
    TestBed.inject(AuthStore).setToken('token');
    const { answer, page } = open([room('shop')]);
    answer('/api/v1/users/me/solves', ['shop']);
    expect(page.querySelector('.rooms .sr-only')?.textContent).toContain('Solved');
  });

  it('offers the first rooms of the store to a teacher without rooms', () => {
    const { answer, page } = open([]);
    answer('/api/v1/store', { checkedAt: null, offline: false, rooms: [room('a', { difficulty: 'Intro' }), room('b'), room('c', { difficulty: 'Intro' })] });
    button(page, 'Install these 2').click();
    expect(http.expectOne('/api/v1/store/install').request.body).toEqual({ slugs: ['a', 'c'] });
  });

  it('shows a room that is on its way, and loads the rooms again when it is there', () => {
    const coming = mine({ slug: 'shop', status: 'Building', usable: false, storeSlug: 'shop', room: room('shop') });
    const { answer, page } = open([], [coming]);
    http.expectOne('/api/v1/store');
    expect(page.querySelector('.rooms li')!.textContent).toContain('Installing');
    expect(link(page, 'Try it yourself')).toBeUndefined();
    expect(page.querySelector('aside pre')!.textContent).toContain('Nothing written yet.');

    vi.advanceTimersByTime(2000);
    answer(MINE, []);
    answer(ROOMS, [room('shop')]);
    expect(link(page, 'Try it yourself')!.getAttribute('href')).toBe('/rooms/shop');
    vi.advanceTimersByTime(20000);
    http.expectNone(MINE);
  });

  it('removes a room of the store only after the question', () => {
    const { fixture, page } = open([room('shop')]);
    button(page, 'Remove').click();
    fixture.detectChanges();
    expect(page.querySelector('aside .ask')!.textContent).toContain('Past sessions keep their results');
    button(page, 'Remove room').click();
    http.expectOne({ method: 'DELETE', url: '/api/v1/store/shop' });
  });

  it('deletes a room made here, which has other choices', () => {
    const { fixture, page } = open([room('invoices', { storeSlug: null })], [mine()]);
    expect(page.querySelector('.note')!.textContent).toBe('Made by you');
    expect(['Log', 'Replace', 'Test again'].every((text) => !!button(page, text))).toBe(true);
    button(page, 'Delete').click();
    fixture.detectChanges();
    button(page, 'Delete room').click();
    http.expectOne({ method: 'DELETE', url: `${MINE}/invoices` });
  });

  it('says that the old version is in use when an update failed', () => {
    const { page } = open([room('shop')], [mine({ slug: 'shop', storeSlug: 'shop', status: 'Failed' })]);
    expect(page.querySelector('.note')!.textContent).toBe('Last update failed, the old version is in use');
    expect(button(page, 'Try again')).toBeTruthy();
  });

  it('shows the chosen room next to the list, and the first one before that', () => {
    const { fixture, page } = open([room('a', { version: 3 }), room('b', { needsKali: true, description: 'Read the logs.', topic: 'Logs', resources: { memoryMb: 36, maxMemoryMb: 128, maxCpu: 1 } })]);
    const side = () => page.querySelector('aside')!;
    expect(side().querySelector('h2')!.textContent).toBe('a');
    expect(side().querySelector('img')!.getAttribute('src')).toBe('/api/v1/store/a/image?v=3');

    page.querySelectorAll<HTMLButtonElement>('.rooms .name')[1].click();
    fixture.detectChanges();
    expect(side().textContent).toContain('Web, Logs, easy, 20 points');
    expect(side().textContent).toContain('Read the logs.');
    expect([...side().querySelectorAll('dd')].map((dd) => dd.textContent!.trim())).toEqual(['36 MB a student', 'Kali', '0']);
    expect(link(page, 'Use it in a session')!.getAttribute('href')).toBe('/sessions/new?room=b');
    expect(link(page, 'Try it yourself')!.getAttribute('href')).toBe('/rooms/b');
  });

  it('orders the rooms and shows them in pages', () => {
    const { fixture, page } = open(Array.from({ length: 13 }, (_, i) => room(`r${String(i).padStart(2, '0')}`, { added: `2026-12-${10 + i}T10:00:00Z` })));
    const press = (text: string) => {
      button(page, text).click();
      fixture.detectChanges();
    };
    press('12');
    expect(titles(page).length).toBe(12);
    press('Next');
    expect(titles(page)).toEqual(['r12']);
    press('Newest first');
    expect(titles(page)[0]).toBe('r12');
    expect(titles(page).length).toBe(12);
  });

  it('opens the page that has the room that was just uploaded', async () => {
    const { fixture, answer, page } = open(Array.from({ length: 30 }, (_, i) => room(`r${String(i).padStart(2, '0')}`)));
    const input = page.querySelector('input[type=file]') as HTMLInputElement;
    Object.defineProperty(input, 'files', { value: [new File(['x'], 'room.zip')] });
    input.dispatchEvent(new Event('change'));
    const coming = mine({ slug: 'zebra', status: 'Building', usable: false, log: 'Step 1', room: room('zebra', { storeSlug: null }) });
    http.expectOne({ method: 'POST', url: MINE }).flush(coming);
    answer(MINE, [coming]);
    fixture.detectChanges();
    expect(titles(page)).toContain('zebra');
    expect(page.querySelector('aside h2')!.textContent).toBe('zebra');
    expect(page.querySelector('aside pre')!.textContent).toBe('Step 1');
  });

  it('shows why an upload was refused', () => {
    const { fixture, page } = open([room('shop')]);
    const input = page.querySelector('input[type=file]') as HTMLInputElement;
    Object.defineProperty(input, 'files', { value: [new File(['x'], 'room.zip')] });
    input.dispatchEvent(new Event('change'));
    http.expectOne({ method: 'POST', url: MINE }).flush({ detail: 'The zip has no Dockerfile.' }, { status: 409, statusText: 'Conflict' });
    fixture.detectChanges();
    expect(page.querySelector('.error')?.textContent).toContain('The zip has no Dockerfile.');
  });
});
