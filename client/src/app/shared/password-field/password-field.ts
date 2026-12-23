import { Component, ElementRef, contentChild, signal } from '@angular/core';
import { Icon } from '../icon/icon';

// Adds a show/hide button to the password input placed inside it:
// <app-password-field><input #password class="field" type="password" ... /></app-password-field>
@Component({
  imports: [Icon],
  selector: 'app-password-field',
  styleUrl: './password-field.scss',
  template: `
    <ng-content />
    <button type="button" class="icon-btn reveal" (click)="toggle()" [attr.aria-label]="shown() ? 'Hide password' : 'Show password'"
      [title]="shown() ? 'Hide password' : 'Show password'">
      <app-icon [name]="shown() ? 'eye-off' : 'eye'" [size]="16" />
    </button>
  `,
})
export class PasswordField {
  private readonly input = contentChild.required<ElementRef<HTMLInputElement>>('password');
  protected readonly shown = signal(false);

  protected toggle(): void {
    this.shown.update((shown) => !shown);
    this.input().nativeElement.type = this.shown() ? 'text' : 'password';
  }
}
