import { Component, computed } from '@angular/core';
import { flagCells } from '../../../shared/cells';
import { LabPanel } from '../../../shared/lab-panel/lab-panel';
import { MoreTime } from '../../../shared/more-time/more-time';

// The flags and the time of one running lab, small enough for the corner of Kali. It sends them the way LabPanel does.
@Component({
  imports: [MoreTime],
  selector: 'app-kali-flag',
  styles: `
    :host { display: block; }
    .title { display: flex; gap: 12px; align-items: center; justify-content: space-between; margin-bottom: 10px; font-weight: 600; }
    .flags-found { flex: none; }
    .send { display: flex; gap: 8px; }
    .field { flex: 1; min-width: 0; background: var(--bg); }
    .field.bad { border-color: var(--danger); }
    .result { margin-top: 10px; font-weight: 600; }
    .time { margin-top: 12px; }
  `,
  template: `
    <form (submit)="submitFlag($event, flagInput)">
      <label class="title" [for]="'kali-flag-' + lab().id">
        {{ lab().roomTitle }}
        <span class="flags-found" role="img" [attr.aria-label]="found() + ' of ' + (lab().totalFlags ?? 0) + ' flags found'">
          @for (css of flags(); track $index) { <i [class]="css"></i> }
        </span>
      </label>
      <div class="send">
        <input #flagInput class="field mono" type="text" name="flag" [id]="'kali-flag-' + lab().id" placeholder="pwnlabs{...}"
          [class.bad]="flagResult() === false" (input)="flagResult() === false && flagResult.set(null)"
          maxlength="100" autocomplete="off" spellcheck="false" />
        <button type="submit" class="btn btn-primary" [disabled]="submitting()">Send</button>
      </div>
      @if (flagResult() === true) {
        <p class="success result drop" role="status">{{ successMessage() }}{{ stopsSoon() && stopsIn() ? ' This lab stops by itself in ' + stopsIn() + '.' : '' }}</p>
      } @else if (flagResult() === false) {
        <p class="error result drop" role="alert">Wrong flag. Try again.</p>
      }
      @if (errorMessage(); as message) { <p class="error result drop" role="alert">{{ message }}</p> }
    </form>
    @if (!stopsSoon()) { <p class="time">{{ timeLeft() }}</p> }
    @if (extension(); as extension) {
      <app-more-time [labId]="lab().id" [extension]="extension" [remainingMs]="remainingMs()" (added)="onTimeAdded($event)" (gone)="gone.emit($event)" />
    }
  `,
})
export class KaliFlag extends LabPanel {
  protected readonly found = computed(() => this.lastCorrect()?.foundCount ?? this.lab().foundFlags ?? 0);
  protected readonly flags = computed(() => flagCells(this.found(), this.lab().totalFlags ?? 0));
}
