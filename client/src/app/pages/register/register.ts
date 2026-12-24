import { Component, computed, inject, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { HttpErrorResponse } from '@angular/common/http';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { switchMap } from 'rxjs';
import { AuthApi } from '../../core/api/auth-api';
import { Invitation } from '../../core/api/auth.model';
import { AuthStore } from '../../core/auth/auth-store';
import { AuthPage } from '../../shared/auth-page/auth-page';
import { PasswordField } from '../../shared/password-field/password-field';
import { passwordsMatch } from '../../shared/password-field/passwords-match';

// Why there is no form: the link is used or old, the installation has no owner yet, or the server wants an invitation.
type Stop = 'old' | 'new' | 'closed' | 'failed';

const STOPS: Record<Stop, { title: string; text: string }> = {
  old: { title: 'This invitation no longer works', text: 'It was already used, or it is too old. Ask the owner of the server for a new link.' },
  new: { title: 'pwnlabs is almost ready', text: 'It has no owner yet. Open the link that the installation showed on the server.' },
  closed: { title: 'You need an invitation', text: 'Teachers join this server with a link from its owner. Ask them for one.' },
  failed: { title: 'The server does not answer', text: 'Wait a minute and reload the page.' },
};

// A new teacher account: with an invitation, or without one where the server is open for everybody.
@Component({
  imports: [ReactiveFormsModule, RouterLink, PasswordField, AuthPage],
  selector: 'app-register',
  templateUrl: './register.html',
})
export class Register {
  private readonly fb = inject(NonNullableFormBuilder);
  private readonly authApi = inject(AuthApi);
  private readonly authStore = inject(AuthStore);
  private readonly router = inject(Router);
  private readonly token = inject(ActivatedRoute).snapshot.paramMap.get('token');

  protected readonly ready = signal(false);
  protected readonly invitation = signal<Invitation | null>(null);
  private readonly stopped = signal<Stop | null>(null);
  protected readonly stop = computed(() => (this.stopped() ? STOPS[this.stopped()!] : null));
  protected readonly title = computed(() => {
    const invitation = this.invitation();
    if (!invitation) {
      return 'Create a teacher account';
    }
    return invitation.isOwner ? 'Create the owner account' : `Welcome, ${invitation.name}`;
  });

  protected readonly submitting = signal(false);
  protected readonly errorMessage = signal<string | null>(null);

  protected readonly form = this.fb.group({
    username: ['', [
      Validators.required,
      Validators.minLength(3),
      Validators.maxLength(16),
      Validators.pattern(/^[a-zA-Z0-9_-]+$/),
    ]],
    email: ['', [
      Validators.required,
      Validators.maxLength(254),
      Validators.email,
    ]],
    password: ['', [
      Validators.required,
      Validators.maxLength(128),
      Validators.minLength(8),
    ]],
    confirmPassword: ['', Validators.required],
  }, { validators: passwordsMatch('password', 'confirmPassword') });

  constructor() {
    if (this.token) {
      this.authApi.getInvitation(this.token).subscribe({
        next: (invitation) => {
          this.invitation.set(invitation);
          this.ready.set(true);
        },
        error: (err: HttpErrorResponse) => this.stopped.set(err.status === 404 ? 'old' : 'failed'),
      });
    } else {
      this.authApi.getOptions().subscribe({
        next: ({ canRegister, hasOwner }) => (canRegister ? this.ready.set(true) : this.stopped.set(hasOwner ? 'closed' : 'new')),
        error: () => this.stopped.set('failed'),
      });
    }
  }

  // Show "Passwords don't match." only once the user has left the second field.
  protected get confirmError(): string | null {
    const confirm = this.form.controls.confirmPassword;
    if (!confirm.touched) {
      return null;
    }
    if (confirm.hasError('required')) {
      return 'Type your password again.';
    }
    return this.form.hasError('passwordMismatch') ? "Passwords don't match." : null;
  }

  protected submit(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    this.submitting.set(true);
    this.errorMessage.set(null);

    // The second password only exists in the form.
    const { confirmPassword: _, ...account } = this.form.getRawValue();
    const request = this.token ? { ...account, invitation: this.token } : account;

    this.authApi.register(request).pipe(switchMap(() => this.authApi.login({ email: account.email, password: account.password }))).subscribe({
      next: (response) => {
        this.authStore.setToken(response.accessToken);
        this.router.navigate(['/']);
      },
      error: (err: HttpErrorResponse) => {
        this.submitting.set(false);

        if (err.status === 403) {
          this.ready.set(false);
          this.stopped.set(this.token ? 'old' : 'closed');
        } else if (err.status === 409) {
          this.errorMessage.set(err.error?.detail ?? 'Username or email already in use.');
        } else if (err.status === 429) {
          this.errorMessage.set(err.error?.detail ?? 'Too many attempts. Wait a minute and try again.');
        } else {
          this.errorMessage.set('Something went wrong. Please try again.');
        }
      },
    });
  }

}
