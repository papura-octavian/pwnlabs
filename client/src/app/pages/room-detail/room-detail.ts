import { Component, computed, inject, signal } from '@angular/core';
import { RoomsApi } from '../../core/api/rooms-api';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { toSignal } from '@angular/core/rxjs-interop';
import { LabsApi } from '../../core/api/labs-api';
import { UsersApi } from '../../core/api/users-api';
import { AuthStore } from '../../core/auth/auth-store';
import { Lab } from '../../core/api/lab.model';
import { HttpErrorResponse } from '@angular/common/http';
import { LabPanel } from '../../shared/lab-panel/lab-panel';
import { Icon } from '../../shared/icon/icon';

@Component({
  imports: [RouterLink, LabPanel, Icon],
  selector: 'app-room-detail',
  styleUrl: './room-detail.scss',
  templateUrl: './room-detail.html',
})
export class RoomDetail {
  private readonly roomsApi = inject(RoomsApi);
  private readonly slug = inject(ActivatedRoute).snapshot.paramMap.get('slug')!;
  private readonly labsApi = inject(LabsApi);
  private readonly usersApi = inject(UsersApi);
  protected readonly authStore = inject(AuthStore);

  private readonly myLabs = signal<Lab[]>([]);
  protected readonly room = toSignal(this.roomsApi.getBySlug(this.slug));
  protected readonly solved = signal(false);
  protected readonly starting = signal(false);
  protected readonly startError = signal<string | null>(null);
  protected readonly startedLab = signal<Lab | null>(null);
  protected readonly activeLab = computed(() =>
    this.startedLab() ?? this.myLabs().find((lab) => lab.roomSlug === this.slug)
  );

  constructor() {
    if (this.authStore.isLoggedIn()) {
      this.loadMyLabs();
      this.usersApi.getMySolves().subscribe((slugs) => this.solved.set(slugs.includes(this.slug)));
    }
  }

  protected startLab(): void {
    this.starting.set(true);
    this.startError.set(null);

    this.labsApi.start(this.slug).subscribe({
      next: (lab) => {
        this.starting.set(false);
        this.startedLab.set(lab);
      },
      error: (err: HttpErrorResponse) => {
        this.starting.set(false);

        if (err.status === 409) {
          this.startError.set(err.error?.detail ?? 'You have reached the limit of active labs.');
        } else {
          this.startError.set('Could not start the lab. Please try again.');
        }
      },
    });
  }

  // The lab was stopped here, or the server no longer knows it: show the start button again.
  protected onLabEnded(labId: string, gone = false): void {
    this.startedLab.set(null);
    this.myLabs.update((list) => list.filter((lab) => lab.id !== labId));
    this.startError.set(gone ? 'This lab no longer exists.' : null);
  }

  private loadMyLabs(): void {
    this.labsApi.getMine().subscribe((list) => this.myLabs.set(list));
  }
}
