import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable, map } from 'rxjs';
import { AiKey, NewAiKey, TeacherAi } from './ai.model';

@Injectable({ providedIn: 'root' })
export class AiApi {
  private readonly http = inject(HttpClient);
  private readonly url = '/api/v1/ai';

  get(): Observable<TeacherAi> {
    return this.http.get<TeacherAi>(this.url);
  }

  // The models a key can use. Nothing is saved.
  check(key: AiKey): Observable<string[]> {
    return this.http.post<{ models: string[] }>(`${this.url}/key/check`, key).pipe(map(({ models }) => models));
  }

  save(key: NewAiKey): Observable<void> {
    return this.http.put<void>(`${this.url}/key`, key);
  }

  // The rooms go back to the models of the server.
  remove(): Observable<void> {
    return this.http.delete<void>(`${this.url}/key`);
  }

  useServer(): Observable<void> {
    return this.http.post<void>(`${this.url}/use-server`, {});
  }
}
