import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { AuthOptions, AuthResponse, ChangePasswordRequest, Invitation, LoginRequest, RegisterRequest, StudentLoginRequest, UserResponse } from './auth.model';

@Injectable({ providedIn: 'root' })
export class AuthApi {
  private readonly http = inject(HttpClient);

  register(request: RegisterRequest): Observable<UserResponse> {
    return this.http.post<UserResponse>('/api/v1/auth/register', request);
  }

  login(request: LoginRequest): Observable<AuthResponse> {
    return this.http.post<AuthResponse>('/api/v1/auth/login', request);
  }

  studentLogin(request: StudentLoginRequest): Observable<AuthResponse> {
    return this.http.post<AuthResponse>('/api/v1/auth/student-login', request);
  }

  changePassword(request: ChangePasswordRequest): Observable<AuthResponse> {
    return this.http.post<AuthResponse>('/api/v1/auth/change-password', request);
  }

  getOptions(): Observable<AuthOptions> {
    return this.http.get<AuthOptions>('/api/v1/auth/options');
  }

  getInvitation(token: string): Observable<Invitation> {
    return this.http.get<Invitation>(`/api/v1/auth/invitations/${encodeURIComponent(token)}`);
  }

  refresh(): Observable<AuthResponse> {
    return this.http.post<AuthResponse>('/api/v1/auth/refresh', {});
  }

  logout(): Observable<void> {
    return this.http.post<void>('/api/v1/auth/logout', {});
  }
}
