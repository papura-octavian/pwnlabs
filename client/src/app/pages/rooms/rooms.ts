import { Component, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { RoomsApi } from '../../core/api/rooms-api';

@Component({
  imports: [],
  selector: 'app-rooms',
  styleUrl: './rooms.scss',
  templateUrl: './rooms.html',
})
export class Rooms {
  private readonly roomsApi = inject(RoomsApi);

  protected readonly rooms = toSignal(this.roomsApi.getAll(), { initialValue: [] });
}