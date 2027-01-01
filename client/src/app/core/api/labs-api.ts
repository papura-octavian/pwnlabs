import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { Lab, SubmitFlagResponse } from './lab.model';

@Injectable({ providedIn: 'root' })
export class LabsApi {
  private readonly http = inject(HttpClient);

  start(roomSlug: string, sessionId: string | null = null): Observable<Lab> {
    return this.http.post<Lab>('/api/v1/labs', { roomSlug, sessionId });
  }

  // Null: no classmate is waiting yet. Ask again every few seconds to keep the place in the queue.
  joinDuel(roomSlug: string, sessionId: string): Observable<Lab | null> {
    return this.http.post<Lab | null>('/api/v1/labs/duel', { roomSlug, sessionId });
  }

  leaveDuelQueue(): Observable<void> {
    return this.http.delete<void>('/api/v1/labs/duel');
  }

  getMine(): Observable<Lab[]> {
    return this.http.get<Lab[]>('/api/v1/labs');
  }

  stop(labId: string): Observable<void> {
    return this.http.delete<void>(`/api/v1/labs/${labId}`);
  }

  // More time for a lab of the user, as long as its extension allows.
  extend(labId: string): Observable<Lab> {
    return this.http.post<Lab>(`/api/v1/labs/${labId}/extend`, {});
  }

  submitFlag(labId: string, flag: string): Observable<SubmitFlagResponse> {
    return this.http.post<SubmitFlagResponse>(`/api/v1/labs/${labId}/flag`, { flag });
  }
}
