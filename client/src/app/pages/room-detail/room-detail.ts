import { Component, inject } from '@angular/core';
import { RoomsApi } from '../../core/api/rooms-api';
import { ActivatedRoute } from '@angular/router';
import { toSignal } from '@angular/core/rxjs-interop';

@Component({
  imports: [],
  selector: 'app-room-detail',
  styleUrl: './room-detail.scss',
  templateUrl: './room-detail.html',
})
export class RoomDetail {
  private readonly roomsApi = inject(RoomsApi);
  private readonly slug = inject(ActivatedRoute).snapshot.paramMap.get('slug')!;

  protected readonly room = toSignal(this.roomsApi.getBySlug(this.slug));
}
