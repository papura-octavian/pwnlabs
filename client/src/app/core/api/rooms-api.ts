import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { Room, RoomModels, Server } from './room.model';

@Injectable({ providedIn: 'root' })
export class RoomsApi {
  private readonly http = inject(HttpClient);

  getAll(): Observable<Room[]> {
    return this.http.get<Room[]>('/api/v1/rooms');
  }

  getBySlug(slug: string): Observable<Room> {
    return this.http.get<Room>(`/api/v1/rooms/${slug}`)
  }

  getModel(slug: string): Observable<RoomModels> {
    return this.http.get<RoomModels>(`/api/v1/rooms/${slug}/model`);
  }

  // The server tries the model first; "anyway" uses one that failed.
  changeModel(slug: string, model: string, withKey: boolean, anyway: boolean): Observable<void> {
    return this.http.put<void>(`/api/v1/rooms/${slug}/model`, { model, withKey, anyway });
  }

  // Keeps the old model after a test that failed.
  keepModel(slug: string): Observable<void> {
    return this.http.delete<void>(`/api/v1/rooms/${slug}/model/test`);
  }

  getServer(): Observable<Server> {
    return this.http.get<Server>('/api/v1/server');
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
