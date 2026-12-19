import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Register } from './register';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';

describe('Register', () => {
  let component: Register;
  let fixture: ComponentFixture<Register>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [Register],
      providers: [
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(Register);
    component = fixture.componentInstance;
    await fixture.whenStable();
  });

  it('should create', () => {
    expect(component).toBeTruthy();
  });

  // Types into an input the way a user would, so the form control gets the value.
  function type(selector: string, value: string): void {
    const input = fixture.nativeElement.querySelector(selector) as HTMLInputElement;
    input.value = value;
    input.dispatchEvent(new Event('input'));
    input.dispatchEvent(new Event('blur'));
  }

  function fillForm(password: string, confirmPassword: string): void {
    type('#username', 'alice');
    type('#email', 'alice@example.com');
    type('#password', password);
    type('#confirmPassword', confirmPassword);
  }

  function submit(): void {
    fixture.nativeElement.querySelector('form').dispatchEvent(new Event('submit'));
  }

  it('does not send the form when the two passwords differ', async () => {
    const http = TestBed.inject(HttpTestingController);
    fillForm('correct-horse', 'correct-house');

    submit();
    await fixture.whenStable();

    expect(fixture.nativeElement.textContent).toContain("Passwords don't match.");
    http.expectNone('/api/v1/auth/register');
    http.verify();
  });

  it('asks to type the password again when the second field is empty', async () => {
    fillForm('correct-horse', '');

    submit();
    await fixture.whenStable();

    expect(fixture.nativeElement.textContent).toContain('Type your password again.');
  });

  it('sends only username, email and password when the passwords match', async () => {
    const http = TestBed.inject(HttpTestingController);
    fillForm('correct-horse', 'correct-horse');

    submit();
    const req = http.expectOne('/api/v1/auth/register');

    expect(req.request.body).toEqual({ username: 'alice', email: 'alice@example.com', password: 'correct-horse' });
    http.verify();
  });

  it('shows and hides each password with its eye button', async () => {
    const element: HTMLElement = fixture.nativeElement;
    const password = element.querySelector<HTMLInputElement>('#password')!;
    const confirm = element.querySelector<HTMLInputElement>('#confirmPassword')!;
    const [showPassword, showConfirm] = element.querySelectorAll<HTMLButtonElement>('.reveal');

    expect(password.type).toBe('password');
    expect(showPassword.getAttribute('aria-label')).toBe('Show password');

    showPassword.click();
    await fixture.whenStable();
    expect(password.type).toBe('text');
    expect(confirm.type).toBe('password');
    expect(showPassword.getAttribute('aria-label')).toBe('Hide password');

    showConfirm.click();
    showPassword.click();
    await fixture.whenStable();
    expect(password.type).toBe('password');
    expect(confirm.type).toBe('text');
  });
});
