import { Component, computed, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { map } from 'rxjs';
import { GuideBoard } from '../guide-board/guide-board';
import { ALL_TOPICS, GUIDE_TOPICS } from '../topics';
import { Back } from '../../../shared/back/back';

@Component({
  imports: [Back, GuideBoard, RouterLink],
  selector: 'app-guide-topic',
  styleUrl: './guide-topic.scss',
  templateUrl: './guide-topic.html',
})
export class GuideTopic {
  // The same page stays when another topic is pressed, only its text changes.
  private readonly slug = toSignal(inject(ActivatedRoute).paramMap.pipe(map((params) => params.get('topic'))));
  private readonly at = computed(() => ALL_TOPICS.findIndex((topic) => topic.slug === this.slug()));

  protected readonly groups = GUIDE_TOPICS;
  protected readonly topic = computed(() => ALL_TOPICS.at(this.at() < 0 ? ALL_TOPICS.length : this.at()));
  protected readonly next = computed(() => (this.at() < 0 ? undefined : ALL_TOPICS[this.at() + 1]));
}
