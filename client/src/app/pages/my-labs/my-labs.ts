import { Component, inject, signal } from '@angular/core';
import { LabsApi } from '../../core/api/labs-api';
import { Lab } from '../../core/api/lab.model';
import { RouterLink } from '@angular/router';
import { DatePipe } from '@angular/common';

@Component({
  imports: [RouterLink, DatePipe],
  selector: 'app-my-labs',
  styleUrl: './my-labs.scss',
  templateUrl: './my-labs.html',
})
export class MyLabs {
  private readonly labsApi = inject(LabsApi);
  protected readonly labs = signal<Lab[]>([]);

  constructor() {
    this.loadLabs();
  }

  private loadLabs(): void {
    this.labsApi.getMine().subscribe((list) => this.labs.set(list));
  }
}
