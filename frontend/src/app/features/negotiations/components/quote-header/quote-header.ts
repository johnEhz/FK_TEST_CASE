import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

import { RouterLink } from '@angular/router';

import { Icon } from '../../../../shared/components/icon/icon';
import { CountdownPipe } from '../../../../shared/pipes/countdown-pipe';

/** Título de la cotización y cuenta regresiva de su vigencia. Componente de presentación. */
@Component({
  selector: 'app-quote-header',
  imports: [CountdownPipe, Icon, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './quote-header.html',
  styleUrl: './quote-header.css',
})
export class QuoteHeader {
  readonly confirmed = input(false);
  readonly expired = input(false);
  readonly remainingMs = input(0);

  readonly title = computed(() => (this.confirmed() ? 'Negociación confirmada' : 'Cotización'));
}