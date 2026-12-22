import { Injectable } from '@angular/core';

import { DEFAULT_API_BASE_URL } from './default-api-base-url';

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
      if (!res.ok) {
        console.warn(`config.json respondió ${res.status}; se usa la URL por omisión ${DEFAULT_API_BASE_URL}.`);
        return;
      }
      const cfg = (await res.json()) as RuntimeConfig;
      if (typeof cfg.apiBaseUrl === 'string' && /^https?:\/\/[^\s]+$/.test(cfg.apiBaseUrl)) {
        this.url = cfg.apiBaseUrl.replace(/\/+$/, '');
      } else {
        console.warn('config.json no trae un apiBaseUrl http(s) válido; se usa la URL por omisión.');
      }
    } catch {
      console.warn('config.json falta o no es JSON válido; se usa la URL por omisión.');
    }
  }
}
