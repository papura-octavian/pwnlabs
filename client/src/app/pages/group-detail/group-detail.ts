import { Component, ElementRef, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { DatePipe } from '@angular/common';
import { Observable } from 'rxjs';
import { HttpErrorResponse } from '@angular/common/http';
import { GroupsApi } from '../../core/api/groups-api';
import { GroupDetail as Group, Student, StudentCredentials } from '../../core/api/group.model';
import { count } from '../../shared/cells';
import { downloadCsv } from '../../shared/csv';
import { Icon } from '../../shared/icon/icon';
import { Back } from '../../shared/back/back';

@Component({
  imports: [Back, DatePipe, Icon],
  selector: 'app-group-detail',
  styleUrl: './group-detail.scss',
  templateUrl: './group-detail.html',
})
export class GroupDetail {
  private readonly groupsApi = inject(GroupsApi);
  private readonly router = inject(Router);
  private readonly element = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly id = inject(ActivatedRoute).snapshot.paramMap.get('id')!;

  protected readonly group = signal<Group | null>(null);
  protected readonly names = signal('');
  protected readonly nameCount = computed(() => this.nameList().length);
  protected readonly busy = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly renaming = signal(false);
  protected readonly deleting = signal(false);
  protected readonly copied = signal(false);
  protected readonly count = count;
  // The question under a student. It stays there while it closes, so its text does not vanish first.
  protected readonly asked = signal<{ student: Student; kind: 'reset' | 'remove' } | null>(null);
  protected readonly asking = signal(false);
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

  protected ask(student: Student, kind: 'reset' | 'remove'): void {
    this.asked.set({ student, kind });
    this.asking.set(true);
  }

  protected confirm(): void {
    const { student, kind } = this.asked()!;
    if (kind === 'reset') {
      this.run(this.groupsApi.resetPassword(this.id, student.id), (created) => {
        this.credentials.set([created]);
        this.asking.set(false);
        this.load();
      });
    } else {
      this.run(this.groupsApi.removeStudent(this.id, student.id), () => {
        this.credentials.update((list) => list.filter((c) => c.id !== student.id));
        this.asking.set(false);
        this.load();
      });
    }
  }

  protected startRenaming(): void {
    this.renaming.set(true);
    setTimeout(() => this.element.nativeElement.querySelector<HTMLInputElement>('.rename input')?.select());
  }

  protected rename(event: Event, value: string): void {
    event.preventDefault();
    const name = value.trim();
    if (!name || name === this.group()?.name) {
      this.renaming.set(false);
      return;
    }
    this.run(this.groupsApi.rename(this.id, name), () => {
      this.group.update((group) => group && { ...group, name });
      this.renaming.set(false);
    });
  }

  protected deleteGroup(): void {
    this.run(this.groupsApi.delete(this.id), () => this.router.navigate(['/groups']));
  }

  protected copyCode(group: Group): void {
    navigator.clipboard?.writeText(group.classCode).then(() => {
      this.copied.set(true);
      setTimeout(() => this.copied.set(false), 1500);
    });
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
