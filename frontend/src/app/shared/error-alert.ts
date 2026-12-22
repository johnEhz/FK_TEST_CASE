import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';

import { DisplayError } from '../core/api/api-error';

/**
 * Error con el mensaje del backend y su correlationId, más el motivo de cada factura o campo
 * cuando el backend los envía. Sin rol propio: quien lo usa lo pone dentro de una región
 * `aria-live="polite"`, para que no se anuncie dos veces.
 */
@Component({
  selector: 'app-error-alert',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="alert alert-error">
      <p class="alert-message">{{ error().message }}</p>
      @if (error().body?.invoices?.length) {
        <ul class="reasons">
          @for (r of error().body?.invoices; track $index) {
            <li><strong>{{ r.invoiceId }}</strong>: {{ r.message }}</li>
          }
        </ul>
      }
      @if (error().body?.fields?.length) {
        <ul class="reasons">
          @for (f of error().body?.fields; track $index) {
            <li>{{ f.message }}</li>
          }
        </ul>
      }
      @if (error().correlationId) {
        <p class="alert-meta">Identificador de correlación: <code>{{ error().correlationId }}</code></p>
      }
      @if (retryLabel()) {
        <button type="button" class="btn btn-secondary" (click)="retry.emit()">{{ retryLabel() }}</button>
      }
    </div>
  `,
})
export class ErrorAlert {
  readonly error = input.required<DisplayError>();
  readonly retryLabel = input<string | null>(null);
  readonly retry = output<void>();
}
