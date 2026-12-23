import { ChangeDetectionStrategy, Component, input } from '@angular/core';

export type IconName =
  | 'grid' | 'terminal' | 'panel-close' | 'panel-open' | 'palette' | 'log-out' | 'log-in'
  | 'user-plus' | 'copy' | 'check' | 'circle-check' | 'alert' | 'external' | 'chevron-right' | 'stop' | 'user' | 'users' | 'clock' | 'eye' | 'eye-off' | 'package'
  | 'maximize' | 'minimize' | 'power' | 'search' | 'x' | 'star' | 'star-filled';

// Line icons drawn with SVG paths from Lucide (https://lucide.dev, ISC license).
// They use currentColor, so an icon takes the text color of its parent.
@Component({
  selector: 'app-icon',
  templateUrl: './icon.html',
  styles: ':host { display: inline-flex; flex-shrink: 0; }',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Icon {
  readonly name = input.required<IconName>();
  readonly size = input(18);
}
