import { Role } from '../api/models';

export interface Session {
  accessToken: string;
  expiresAt: string;
  /** Instante local (ms) en que vence la sesión; ver `sessionDeadline`. */
  deadlineMs: number;
  /** Rol activo del token. */
  role: Role;
  /** Todos los roles del usuario (ADR-021). Una sesion guardada antes de ADR-021 no lo trae: se lee como [role]. */
  roles: Role[];
  userId: string;
  supplierId: string | null;
  email: string;
}
