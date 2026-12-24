import { Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ClassWall } from './class-wall';

// The frame of the pages about an account: sign in, a new account, a new password.
@Component({
  imports: [RouterLink, ClassWall],
  selector: 'app-auth-page',
  styleUrl: './auth-page.scss',
  template: `
    <div class="form">
      <a class="brand" routerLink="/">pwnlabs</a>
      <div class="middle"><ng-content /></div>
    </div>
    <app-class-wall />
  `,
})
export class AuthPage {}
