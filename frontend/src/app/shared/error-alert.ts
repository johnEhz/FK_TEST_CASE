import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';

import { DisplayError } from '../core/api/api-error';

/** Error con el mensaje del backend y su correlationId. Anunciado por lectores de pantalla. */
@Component({
  selector: 'app-error-alert',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="alert alert-error" role="alert">
      <p class="alert-message">{{ error().message }}</p>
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
