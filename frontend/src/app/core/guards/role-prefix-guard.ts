import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';

import { Role } from '../api/models';
import { AuthService } from '../auth/auth.service';

/**
 * Las rutas bajo `/provider` o `/operation` solo se abren con el rol activo que les corresponde (`data.role`).
 * Sin sesión va al ingreso; con el rol del otro prefijo va al inicio del rol activo.
 * Es comodidad visual: el backend decide la autorización (RN-19).
 */
export const rolePrefixGuard: CanActivateFn = (route) => {
  const auth = inject(AuthService);
  const router = inject(Router);
  const role = auth.role();
  if (!auth.isAuthenticated() || role === null) return router.parseUrl('/login');
  const expected = route.data?.['role'] as Role | undefined;
  return expected === undefined || expected === role ? true : router.parseUrl(auth.homeFor(role));
};