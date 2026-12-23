import { ChangeDetectionStrategy, Component, input } from '@angular/core';

export type IconName = 'invoice' | 'swap' | 'wallet' | 'logout' | 'bolt' | 'gauge' | 'shield' | 'logo' | 'refresh' | 'sun' | 'moon' | 'back' | 'download' | 'check' | 'play';

/** Ícono SVG propio (trazo de 1,8). Decorativo: el texto vecino da el nombre accesible. */
@Component({
  selector: 'app-icon',
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './icon.html',
  styleUrl: './icon.css',
})
export class Icon {
  readonly name = input.required<IconName>();
}