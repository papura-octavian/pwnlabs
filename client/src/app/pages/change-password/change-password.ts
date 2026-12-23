import { Component, inject, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { HttpErrorResponse } from '@angular/common/http';
import { Router, RouterLink } from '@angular/router';
import { AuthApi } from '../../core/api/auth-api';
import { AuthStore } from '../../core/auth/auth-store';
import { AuthPage } from '../../shared/auth-page/auth-page';
import { PasswordField } from '../../shared/password-field/password-field';
import { passwordsMatch } from '../../shared/password-field/passwords-match';

@Component({
  imports: [ReactiveFormsModule, RouterLink, AuthPage, PasswordField],
  selector: 'app-change-password',
  templateUrl: './change-password.html',
})
export class ChangePassword {
  private readonly authApi = inject(AuthApi);
  private readonly router = inject(Router);
  protected readonly authStore = inject(AuthStore);

  protected readonly submitting = signal(false);
  protected readonly errorMessage = signal<string | null>(null);

  protected readonly form = inject(NonNullableFormBuilder).group({
    currentPassword: ['', [Validators.required, Validators.maxLength(128)]],
    newPassword: ['', [Validators.required, Validators.minLength(8), Validators.maxLength(128)]],
    confirmPassword: ['', Validators.required],
  }, { validators: passwordsMatch('newPassword', 'confirmPassword') });

  // Shown only once the user has left the last field.
  protected get confirmError(): string | null {
    const confirm = this.form.controls.confirmPassword;
    if (!confirm.touched) {
      return null;
    }
    if (confirm.hasError('required')) {
      return 'Type the new password again.';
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
    const { currentPassword, newPassword } = this.form.getRawValue();
    this.authApi.changePassword({ currentPassword, newPassword }).subscribe({
      next: (response) => {
        this.authStore.setToken(response.accessToken);
        this.router.navigate(['/']);
      },
      error: (err: HttpErrorResponse) => {
        this.submitting.set(false);
        this.errorMessage.set(err.error?.detail ?? 'Could not change the password. Please try again.');
      },
    });
  }
}
