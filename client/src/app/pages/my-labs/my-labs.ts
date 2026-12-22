import { Component, inject, signal } from '@angular/core';
import { LabsApi } from '../../core/api/labs-api';
import { Lab } from '../../core/api/lab.model';
import { AuthStore } from '../../core/auth/auth-store';
import { RouterLink } from '@angular/router';
import { LabPanel } from '../../shared/lab-panel/lab-panel';

@Component({
  imports: [RouterLink, LabPanel],
  selector: 'app-my-labs',
  styleUrl: './my-labs.scss',
  templateUrl: './my-labs.html',
})

export class MyLabs {
  private readonly labsApi = inject(LabsApi);
  protected readonly isStudent = inject(AuthStore).role() === 'Student';

  protected readonly labs = signal<Lab[]>([]);
  protected readonly errorMessage = signal<string | null>(null);

  constructor() {
    this.loadLabs();
  }

  protected removeLab(labId: string): void {
    this.labs.update((list) => list.filter((l) => l.id !== labId));
  }

  protected onGone(labId: string): void {
    this.removeLab(labId);
    this.errorMessage.set('This lab no longer exists.');
  }

  private loadLabs(): void {
    this.labsApi.getMine().subscribe((list) => this.labs.set(list));
  }
}
