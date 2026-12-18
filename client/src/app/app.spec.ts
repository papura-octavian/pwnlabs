import { TestBed } from '@angular/core/testing';
import { App } from './app';
import { provideRouter } from '@angular/router';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { AuthStore } from './core/auth/auth-store';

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
    TestBed.inject(AuthStore).setToken('token');
    const fixture = TestBed.createComponent(App);
    await fixture.whenStable();

    TestBed.inject(HttpTestingController).expectOne('/api/v1/users/me')
      .flush({ id: '1', username: 'alice', email: 'alice@example.com', role: 'Player' });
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
