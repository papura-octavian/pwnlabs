import { Component, inject, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { HttpErrorResponse } from '@angular/common/http';
import { Router } from '@angular/router';
import { AuthApi } from '../../core/api/auth-api';
import { AuthStore } from '../../core/auth/auth-store';

@Component({
  imports: [ReactiveFormsModule],
  selector: 'app-change-password',
  styleUrl: '../login/login.scss',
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
  });

  protected submit(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    this.submitting.set(true);
    this.errorMessage.set(null);
    this.authApi.changePassword(this.form.getRawValue()).subscribe({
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
