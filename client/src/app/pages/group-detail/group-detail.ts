import { Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { DatePipe } from '@angular/common';
import { Observable } from 'rxjs';
import { HttpErrorResponse } from '@angular/common/http';
import { GroupsApi } from '../../core/api/groups-api';
import { GroupDetail as Group, Student, StudentCredentials } from '../../core/api/group.model';
import { downloadCsv } from '../../shared/csv';

@Component({
  imports: [RouterLink, DatePipe],
  selector: 'app-group-detail',
  styleUrl: './group-detail.scss',
  templateUrl: './group-detail.html',
})
export class GroupDetail {
  private readonly groupsApi = inject(GroupsApi);
  private readonly router = inject(Router);
  private readonly id = inject(ActivatedRoute).snapshot.paramMap.get('id')!;

  protected readonly group = signal<Group | null>(null);
  protected readonly names = signal('');
  protected readonly nameCount = computed(() => this.nameList().length);
  protected readonly busy = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  // Generated accounts with their passwords. They exist only on this page, until it is closed.
  protected readonly credentials = signal<StudentCredentials[]>([]);
  protected readonly signInAddress = `${location.origin}/login`;

  constructor() {
    this.load();
  }

  protected addStudents(event: Event): void {
    event.preventDefault();
    const names = this.nameList();
    if (!names.length) {
      return;
    }

    this.run(this.groupsApi.addStudents(this.id, names), (created) => {
      this.credentials.set(created);
      this.names.set('');
      this.load();
    });
  }

  protected resetPassword(student: Student): void {
    if (confirm(`Give ${student.fullName} a new password? The current one stops working.`)) {
      this.run(this.groupsApi.resetPassword(this.id, student.id), (created) => {
        this.credentials.set([created]);
        this.load();
      });
    }
  }

  protected removeStudent(student: Student): void {
    if (confirm(`Delete the account of ${student.fullName}, with all their results? This cannot be undone.`)) {
      this.run(this.groupsApi.removeStudent(this.id, student.id), () => {
        this.credentials.update((list) => list.filter((c) => c.id !== student.id));
        this.load();
      });
    }
  }

  protected rename(group: Group): void {
    const name = prompt('Name of the group', group.name)?.trim();
    if (name && name !== group.name) {
      this.run(this.groupsApi.rename(this.id, name.slice(0, 60)), () => this.load());
    }
  }

  protected deleteGroup(group: Group): void {
    const students = group.students.length === 1 ? '1 student account' : `${group.students.length} student accounts`;
    if (confirm(`Delete ${group.name}, with ${students} and all their results? This cannot be undone.`)) {
      this.run(this.groupsApi.delete(this.id), () => this.router.navigate(['/groups']));
    }
  }

  protected download(group: Group): void {
    downloadCsv(`${group.name} accounts.csv`, [
      ['Name', 'Class code', 'Username', 'Password'],
      ...this.credentials().map((c) => [c.fullName, group.classCode, c.username, c.password]),
    ]);
  }

  protected print(): void {
    window.print();
  }

  private nameList(): string[] {
    return this.names().split(/\r?\n/).map((n) => n.trim()).filter((n) => n.length > 0);
  }

  private load(): void {
    this.groupsApi.get(this.id).subscribe({
      next: (group) => this.group.set(group),
      error: (err: HttpErrorResponse) =>
        this.errorMessage.set(err.status === 404 ? 'This group does not exist.' : 'Could not load the group.'),
    });
  }

  private run<T>(request: Observable<T>, done: (result: T) => void): void {
    this.busy.set(true);
    this.errorMessage.set(null);
    request.subscribe({
      next: (result) => {
        this.busy.set(false);
        done(result);
      },
      error: () => {
        this.busy.set(false);
        this.errorMessage.set('That did not work. Please try again.');
      },
    });
  }
}
