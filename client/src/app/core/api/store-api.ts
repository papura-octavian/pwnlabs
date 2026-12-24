import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable, concatMap, from, map, reduce } from 'rxjs';
import { InstallResult, StoreList, StoreRoomDetail } from './store.model';

// The most rooms the server takes in one request.
const AT_ONCE = 100;

@Injectable({ providedIn: 'root' })
export class StoreApi {
  private readonly http = inject(HttpClient);
  private readonly url = '/api/v1/store';

  getAll(): Observable<StoreList> {
    return this.http.get<StoreList>(this.url);
  }

  // Asks the server to read the list again from its source.
  check(): Observable<StoreList> {
    return this.http.post<StoreList>(`${this.url}/check`, {});
  }

  getRoom(slug: string): Observable<StoreRoomDetail> {
    return this.http.get<StoreRoomDetail>(`${this.url}/${slug}`);
  }

  // Installs rooms, or updates them. Answers with the first reason a room could not be installed, or null.
  install(slugs: string[]): Observable<string | null> {
    const parts = Array.from({ length: Math.ceil(slugs.length / AT_ONCE) }, (_, i) => slugs.slice(i * AT_ONCE, (i + 1) * AT_ONCE));
    return from(parts).pipe(
      concatMap((part) => this.http.post<InstallResult[]>(`${this.url}/install`, { slugs: part })),
      reduce((all, part) => [...all, ...part], [] as InstallResult[]),
      map((results) => results.find((result) => result.error)?.error ?? null),
    );
  }

  remove(slug: string): Observable<void> {
    return this.http.delete<void>(`${this.url}/${slug}`);
  }
}
