import { Injectable } from '@angular/core';

/** Valor por omisión en desarrollo (`ng serve` contra la API local). */
export const DEFAULT_API_BASE_URL = 'http://localhost:5080';

interface RuntimeConfig {
  apiBaseUrl?: unknown;
}

/**
 * Configuración en tiempo de ejecución (B-02). Lee `/config.json`, que el contenedor genera al arrancar
 * desde la variable `API_BASE_URL`; así la URL de la API no va fija en el código ni en el bundle.
 * Solo contiene la URL pública de la API: ningún secreto.
 */
@Injectable({ providedIn: 'root' })
export class AppConfigService {
  private url = DEFAULT_API_BASE_URL;

  get apiBaseUrl(): string {
    return this.url;
  }

  /** Se llama una vez antes de arrancar la app. Si el archivo falta o es inválido, queda el valor por omisión. */
  async load(): Promise<void> {
    try {
      const res = await fetch('config.json', { cache: 'no-store' });
      if (!res.ok) return;
      const cfg = (await res.json()) as RuntimeConfig;
      if (typeof cfg.apiBaseUrl === 'string' && /^https?:\/\/[^\s]+$/.test(cfg.apiBaseUrl)) {
        this.url = cfg.apiBaseUrl.replace(/\/+$/, '');
      }
    } catch {
      // Sin config.json (desarrollo o pruebas): se usa el valor por omisión.
    }
  }
}
