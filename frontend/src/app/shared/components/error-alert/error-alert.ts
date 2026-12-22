import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';

import { DisplayError } from '../../../core/api/api-error';

/**
 * Error con el mensaje del backend y su correlationId, más el motivo de cada factura o campo
 * cuando el backend los envía. Sin rol propio: quien lo usa lo pone dentro de una región
 * `aria-live="polite"`, para que no se anuncie dos veces.
 */
@Component({
  selector: 'app-error-alert',
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './error-alert.html',
  styleUrl: './error-alert.css',
})
export class ErrorAlert {
  readonly error = input.required<DisplayError>();
  readonly retryLabel = input<string | null>(null);
  readonly retry = output<void>();
}
