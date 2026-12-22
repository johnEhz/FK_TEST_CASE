import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { RouterLink } from '@angular/router';

/**
 * Acciones de la cotización: confirmar, simular de nuevo o ver la negociación ya confirmada.
 * Componente de presentación: emite la intención; la página decide y llama a la API.
 */
@Component({
  selector: 'app-quote-actions',
  imports: [RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './quote-actions.html',
  styleUrl: './quote-actions.css',
})
export class QuoteActions {
  readonly quoteId = input.required<string>();
  readonly confirmed = input(false);
  /** La cotización venció o el backend la rechazó: solo queda simular de nuevo. */
  readonly invalid = input(false);
  readonly confirming = input(false);
  readonly confirm = output<void>();
  readonly resimulate = output<void>();
  readonly finish = output<void>();

  readonly confirmLabel = computed(() => (this.confirming() ? 'Confirmando.' : 'Confirmar negociación'));
}