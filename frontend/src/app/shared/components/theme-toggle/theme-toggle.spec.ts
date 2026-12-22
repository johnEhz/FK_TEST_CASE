import { TestBed } from '@angular/core/testing';
import { beforeEach, describe, expect, it } from 'vitest';

import { ThemeService } from '../../../core/ui/theme.service';
import { ThemeToggle } from './theme-toggle';

describe('ThemeToggle', () => {
  beforeEach(() => localStorage.clear());

  it('alterna el tema y cambia su nombre accesible', async () => {
    const fixture = TestBed.createComponent(ThemeToggle);
    const themes = TestBed.inject(ThemeService);
    themes.set('light');
    await fixture.whenStable();
    const btn = fixture.nativeElement.querySelector('button') as HTMLButtonElement;
    expect(btn.getAttribute('aria-label')).toBe('Cambiar a tema oscuro');
    btn.click();
    await fixture.whenStable();
    expect(themes.theme()).toBe('dark');
    expect(btn.getAttribute('aria-label')).toBe('Cambiar a tema claro');
  });
});