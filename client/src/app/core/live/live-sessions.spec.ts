import { TestBed } from '@angular/core/testing';
import { provideHttpClient, HttpErrorResponse } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { Subject, defer, of, throwError } from 'rxjs';
import { LiveSessions } from './live-sessions';

describe('LiveSessions', () => {
  let live: LiveSessions;
  let changed: Subject<string>;

  beforeEach(() => {
    vi.useFakeTimers();
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    live = TestBed.inject(LiveSessions);
    changed = (live as unknown as { changed: Subject<string> }).changed;
  });

  afterEach(() => vi.useRealTimers());

  it('answers many changes at once with one load', () => {
    let loads = 0;
    const page = live.watch(() => of(++loads), 's1').subscribe();
    expect(loads).toBe(1);

    for (let i = 0; i < 25; i++) changed.next('s1');
    changed.next('another session');
    vi.advanceTimersByTime(250);
    expect(loads).toBe(2);

    // The connection came back: something may have been missed.
    changed.next('');
    vi.advanceTimersByTime(250);
    expect(loads).toBe(3);
    page.unsubscribe();
  });

  it('asks again soon after a failure, and keeps following the session', () => {
    let loads = 0;
    const seen: number[] = [];
    const load = () => defer(() => (++loads === 1 ? throwError(() => new HttpErrorResponse({ status: 502 })) : of(loads)));
    const page = live.watch(load, 's1').subscribe((value) => seen.push(value));

    vi.advanceTimersByTime(3000);
    expect(seen).toEqual([2]);
    page.unsubscribe();
  });

  it('does not repeat a refused request, but still follows the changes', () => {
    let loads = 0;
    const load = () => defer(() => (++loads === 1 ? throwError(() => new HttpErrorResponse({ status: 404 })) : of(loads)));
    const seen: number[] = [];
    const page = live.watch(load, 's1').subscribe((value) => seen.push(value));

    vi.advanceTimersByTime(10_000);
    expect(loads).toBe(1);
    changed.next('s1');
    vi.advanceTimersByTime(250);
    expect(seen).toEqual([2]);
    page.unsubscribe();
  });
});
