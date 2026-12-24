import { Component, computed, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { GuideSteps } from './guide-steps/guide-steps';
import { findTopics } from './topics';

@Component({
  imports: [GuideSteps, RouterLink],
  selector: 'app-guide',
  styleUrl: './guide.scss',
  templateUrl: './guide.html',
})
export class Guide {
  protected readonly line = signal('');
  protected readonly groups = computed(() => findTopics(this.line()));
}
