import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { App } from './app';
import { Router, provideRouter } from '@angular/router';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { AuthStore } from './core/auth/auth-store';
import { fakeToken } from './core/auth/token-claims';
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
        provideRouter([{ path: 'normal', component: Page }, { path: 'kali', component: Page, data: { bare: true } }]),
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

  it('shows the user name in the sidebar when logged in', async () => {
    TestBed.inject(AuthStore).setToken(fakeToken({ username: 'alice', role: 'Teacher' }));
    const fixture = TestBed.createComponent(App);
    await fixture.whenStable();

    expect(fixture.nativeElement.querySelector('.user .name').textContent).toContain('alice');
  });

  it('shows only the page on a route marked as bare', async () => {
    const fixture = TestBed.createComponent(App);
    const router = TestBed.inject(Router);

    await router.navigateByUrl('/kali');
    await fixture.whenStable();
    expect(fixture.nativeElement.querySelector('.sidebar')).toBeNull();
    expect(fixture.nativeElement.textContent.trim()).toBe('page');

    await router.navigateByUrl('/normal');
    await fixture.whenStable();
    expect(fixture.nativeElement.querySelector('.sidebar')).not.toBeNull();
  });

  it('collapses the sidebar and remembers it', async () => {
    localStorage.setItem('pwnlabs-sidebar', 'expanded');
    const fixture = TestBed.createComponent(App);
    await fixture.whenStable();

    fixture.nativeElement.querySelector('.brand-row button').click();
    await fixture.whenStable();

    expect(fixture.nativeElement.querySelector('.shell').classList).toContain('collapsed');
    expect(localStorage.getItem('pwnlabs-sidebar')).toBe('collapsed');
  });
});
