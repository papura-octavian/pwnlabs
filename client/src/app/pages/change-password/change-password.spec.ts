import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { ChangePassword } from './change-password';

describe('ChangePassword', () => {
  let fixture: ComponentFixture<ChangePassword>;
  let element: HTMLElement;
  let http: HttpTestingController;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [ChangePassword],
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()],
    }).compileComponents();

    fixture = TestBed.createComponent(ChangePassword);
    element = fixture.nativeElement;
    http = TestBed.inject(HttpTestingController);
    await fixture.whenStable();
  });

  function type(selector: string, value: string): void {
    const input = element.querySelector<HTMLInputElement>(selector)!;
    input.value = value;
    input.dispatchEvent(new Event('input'));
  }

  async function submit(newPassword: string, confirmPassword: string): Promise<void> {
    type('#current', 'given-by-teacher');
    type('#new', newPassword);
    type('#confirm', confirmPassword);
    element.querySelector('form')!.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
  }

  it('does not send the form when the new passwords differ', async () => {
    await submit('correct-horse', 'correct-house');

    expect(element.textContent).toContain("Passwords don't match.");
    http.verify();
  });

  it('asks to type the new password again when the last field is empty', async () => {
    await submit('correct-horse', '');

    expect(element.textContent).toContain('Type the new password again.');
    http.verify();
  });

  it('sends only the current and the new password', async () => {
    await submit('correct-horse', 'correct-horse');

    const request = http.expectOne((r) => r.url.includes('/auth/'));
    expect(request.request.body).toEqual({ currentPassword: 'given-by-teacher', newPassword: 'correct-horse' });
  });

  it('shows one password at a time with its eye button', async () => {
    const [, showNew] = element.querySelectorAll<HTMLButtonElement>('.reveal');
    showNew.click();
    await fixture.whenStable();

    expect(element.querySelector<HTMLInputElement>('#new')!.type).toBe('text');
    expect(element.querySelector<HTMLInputElement>('#confirm')!.type).toBe('password');
    expect(showNew.getAttribute('aria-label')).toBe('Hide password');
  });
});
