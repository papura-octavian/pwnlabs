import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import {
  LogEntry, ServerCheck, SessionBoard, SessionRequest, SessionSummary, StudentSession, StudentSessionRoom,
} from './session.model';

@Injectable({ providedIn: 'root' })
export class SessionsApi {
  private readonly http = inject(HttpClient);
  private readonly url = '/api/v1/sessions';
  private readonly myUrl = '/api/v1/my-sessions';

  // ---- Teacher ----
  getAll(): Observable<SessionSummary[]> {
    return this.http.get<SessionSummary[]>(this.url);
  }

  create(request: SessionRequest): Observable<SessionSummary> {
    return this.http.post<SessionSummary>(this.url, request);
  }

  getBoard(id: string): Observable<SessionBoard> {
    return this.http.get<SessionBoard>(`${this.url}/${id}`);
  }

  getLog(id: string, studentId: string): Observable<LogEntry[]> {
    return this.http.get<LogEntry[]>(`${this.url}/${id}/students/${studentId}/log`);
  }

  checkServer(id: string): Observable<ServerCheck> {
    return this.http.get<ServerCheck>(`${this.url}/${id}/check`);
  }

  change(id: string, action: 'open' | 'pause' | 'resume' | 'close'): Observable<void> {
    return this.http.post<void>(`${this.url}/${id}/${action}`, {});
  }

  extend(id: string, minutes: number, studentId?: string): Observable<void> {
    return this.http.post<void>(`${this.url}/${id}/extend`, { minutes, studentId });
  }

  sendHint(id: string, text: string): Observable<void> {
    return this.http.post<void>(`${this.url}/${id}/hints`, { text });
  }

  delete(id: string): Observable<void> {
    return this.http.delete<void>(`${this.url}/${id}`);
  }

  // ---- Student ----
  getMine(): Observable<StudentSession[]> {
    return this.http.get<StudentSession[]>(this.myUrl);
  }

  getMySession(id: string): Observable<StudentSession> {
    return this.http.get<StudentSession>(`${this.myUrl}/${id}`);
  }

  getMyRoom(id: string, slug: string): Observable<StudentSessionRoom> {
    return this.http.get<StudentSessionRoom>(`${this.myUrl}/${id}/rooms/${slug}`);
  }
}
