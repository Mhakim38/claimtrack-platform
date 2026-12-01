import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { Role } from './api.models';
import { SessionService, homeFor } from './session.service';

/** Not signed in → sign-in page. Wrong role → that role's home page. The API still enforces roles. */
export function roleGuard(...roles: Role[]): CanActivateFn {
  return () => {
    const session = inject(SessionService);
    const router = inject(Router);
    const user = session.user();
    if (!user) return router.parseUrl('/sign-in');
    if (!roles.includes(user.role)) return router.parseUrl(homeFor(user.role));
    return true;
  };
}
