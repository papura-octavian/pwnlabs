import { ApplicationConfig, inject, provideAppInitializer, provideBrowserGlobalErrorListeners } from '@angular/core';
import { ActivatedRouteSnapshot, BaseRouteReuseStrategy, PreloadAllModules, RouteReuseStrategy, provideRouter, withPreloading } from '@angular/router';
import { routes } from './app.routes';
import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { AuthStore } from './core/auth/auth-store';
import { authInterceptor } from './core/auth/auth-interceptor';

// From one room straight to another the address changes and the page is the same class: it must start again,
// because pages read their address once.
class NewPageForNewAddress extends BaseRouteReuseStrategy {
  override shouldReuseRoute(future: ActivatedRouteSnapshot, current: ActivatedRouteSnapshot): boolean {
    return super.shouldReuseRoute(future, current) && JSON.stringify(future.params) === JSON.stringify(current.params);
  }
}

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    // The other pages are fetched in the background, so the first click on them does not wait.
    provideRouter(routes, withPreloading(PreloadAllModules)),
    { provide: RouteReuseStrategy, useClass: NewPageForNewAddress },
    provideHttpClient(withInterceptors([authInterceptor])),
    provideAppInitializer(() => inject(AuthStore).restoreSession()),
  ]
};
