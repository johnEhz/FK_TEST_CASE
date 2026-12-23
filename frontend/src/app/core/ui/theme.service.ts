import { DOCUMENT } from '@angular/common';
import { Injectable, inject, signal } from '@angular/core';

export type ThemeName = 'light' | 'dark';

export const THEME_KEY = 'pp.theme';

/**
 * Tema claro u oscuro. La primera vez sigue `prefers-color-scheme`; la elección del usuario se guarda
 * como `light` o `dark` en localStorage (`pp.theme`). Aplica `data-theme` en <html>; los colores salen de variables CSS.
 * No guarda nada más que el nombre del tema.
 */
@Injectable({ providedIn: 'root' })
export class ThemeService {
  private readonly doc = inject(DOCUMENT);
  private readonly state = signal<ThemeName>(this.initial());

  readonly theme = this.state.asReadonly();

  constructor() {
    this.apply(this.state());
  }

  toggle(): void {
    this.set(this.state() === 'dark' ? 'light' : 'dark');
  }

  set(theme: ThemeName): void {
    this.state.set(theme);
    try {
      localStorage.setItem(THEME_KEY, theme);
    } catch {
      // Sin almacenamiento (modo privado): el tema vale solo para esta visita.
    }
    this.apply(theme);
  }

  private apply(theme: ThemeName): void {
    this.doc.documentElement.setAttribute('data-theme', theme);
  }

  private initial(): ThemeName {
    try {
      const stored = localStorage.getItem(THEME_KEY);
      if (stored === 'light' || stored === 'dark') return stored;
    } catch {
      // Sin almacenamiento: se usa la preferencia del sistema.
    }
    const prefersDark = this.doc.defaultView?.matchMedia?.('(prefers-color-scheme: dark)').matches ?? false;
    return prefersDark ? 'dark' : 'light';
  }
}