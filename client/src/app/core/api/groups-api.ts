import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { GroupDetail, GroupSummary, StudentCredentials } from './group.model';

@Injectable({ providedIn: 'root' })
export class GroupsApi {
  private readonly http = inject(HttpClient);
  private readonly url = '/api/v1/groups';

  getAll(): Observable<GroupSummary[]> {
    return this.http.get<GroupSummary[]>(this.url);
  }

  get(id: string): Observable<GroupDetail> {
    return this.http.get<GroupDetail>(`${this.url}/${id}`);
  }

  create(name: string): Observable<GroupDetail> {
    return this.http.post<GroupDetail>(this.url, { name });
  }

  rename(id: string, name: string): Observable<void> {
    return this.http.put<void>(`${this.url}/${id}`, { name });
  }

  delete(id: string): Observable<void> {
    return this.http.delete<void>(`${this.url}/${id}`);
  }

  addStudents(id: string, names: string[]): Observable<StudentCredentials[]> {
    return this.http.post<StudentCredentials[]>(`${this.url}/${id}/students`, { names });
  }

  resetPassword(id: string, studentId: string): Observable<StudentCredentials> {
    return this.http.post<StudentCredentials>(`${this.url}/${id}/students/${studentId}/reset-password`, {});
  }

  removeStudent(id: string, studentId: string): Observable<void> {
    return this.http.delete<void>(`${this.url}/${id}/students/${studentId}`);
  }
}
