import { Role } from '../api/models';

/** Las URL dicen con qué rol se trabaja: `/provider/...` para el proveedor y `/operation/...` para el operador. */
export const PROVIDER_PREFIX = '/provider';
export const OPERATION_PREFIX = '/operation';

export const PROVIDER_HOME = `${PROVIDER_PREFIX}/invoices`;
export const PROVIDER_QUOTE = `${PROVIDER_PREFIX}/quote`;
export const OPERATION_HOME = `${OPERATION_PREFIX}/negotiations`;

/** Inicio de cada rol. Sin sesión, el ingreso. */
export function homeForRole(role: Role | null): string {
  return role === 'SUPPLIER' ? PROVIDER_HOME : role === 'OPERATOR' ? OPERATION_HOME : '/login';
}

/** Prefijo propio de un rol, o `null` si no hay rol. */
export function prefixForRole(role: Role | null): string | null {
  return role === 'SUPPLIER' ? PROVIDER_PREFIX : role === 'OPERATOR' ? OPERATION_PREFIX : null;
}