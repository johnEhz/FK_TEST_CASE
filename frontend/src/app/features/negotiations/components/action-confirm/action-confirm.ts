import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';

/**
 * Confirmación de una acción que no se puede deshacer (cancelar, reintentar, cerrar).
 * Componente de presentación: no llama a la API; emite `confirmed` o `dismissed`.
 * Mientras `busy` es verdadero los botones quedan deshabilitados (anti doble envío).
 */
@Component({
  selector: 'app-action-confirm',
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './action-confirm.html',
  styleUrl: './action-confirm.css',
})
export class ActionConfirm {
  readonly title = input.required<string>();
  readonly detail = input.required<string>();
  readonly confirmLabel = input.required<string>();
  readonly busy = input(false);
  readonly confirmed = output<void>();
  readonly dismissed = output<void>();
}
