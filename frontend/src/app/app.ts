import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { filter, skip } from 'rxjs';

import { DisplayError, toDisplayError } from './core/api/api-error';
import { Role } from './core/api/models';
import { AuthService } from './core/auth/auth.service';
import { RoleSwitcher } from './shared/components/role-switcher/role-switcher';
import { Icon } from './shared/components/icon/icon';
import { ThemeToggle } from './shared/components/theme-toggle/theme-toggle';
import { ThemeService } from './core/ui/theme.service';
import { RouteTitlePipe } from './shared/pipes/route-title-pipe';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, RouterLink, RouterLinkActive, Icon, RouteTitlePipe, RoleSwitcher, ThemeToggle],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './app.html',
  styleUrl: './app.css',
})
export class App {
  protected readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  /** URL actual, para la miga de pan. */
  protected readonly url = signal(this.router.url);

  protected readonly switching = signal(false);
  protected readonly switchError = signal<DisplayError | null>(null);

  /** Cambia el rol activo (ADR-021) y va a la ruta inicial del rol nuevo. El backend decide si se permite. */
  protected switchRole(role: Role): void {
    if (this.switching()) return;
    this.switching.set(true);
    this.switchError.set(null);
    this.auth.switchRole(role).subscribe({
      next: (r) => {
        this.switching.set(false);
        void this.router.navigateByUrl(this.auth.homeFor(r.activeRole));
      },
      error: (err: unknown) => {
        this.switching.set(false);
        this.switchError.set(toDisplayError(err));
      },
    });
  }

  constructor() {
    // Crea el servicio al arrancar: aplica el tema guardado (o el del sistema) también en el login.
    inject(ThemeService);
    this.router.events
      .pipe(
        filter((e) => e instanceof NavigationEnd),
        takeUntilDestroyed(),
      )
      .subscribe((e) => this.url.set(e.urlAfterRedirects));
    // Tras cambiar de ruta, el foco va al contenido principal para el teclado y los lectores de pantalla (B-06).
    this.router.events
      .pipe(
        filter((e) => e instanceof NavigationEnd),
        skip(1),
        takeUntilDestroyed(),
      )
      .subscribe(() => setTimeout(() => document.getElementById('main')?.focus()));
  }
}