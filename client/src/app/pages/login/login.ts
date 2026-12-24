import { Component, computed, inject, signal } from '@angular/core';
import { NgTemplateOutlet } from '@angular/common';
import { toSignal } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { HttpErrorResponse } from '@angular/common/http';
import { Router, RouterLink } from '@angular/router';
import { catchError, of, tap } from 'rxjs';
import { AuthApi } from '../../core/api/auth-api';
import { AuthStore } from '../../core/auth/auth-store';
import { Role } from '../../core/auth/token-claims';
import { AuthPage } from '../../shared/auth-page/auth-page';
import { PasswordField } from '../../shared/password-field/password-field';

const ROLE_STORAGE_KEY = 'pwnlabs-login-role';

@Component({
  imports: [ReactiveFormsModule, RouterLink, NgTemplateOutlet, AuthPage, PasswordField],
  selector: 'app-login',
  styleUrl: './login.scss',
  templateUrl: './login.html',
})
export class Login {
  private readonly fb = inject(NonNullableFormBuilder);
  private readonly authApi = inject(AuthApi);
  private readonly authStore = inject(AuthStore);
  private readonly router = inject(Router);

  // The form this device used last; most devices are used by students.
  protected readonly role = signal<Role>(localStorage.getItem(ROLE_STORAGE_KEY) === 'Teacher' ? 'Teacher' : 'Student');
  protected readonly submitting = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  private readonly options = toSignal(this.authApi.getOptions().pipe(
    // Nobody can log in before there is an owner. That page says what to do.
    tap(({ hasOwner }) => hasOwner || this.router.navigate(['/register'])),
    catchError(() => of(null)),
  ));
  protected readonly canRegister = computed(() => this.options()?.canRegister ?? false);

  protected readonly teacherForm = this.fb.group({
    email: ['', [Validators.required, Validators.maxLength(254), Validators.email]],
    password: ['', [Validators.required, Validators.maxLength(128)]],
  });

  protected readonly studentForm = this.fb.group({
    classCode: ['', [Validators.required, Validators.maxLength(10)]],
    username: ['', [Validators.required, Validators.maxLength(40)]],
    password: ['', [Validators.required, Validators.maxLength(128)]],
  });

  protected choose(role: Role): void {
    this.role.set(role);
    this.errorMessage.set(null);
  }

  // "k7x9qm" becomes "K7X-9QM" while it is typed.
  protected writeCode(text: string): void {
    const letters = text.toUpperCase().replace(/[^A-Z0-9]/g, '');
    this.studentForm.controls.classCode.setValue(letters.length > 3 ? `${letters.slice(0, 3)}-${letters.slice(3)}` : letters);
    this.errorMessage.set(null);
  }

  protected submit(): void {
    const teacher = this.role() === 'Teacher';
    const form = teacher ? this.teacherForm : this.studentForm;
    if (form.invalid) {
      form.markAllAsTouched();
      return;
    }

    this.submitting.set(true);
    this.errorMessage.set(null);

    const request = teacher
      ? this.authApi.login(this.teacherForm.getRawValue())
      : this.authApi.studentLogin(this.studentForm.getRawValue());

    request.subscribe({
      next: (response) => {
        localStorage.setItem(ROLE_STORAGE_KEY, this.role());
        this.authStore.setToken(response.accessToken);
        this.router.navigate(['/']);
      },
      error: (err: HttpErrorResponse) => {
        this.submitting.set(false);
        this.errorMessage.set(
          err.status === 401 || err.status === 429
            ? (err.error?.detail ?? 'The sign-in details are not correct.')
            : 'Something went wrong. Please try again.',
        );
      },
    });
  }
}
