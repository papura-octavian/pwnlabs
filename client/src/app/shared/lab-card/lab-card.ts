import { Component, computed } from '@angular/core';
import { RouterLink } from '@angular/router';
import { flagCells } from '../cells';
import { Icon } from '../icon/icon';
import { LabPanel } from '../lab-panel/lab-panel';
import { MoreTime } from '../more-time/more-time';

// A running lab in one line, for the page with all of them. It does what LabPanel does.
@Component({
  imports: [Icon, MoreTime, RouterLink],
  selector: 'app-lab-card',
  styleUrl: './lab-card.scss',
  templateUrl: './lab-card.html',
})
export class LabCard extends LabPanel {
  protected readonly found = computed(() => this.lastCorrect()?.foundCount ?? this.lab().foundFlags ?? 0);
  protected readonly flags = computed(() => flagCells(this.found(), this.lab().totalFlags ?? 0));
}
