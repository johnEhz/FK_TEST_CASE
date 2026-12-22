import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';

import { Role } from '../api/models';
import { AuthService } from './auth.service';

/**
 * Comodidad visual: exige sesión y, si la ruta declara `data.roles`, uno de esos roles.
 * La autorización real la decide el backend (RN-19).
 */
export const authGuard: CanActivateFn = (route) => {
  const auth = inject(AuthService);
  const router = inject(Router);
  const role = auth.role();
  if (!auth.isAuthenticated() || role === null) return router.parseUrl('/login');
  const roles = route.data?.['roles'] as Role[] | undefined;
  if (roles && !roles.includes(role)) return router.parseUrl(auth.homeFor(role));
  return true;
};

/** La pantalla de ingreso no se muestra a quien ya tiene sesión. */
export const guestGuard: CanActivateFn = () => {
  const auth = inject(AuthService);
  return auth.isAuthenticated() ? inject(Router).parseUrl(auth.homeFor(auth.role())) : true;
};
