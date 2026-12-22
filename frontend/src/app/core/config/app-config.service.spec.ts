import { TestBed } from '@angular/core/testing';

import { API_BASE_URL } from '../api/api-config';
import { AppConfigService } from './app-config.service';
import { DEFAULT_API_BASE_URL } from './default-api-base-url';

describe('AppConfigService', () => {
  afterEach(() => vi.unstubAllGlobals());

  function stubFetch(impl: () => Promise<unknown>): void {
    vi.stubGlobal('fetch', vi.fn(impl));
  }

  it('load_ConConfigJson_UsaLaUrlConfiguradaSinBarraFinal', async () => {
    stubFetch(async () => ({ ok: true, json: async () => ({ apiBaseUrl: 'https://api.demo.test/' }) }));
    const cfg = TestBed.inject(AppConfigService);
    await cfg.load();
    expect(cfg.apiBaseUrl).toBe('https://api.demo.test');
    expect(TestBed.inject(API_BASE_URL)).toBe('https://api.demo.test');
  });

  it('load_SinArchivoOInvalido_UsaElValorPorOmision', async () => {
    stubFetch(async () => ({ ok: false, json: async () => ({}) }));
    const a = TestBed.inject(AppConfigService);
    await a.load();
    expect(a.apiBaseUrl).toBe(DEFAULT_API_BASE_URL);

    stubFetch(async () => ({ ok: true, json: async () => ({ apiBaseUrl: 'javascript:alert(1)' }) }));
    await a.load();
    expect(a.apiBaseUrl).toBe(DEFAULT_API_BASE_URL);

    stubFetch(async () => {
      throw new Error('red');
    });
    await a.load();
    expect(a.apiBaseUrl).toBe(DEFAULT_API_BASE_URL);
  });
});
