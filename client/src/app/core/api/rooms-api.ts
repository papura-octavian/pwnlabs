import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { Room } from './room.model';

@Injectable({ providedIn: 'root' })
export class RoomsApi {
  private readonly http = inject(HttpClient);

  getAll(): Observable<Room[]> {
    return this.http.get<Room[]>('/api/v1/rooms');
  }

  getBySlug(slug: string): Observable<Room> {
    return this.http.get<Room>(`/api/v1/rooms/${slug}`)
  }

  // The slugs of the rooms the teacher gave a star.
  getStarred(): Observable<string[]> {
    return this.http.get<string[]>('/api/v1/rooms/starred');
  }

  setStar(slug: string, starred: boolean): Observable<void> {
    const url = `/api/v1/rooms/${slug}/star`;
    return starred ? this.http.put<void>(url, null) : this.http.delete<void>(url);
  }
}
