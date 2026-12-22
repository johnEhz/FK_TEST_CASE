import { Injectable } from '@angular/core';

export const EMAIL_KEY = 'pp.email';

/**
 * "Recordar mi correo" (ADR-024, SEC-EMAIL). Guarda solo el correo, en sessionStorage y con clave propia (`pp.email`).
 * Nunca la contraseña ni el token. Se borra al desmarcar la casilla, al ingresar con la casilla desmarcada y al cerrar sesión.
 */
@Injectable({ providedIn: 'root' })
export class RememberedEmailStore {
  get(): string | null {
    try {
      return sessionStorage.getItem(EMAIL_KEY);
    } catch {
      return null;
    }
  }

  set(email: string): void {
    try {
      sessionStorage.setItem(EMAIL_KEY, email);
    } catch {
      // Sin almacenamiento: simplemente no se recuerda.
    }
  }

  clear(): void {
    try {
      sessionStorage.removeItem(EMAIL_KEY);
    } catch {
      // Nada que borrar.
    }
  }
}
