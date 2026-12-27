import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { Router, provideRouter } from '@angular/router';
import { AuthStore } from './auth/auth-store';
import { fakeToken } from './auth/token-claims';
import { Places } from './places';

@Component({ template: '' })
class Page {}

describe('Places', () => {
  let places: Places;
  let router: Router;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideRouter([{ path: '**', component: Page }]), provideHttpClient(), provideHttpClientTesting()],
    });
    TestBed.inject(AuthStore).setToken(fakeToken({ username: 'ana', role: 'Student' }));
    window.scrollTo = vi.fn() as never;
    places = TestBed.inject(Places);
    router = TestBed.inject(Router);
  });

  it('leads back to the last page of a section, and to its start from inside it', async () => {
    expect(places.link('/my-sessions')).toBe('/my-sessions');

    await router.navigateByUrl('/my-sessions/s1/rooms/guestbook');
    expect(places.isIn('/my-sessions')).toBe(true);
    expect(places.link('/my-sessions')).toBe('/my-sessions');

    await router.navigateByUrl('/labs');
    expect(places.isIn('/my-sessions')).toBe(false);
    expect(places.link('/my-sessions')).toBe('/my-sessions/s1/rooms/guestbook');
  });

  it('leads back to the list of a section, with its filter', async () => {
    expect(places.list('/rooms')).toBe('/rooms');
    await router.navigateByUrl('/rooms?q=web&page=2');
    await router.navigateByUrl('/rooms/guestbook');
    expect(places.list('/rooms')).toBe('/rooms?q=web&page=2');
  });

  it('goes back to where the page was scrolled', async () => {
    await router.navigateByUrl('/my-sessions/s1');
    Object.defineProperty(window, 'scrollY', { value: 900, configurable: true });
    await router.navigateByUrl('/my-sessions/s1/rooms/guestbook');
    await new Promise((done) => setTimeout(done, 10));
    expect(window.scrollTo).toHaveBeenLastCalledWith({ top: 0 });

    await router.navigateByUrl('/my-sessions/s1');
    await new Promise((done) => setTimeout(done, 10));
    expect(window.scrollTo).toHaveBeenLastCalledWith({ top: 900 });
  });

  it('forgets everything at logout', async () => {
    await router.navigateByUrl('/my-sessions/s1');
    await router.navigateByUrl('/login');
    TestBed.inject(AuthStore).clear();
    TestBed.tick();
    expect(places.link('/my-sessions')).toBe('/my-sessions');
  });
});
