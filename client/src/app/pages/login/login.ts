import { Component, inject, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AuthApi } from '../../core/api/auth-api';
import { AuthStore } from '../../core/auth/auth-store';
import { Router, RouterLink } from '@angular/router';
import { HttpErrorResponse } from '@angular/common/http';

@Component({
  imports: [ReactiveFormsModule, RouterLink],
  selector: 'app-login',
  styleUrl: './login.scss',
  templateUrl: './login.html',
})
export class Login {
  private readonly fb = inject(NonNullableFormBuilder);
  private readonly authApi = inject(AuthApi);
  private readonly authStore = inject(AuthStore);
  private readonly router = inject(Router);

  protected readonly submitting = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  

  protected readonly form = this.fb.group({
    email: ['', [
      Validators.required,
      Validators.maxLength(254),
      Validators.email,
    ]],
    password: ['', [
      Validators.required,
      Validators.maxLength(128),
    ]],
  });

  protected submit(): void {
    if(this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    this.submitting.set(true);
    this.errorMessage.set(null);

    this.authApi.login(this.form.getRawValue()).subscribe({
      next: (response) => {
        this.authStore.setToken(response.accessToken);
        this.router.navigate(['/rooms']);
      },
      error: (err: HttpErrorResponse) => {
        this.submitting.set(false);

        if (err.status === 401) {
          this.errorMessage.set('Invalid email or password.');
        } else if (err.status === 429) {
          this.errorMessage.set(err.error?.detail ?? 'Too many attempts. Wait a minute and try again.');
        } else {
          this.errorMessage.set('Something went wrong. Please try again.');
        }
      },
    });
  }
}
