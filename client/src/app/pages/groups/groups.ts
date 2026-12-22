import { Component, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { GroupsApi } from '../../core/api/groups-api';
import { GroupSummary } from '../../core/api/group.model';

@Component({
  imports: [RouterLink],
  selector: 'app-groups',
  styleUrl: './groups.scss',
  templateUrl: './groups.html',
})
export class Groups {
  private readonly groupsApi = inject(GroupsApi);
  private readonly router = inject(Router);

  protected readonly groups = signal<GroupSummary[] | null>(null);
  protected readonly creating = signal(false);
  protected readonly errorMessage = signal<string | null>(null);

  constructor() {
    this.groupsApi.getAll().subscribe({
      next: (groups) => this.groups.set(groups),
      error: () => this.errorMessage.set('Could not load the groups. Reload the page to try again.'),
    });
  }

  protected create(event: Event, input: HTMLInputElement): void {
    event.preventDefault();
    const name = input.value.trim();
    if (!name) {
      input.focus();
      return;
    }

    this.creating.set(true);
    this.groupsApi.create(name).subscribe({
      next: (group) => this.router.navigate(['/groups', group.id]),
      error: () => {
        this.creating.set(false);
        this.errorMessage.set('Could not create the group. Please try again.');
      },
    });
  }
}
