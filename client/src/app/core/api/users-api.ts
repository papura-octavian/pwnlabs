import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { CurrentUser } from './auth.model';
import { RoomProgress } from './room.model';

@Injectable({ providedIn: 'root' })
export class UsersApi {
  private readonly http = inject(HttpClient);

  getMe(): Observable<CurrentUser> {
    return this.http.get<CurrentUser>('/api/v1/users/me');
  }

  getMySolves(): Observable<string[]> {
    return this.http.get<string[]>('/api/v1/users/me/solves');
  }

  getMyRoomProgress(slug: string): Observable<RoomProgress> {
    return this.http.get<RoomProgress>(`/api/v1/users/me/rooms/${slug}/progress`);
  }
}
