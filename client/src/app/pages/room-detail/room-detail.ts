import { Component, computed, inject, signal } from '@angular/core';
import { RoomsApi } from '../../core/api/rooms-api';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { toSignal } from '@angular/core/rxjs-interop';
import { LabsApi } from '../../core/api/labs-api';
import { AuthStore } from '../../core/auth/auth-store';
import { Lab } from '../../core/api/lab.model';
import { HttpErrorResponse } from '@angular/common/http';

@Component({
  imports: [RouterLink],
  selector: 'app-room-detail',
  styleUrl: './room-detail.scss',
  templateUrl: './room-detail.html',
})
export class RoomDetail {
  private readonly roomsApi = inject(RoomsApi);
  private readonly slug = inject(ActivatedRoute).snapshot.paramMap.get('slug')!;
  private readonly labsApi = inject(LabsApi);
  protected readonly authStore = inject(AuthStore);

  private readonly myLabs = signal<Lab[]>([]);
  protected readonly room = toSignal(this.roomsApi.getBySlug(this.slug));
  protected readonly starting = signal(false);
  protected readonly startError = signal<string | null>(null);
  protected readonly startedLab = signal<Lab | null>(null);
  protected readonly activeLab = computed(() =>
    this.startedLab() ?? this.myLabs().find((lab) => lab.roomSlug === this.slug)
  );

  constructor() {
    if (this.authStore.isLoggedIn()) {
      this.loadMyLabs();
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

  private loadMyLabs(): void {
    this.labsApi.getMine().subscribe((list) => this.myLabs.set(list));
  }
}
