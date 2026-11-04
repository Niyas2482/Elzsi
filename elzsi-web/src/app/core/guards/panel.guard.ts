import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AuthService } from '../auth/auth.service';
import { Panel } from '../models/auth.models';

/** Only lets a signed-in user of this panel in. Everyone else goes to that panel's login. */
export const panelGuard =
  (panel: Panel): CanActivateFn =>
  () => {
    const auth = inject(AuthService);
    const router = inject(Router);
    if (auth.isLoggedIn() && auth.panel() === panel) return true;
    return router.createUrlTree([`/${panel.toLowerCase()}/login`]);
  };

/** Keeps signed-in users away from the login page. */
export const guestGuard =
  (panel: Panel): CanActivateFn =>
  () => {
    const auth = inject(AuthService);
    const router = inject(Router);
    if (auth.isLoggedIn() && auth.panel() === panel) {
      return router.createUrlTree([`/${panel.toLowerCase()}/dashboard`]);
    }
    return true;
  };