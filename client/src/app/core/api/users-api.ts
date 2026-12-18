import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';

@Injectable({ providedIn: 'root' })
export class UsersApi {
  private readonly http = inject(HttpClient);

  getMySolves(): Observable<string[]> {
    return this.http.get<string[]>('/api/v1/users/me/solves');
  }
}
