import { InjectionToken, inject } from '@angular/core';

import { AppConfigService } from '../config/app-config.service';

/**
 * Base de la API (docs/api/README.md, sección 1). Sale de la configuración en tiempo de ejecución
 * (`/config.json`); en desarrollo es http://localhost:5080.
 */
export const API_BASE_URL = new InjectionToken<string>('API_BASE_URL', {
  providedIn: 'root',
  factory: () => inject(AppConfigService).apiBaseUrl,
});

export const LOGIN_PATH = '/api/v1/auth/login';
export const SWITCH_ROLE_PATH = '/api/v1/auth/switch-role';
export const SELECTION_SUMMARY_PATH = '/api/v1/invoices/selection-summary';
export const DEMO_USERS_PATH = '/api/v1/auth/demo-users';
