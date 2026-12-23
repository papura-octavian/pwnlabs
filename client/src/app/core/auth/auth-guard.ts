import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AuthStore } from './auth-store';
import { Role } from './token-claims';

export const authGuard: CanActivateFn = () => {
  const authStore = inject(AuthStore);
  const router = inject(Router);

  if (!authStore.isLoggedIn()) {
    return router.createUrlTree(['/login']);
  }
  return authStore.mustChangePassword() ? router.createUrlTree(['/change-password']) : true;
};

// Signed in, with this role. Anyone else goes to their own start page.
export function roleGuard(role: Role): CanActivateFn {
  return (route, state) => {
    const allowed = authGuard(route, state);
    if (allowed !== true) {
      return allowed;
    }
    return inject(AuthStore).role() === role ? true : inject(Router).createUrlTree(['/']);
  };
}
