import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { App } from './app';
import { Router, provideRouter } from '@angular/router';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { AuthStore } from './core/auth/auth-store';
import { fakeToken } from './core/auth/token-claims';
import { RunningLabs } from './core/running-labs';
import { LiveSessions } from './core/live/live-sessions';
import { EMPTY } from 'rxjs';

@Component({ template: 'page' })
class Page {}

describe('App', () => {
  beforeEach(async () => {
    localStorage.clear();
    await TestBed.configureTestingModule({
      imports: [App],
      providers: [
        provideRouter([{ path: 'normal', component: Page }, { path: 'store', component: Page }, { path: 'kali', component: Page, data: { bare: true } }]),
        provideHttpClient(),
        provideHttpClientTesting(),
        // Jsdom has no server to connect to.
        { provide: LiveSessions, useValue: { messages: EMPTY } },
      ],
    })
      .compileComponents();
  });

  afterEach(() => localStorage.clear());

  it('should create the app', () => {
    const fixture = TestBed.createComponent(App);
    const app = fixture.componentInstance;
    expect(app).toBeTruthy();
  });

  async function show(role?: 'Teacher' | 'Student') {
    if (role) {
      TestBed.inject(AuthStore).setToken(fakeToken({ sub: 'u1', username: 'alice', role }));
    }
    const fixture = TestBed.createComponent(App);
    await fixture.whenStable();
    return fixture;
  }

  const links = (element: HTMLElement) => [...element.querySelectorAll('nav a')].map((a) => a.textContent?.trim());

  it('has the pages of a teacher, or only those of a student', async () => {
    expect(links((await show('Teacher')).nativeElement)).toEqual(['Sessions', 'Groups', 'Rooms', 'Store', 'My labs', 'Server', 'Guide']);
    TestBed.inject(AuthStore).setToken(fakeToken({ sub: 'u2', username: 'bob', role: 'Student' }));
    expect(links((await show()).nativeElement)).toEqual(['Sessions', 'My labs']);
  });

  it('goes back to a section with the words that were searched there', async () => {
    const fixture = await show('Teacher');
    const router = TestBed.inject(Router);
    await router.navigateByUrl('/store?q=after');
    await router.navigateByUrl('/normal');
    await fixture.whenStable();

    const store = [...fixture.nativeElement.querySelectorAll('nav a')].find((a) => a.textContent.trim() === 'Store');
    expect(store.getAttribute('href')).toBe('/store?q=after');
  });

  it('opens the menu of the account under its name, and closes it with Escape', async () => {
    const fixture = await show('Teacher');
    const name: HTMLButtonElement = fixture.nativeElement.querySelector('.account .name');
    expect(name.textContent).toContain('alice');

    name.click();
    await fixture.whenStable();
    expect(fixture.nativeElement.querySelector('.menu').textContent).toContain('Change password');
    expect(fixture.nativeElement.querySelector('.menu a').textContent).toBe('AI for your rooms');

    name.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
    await fixture.whenStable();
    expect(fixture.nativeElement.querySelector('.menu')).toBeNull();
  });

  it('opens the whole bar from one button on a narrow screen, and closes it when a page opens', async () => {
    const fixture = await show('Teacher');
    const bar: HTMLElement = fixture.nativeElement.querySelector('.top-bar');
    const button: HTMLButtonElement = bar.querySelector('.site-menu-btn')!;
    expect(button.textContent).toBe('Menu');

    button.click();
    await fixture.whenStable();
    expect(bar.classList).toContain('open');
    expect(button.textContent).toBe('Close');

    await TestBed.inject(Router).navigateByUrl('/normal');
    await fixture.whenStable();
    expect(bar.classList).not.toContain('open');
  });

  it('shows the lab that runs, with its time, on every page', async () => {
    const fixture = await show('Student');
    const expiresAt = new Date(Date.now() + 40.9 * 60_000).toISOString();
    TestBed.inject(RunningLabs).show([
      { id: 'l1', url: '', status: 'Running', roomSlug: 'cold-trail', roomTitle: 'Cold Trail', sessionId: 's1', createdAt: '', expiresAt },
    ]);
    await fixture.whenStable();

    const link: HTMLAnchorElement = fixture.nativeElement.querySelector('.running');
    expect(link.textContent?.trim()).toBe('Cold Trail, 41 min');
    expect(link.getAttribute('href')).toBe('/my-sessions/s1/rooms/cold-trail');

    TestBed.inject(AuthStore).clear();
    await fixture.whenStable();
    expect(fixture.nativeElement.querySelector('.running')).toBeNull();
  });

  it('shows only the page on a route marked as bare', async () => {
    const fixture = TestBed.createComponent(App);
    const router = TestBed.inject(Router);

    await router.navigateByUrl('/kali');
    await fixture.whenStable();
    expect(fixture.nativeElement.querySelector('.top-bar')).toBeNull();
    expect(fixture.nativeElement.textContent.trim()).toBe('page');

    await router.navigateByUrl('/normal');
    await fixture.whenStable();
    expect(fixture.nativeElement.querySelector('.top-bar')).not.toBeNull();
  });
});
