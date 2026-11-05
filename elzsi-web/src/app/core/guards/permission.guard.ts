import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AuthService } from '../auth/auth.service';

/** Blocks a screen unless the user holds this permission. The API enforces it too. */
export const permissionGuard =
  (code: string): CanActivateFn =>
  () => {
    const auth = inject(AuthService);
    const router = inject(Router);
    if (auth.hasPermission(code)) return true;
    const panel = (auth.panel() ?? 'Admin').toLowerCase();
    return router.createUrlTree([`/${panel}/dashboard`]);
  };