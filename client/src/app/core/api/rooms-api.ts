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

}