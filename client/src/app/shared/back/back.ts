import { Component, computed, inject, input } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { Places } from '../../core/places';
import { Icon } from '../icon/icon';

// The way back to the list a page was opened from, with the filter and the page that list had.
@Component({
  imports: [Icon, RouterLink],
  selector: 'app-back',
  template: `<a class="btn btn-secondary" [routerLink]="link()"><app-icon name="arrow-left" [size]="17" /><span><ng-content /></span></a>`,
  styles: `
    :host { display: block; min-width: 0; margin-bottom: 20px; }
    a { max-width: 100%; }
    span { overflow: hidden; text-overflow: ellipsis; }
  `,
})
export class Back {
  private readonly places = inject(Places);
  private readonly router = inject(Router);
  readonly to = input.required<string>();
  // A string would be read as a path, and its "?" escaped.
  protected readonly link = computed(() => this.router.parseUrl(this.places.list(this.to())));
}
