import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { SessionStore } from './session.store';

export const authGuard: CanActivateFn = (_route, state) => {
  const session = inject(SessionStore);
  const router = inject(Router);

  if (session.token()) {
    return true;
  }

  const expired = session.hasExpiredSession();
  return router.createUrlTree(['/login'], {
    queryParams: { returnUrl: state.url, reason: expired ? 'expired' : null },
  });
};
