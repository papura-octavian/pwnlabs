import { TestBed } from '@angular/core/testing';
import { App } from './app';
import { provideRouter } from '@angular/router';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { AuthStore } from './core/auth/auth-store';
import { fakeToken } from './core/auth/token-claims';

describe('App', () => {
  beforeEach(async () => {
    localStorage.clear();
    await TestBed.configureTestingModule({
      imports: [App],
      providers: [
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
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
