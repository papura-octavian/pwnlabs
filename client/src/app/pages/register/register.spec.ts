import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Register } from './register';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ActivatedRoute, Router, convertToParamMap, provideRouter } from '@angular/router';

describe('Register', () => {
  let component: Register;
  let fixture: ComponentFixture<Register>;

  // Opens /register, or /invite/:token.
  async function open(token?: string): Promise<HttpTestingController> {
    await TestBed.configureTestingModule({
      imports: [Register],
      providers: [
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: ActivatedRoute, useValue: { snapshot: { paramMap: convertToParamMap(token ? { token } : {}) } } },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(Register);
    component = fixture.componentInstance;
    await fixture.whenStable();
    return TestBed.inject(HttpTestingController);
  }

  // A server where anybody may register.
  async function openForEverybody(): Promise<HttpTestingController> {
    const http = await open();
    http.expectOne('/api/v1/auth/options').flush({ canRegister: true, hasOwner: true });
    await fixture.whenStable();
    return http;
  }

  const text = () => fixture.nativeElement.textContent as string;

  it('should create', async () => {
    await openForEverybody();
    expect(component).toBeTruthy();
    expect(text()).toContain('Create a teacher account');
  });

  it('says what to do when the server is new, or wants an invitation', async () => {
    const http = await open();
    http.expectOne('/api/v1/auth/options').flush({ canRegister: false, hasOwner: false });
    await fixture.whenStable();
    expect(text()).toContain('Open the link that the installation showed');
    expect(fixture.nativeElement.querySelector('form')).toBeNull();
  });

  it('says when an invitation no longer works', async () => {
    const http = await open('h7kq-29xw');
    http.expectOne('/api/v1/auth/invitations/h7kq-29xw').flush({}, { status: 404, statusText: 'Not Found' });
    await fixture.whenStable();
    expect(text()).toContain('This invitation no longer works');
    expect(fixture.nativeElement.querySelector('form')).toBeNull();
  });

  it('creates the account of an invitation and signs in', async () => {
    const http = await open('h7kq-29xw');
    http.expectOne('/api/v1/auth/invitations/h7kq-29xw').flush({ isOwner: false, name: 'Radu Marin', from: 'Maria Ionescu' });
    await fixture.whenStable();
    expect(text()).toContain('Welcome, Radu Marin');
    expect(text()).toContain('Maria Ionescu invites you');

    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    fillForm('correct-horse', 'correct-horse');
    submit();
    const sent = http.expectOne('/api/v1/auth/register');
    expect(sent.request.body.invitation).toBe('h7kq-29xw');
    sent.flush({});
    http.expectOne('/api/v1/auth/login').flush({ accessToken: 'a.b.c', expiresAt: '' });
    expect(navigate).toHaveBeenCalledWith(['/']);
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
    const http = await openForEverybody();
    fillForm('correct-horse', 'correct-house');

    submit();
    await fixture.whenStable();

    expect(fixture.nativeElement.textContent).toContain("Passwords don't match.");
    http.expectNone('/api/v1/auth/register');
    http.verify();
  });

  it('asks to type the password again when the second field is empty', async () => {
    await openForEverybody();
    fillForm('correct-horse', '');

    submit();
    await fixture.whenStable();

    expect(fixture.nativeElement.textContent).toContain('Type your password again.');
  });

  it('sends only username, email and password when the passwords match', async () => {
    const http = await openForEverybody();
    fillForm('correct-horse', 'correct-horse');

    submit();
    const req = http.expectOne('/api/v1/auth/register');

    expect(req.request.body).toEqual({ username: 'alice', email: 'alice@example.com', password: 'correct-horse' });
    http.verify();
  });

  it('shows and hides each password with its eye button', async () => {
    await openForEverybody();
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
