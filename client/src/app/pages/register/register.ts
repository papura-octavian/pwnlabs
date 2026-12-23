import { Component, inject, signal } from '@angular/core';
import { AbstractControl, NonNullableFormBuilder, ReactiveFormsModule, ValidationErrors, Validators } from '@angular/forms';
import { HttpErrorResponse } from '@angular/common/http';
import { AuthApi } from '../../core/api/auth-api';
import { Router, RouterLink } from '@angular/router';
import { Icon } from '../../shared/icon/icon';

// Form-level check: the two password fields must hold the same text.
// It runs on the whole group because it needs both values at once.
function passwordsMatch(group: AbstractControl): ValidationErrors | null {
  const password = group.get('password')?.value;
  const confirmPassword = group.get('confirmPassword')?.value;
  return password === confirmPassword ? null : { passwordMismatch: true };
}

@Component({
  imports: [ReactiveFormsModule, RouterLink, Icon],
  selector: 'app-register',
  styleUrl: './register.scss',
  templateUrl: './register.html',
})
export class Register {
  private readonly fb = inject(NonNullableFormBuilder);
  private readonly authApi = inject(AuthApi);
  private readonly router = inject(Router);

  protected readonly submitting = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  // Whether each password field shows its text (the eye buttons).
  protected readonly showPassword = signal(false);
  protected readonly showConfirmPassword = signal(false);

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
  }, { validators: passwordsMatch });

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

    // The second password only exists in the form: the server gets username, email and password.
    const { confirmPassword: _, ...request } = this.form.getRawValue();

    this.authApi.register(request).subscribe({
      next: () => {
        this.submitting.set(false);
        this.router.navigate(['/login']);
      },
      error: (err: HttpErrorResponse) => {
        // console.error(err);
        this.submitting.set(false);

        if (err.status === 409) {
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
