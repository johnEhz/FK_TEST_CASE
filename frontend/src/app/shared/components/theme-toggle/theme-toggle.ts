import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';

import { ThemeService } from '../../../core/ui/theme.service';
import { Icon } from '../icon/icon';

/** Botón que alterna tema claro y oscuro. Presentación: la lógica y el guardado viven en ThemeService. */
@Component({
  selector: 'app-theme-toggle',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './theme-toggle.html',
  styleUrl: './theme-toggle.css',
})
export class ThemeToggle {
  protected readonly themes = inject(ThemeService);
  protected readonly label = computed(() => (this.themes.theme() === 'dark' ? 'Cambiar a tema claro' : 'Cambiar a tema oscuro'));
}