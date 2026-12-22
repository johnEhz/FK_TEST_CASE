import { InjectionToken } from '@angular/core';

/** Base de la API (docs/api/README.md, sección 1). Se cambia en app.config.ts si el puerto cambia. */
export const API_BASE_URL = new InjectionToken<string>('API_BASE_URL', {
  providedIn: 'root',
  factory: () => 'http://localhost:5080',
});

export const LOGIN_PATH = '/api/v1/auth/login';
