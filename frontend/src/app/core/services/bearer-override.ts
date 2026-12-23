import { HttpContextToken } from '@angular/common/http';

/**
 * Credencial que el interceptor usa en lugar de la de la sesión. Sirve para `POST /auth/switch-role` durante el ingreso
 * con varios roles, cuando todavía no hay sesión guardada: la credencial vive solo en memoria, nunca en el almacenamiento.
 */
export const BEARER_OVERRIDE = new HttpContextToken<string | null>(() => null);
