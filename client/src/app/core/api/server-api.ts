import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { AiComputerFound, NewInvitation, ServerDetails, ServerSettings, TeacherAccounts } from './server.model';

// The Server page. Only the owner can change something; the server refuses the others.
@Injectable({ providedIn: 'root' })
export class ServerApi {
  private readonly http = inject(HttpClient);
  private readonly url = '/api/v1/server';

  getDetails(): Observable<ServerDetails> {
    return this.http.get<ServerDetails>(`${this.url}/details`);
  }

  save(settings: ServerSettings): Observable<void> {
    return this.http.put<void>(`${this.url}/settings`, settings);
  }

  removeModel(name: string): Observable<void> {
    return this.http.delete<void>(`${this.url}/models`, { params: { name } });
  }

  // Asks another computer for its AI models. Nothing is saved.
  tryComputer(computer: { address: string; key: string | null }): Observable<AiComputerFound> {
    return this.http.post<AiComputerFound>(`${this.url}/ai-computer/try`, computer);
  }

  useComputer(computer: { address: string; key: string | null }): Observable<void> {
    return this.http.put<void>(`${this.url}/ai-computer`, computer);
  }

  useThisServer(): Observable<void> {
    return this.http.delete<void>(`${this.url}/ai-computer`);
  }

  getTeachers(): Observable<TeacherAccounts> {
    return this.http.get<TeacherAccounts>(`${this.url}/teachers`);
  }

  changeTeacher(id: string, action: 'close' | 'open' | 'make-owner'): Observable<void> {
    return this.http.post<void>(`${this.url}/teachers/${id}/${action}`, {});
  }

  invite(name: string): Observable<NewInvitation> {
    return this.http.post<NewInvitation>(`${this.url}/invitations`, { name });
  }

  cancelInvitation(id: string): Observable<void> {
    return this.http.delete<void>(`${this.url}/invitations/${id}`);
  }
}
