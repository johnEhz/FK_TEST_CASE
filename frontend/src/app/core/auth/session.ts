import { Role } from '../api/models';

export interface Session {
  accessToken: string;
  expiresAt: string;
  /** Instante local (ms) en que vence la sesión; ver `sessionDeadline`. */
  deadlineMs: number;
  role: Role;
  userId: string;
  supplierId: string | null;
  email: string;
}
