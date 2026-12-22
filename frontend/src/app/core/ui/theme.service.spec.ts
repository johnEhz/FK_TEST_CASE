import { TestBed } from '@angular/core/testing';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';

import { THEME_KEY, ThemeService } from './theme.service';

function create(prefersDark: boolean): ThemeService {
  vi.stubGlobal('matchMedia', (q: string) => ({ matches: prefersDark && q.includes('dark'), media: q }));
  TestBed.resetTestingModule();
  return TestBed.inject(ThemeService);
}

describe('ThemeService', () => {
  beforeEach(() => {
    localStorage.clear();
    document.documentElement.removeAttribute('data-theme');
  });
  afterEach(() => vi.unstubAllGlobals());

  it('la primera vez usa prefers-color-scheme', () => {
    expect(create(true).theme()).toBe('dark');
    expect(document.documentElement.getAttribute('data-theme')).toBe('dark');
    expect(create(false).theme()).toBe('light');
  });

  it('usa lo guardado aunque el sistema prefiera otro tema', () => {
    localStorage.setItem(THEME_KEY, 'light');
    expect(create(true).theme()).toBe('light');
  });

  it('ignora un valor guardado que no es light ni dark', () => {
    localStorage.setItem(THEME_KEY, 'blue');
    expect(create(false).theme()).toBe('light');
  });

  it('alterna, guarda light/dark en pp.theme y lo aplica al documento', () => {
    const t = create(false);
    t.toggle();
    expect(t.theme()).toBe('dark');
    expect(localStorage.getItem(THEME_KEY)).toBe('dark');
    expect(document.documentElement.getAttribute('data-theme')).toBe('dark');
    t.toggle();
    expect(localStorage.getItem(THEME_KEY)).toBe('light');
  });
});