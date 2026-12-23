import { CurrencyPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

import { CreditView, Money } from '../../../core/api/models';

interface Bar {
  used: Money;
  reserved: Money;
  available: Money;
}

/**
 * Franja de cupo (diseño H): cifra de disponible, barra de reservado/utilizado. La acción de simular vive en el botón flotante de la página de facturas.
 * No calcula dinero: elige campos que entrega el backend. El ancho de cada tramo es el propio valor
 * decimal como `flex-grow`, así que la proporción la resuelve CSS, no el código.
 */
@Component({
  selector: 'app-credit-strip',
  imports: [CurrencyPipe],
  templateUrl: './credit-strip.html',
  styleUrl: './credit-strip.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CreditStrip {
  readonly credit = input.required<CreditView>();
  readonly available = computed<Money>(() => {
    const c = this.credit();
    if (c.view === 'OPERATOR') return c.payer.available;
    return c.supplier.available ?? c.payerAvailable;
  });

  /** La barra solo se dibuja cuando el backend entrega los tres tramos del mismo límite. */
  readonly bar = computed<Bar | null>(() => {
    const c = this.credit();
    if (c.view === 'OPERATOR') return { used: c.payer.used, reserved: c.payer.reserved, available: c.payer.available };
    const s = c.supplier;
    return s.available ? { used: s.used, reserved: s.reserved, available: s.available } : null;
  });
}
