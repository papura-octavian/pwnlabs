import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { MyRoom, StoreRoom } from './my-room.model';

@Injectable({ providedIn: 'root' })
export class MyRoomsApi {
  private readonly http = inject(HttpClient);
  private readonly url = '/api/v1/my-rooms';

  getAll(): Observable<MyRoom[]> {
    return this.http.get<MyRoom[]>(this.url);
  }

  getTemplate(): Observable<Blob> {
    return this.http.get(`${this.url}/template`, { responseType: 'blob' });
  }

  // With a slug, the file replaces that room.
  upload(file: File, slug?: string): Observable<MyRoom> {
    const body = new FormData();
    body.append('file', file);
    return slug ? this.http.put<MyRoom>(`${this.url}/${slug}`, body) : this.http.post<MyRoom>(this.url, body);
  }

  testAgain(slug: string): Observable<void> {
    return this.http.post<void>(`${this.url}/${slug}/test`, {});
  }

  delete(slug: string): Observable<void> {
    return this.http.delete<void>(`${this.url}/${slug}`);
  }

  getStore(): Observable<StoreRoom[]> {
    return this.http.get<StoreRoom[]>(`${this.url}/store`);
  }

  install(slug: string): Observable<MyRoom> {
    return this.http.post<MyRoom>(`${this.url}/store/${slug}`, {});
  }
}
