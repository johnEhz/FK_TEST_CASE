import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  afterNextRender,
  inject,
  input,
  output,
  viewChild,
} from '@angular/core';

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
  private readonly titleRef = viewChild.required<ElementRef<HTMLElement>>('titleEl');
  /** Elemento que tenía el foco al abrir; recibe el foco al cerrar (B-03). */
  private readonly opener = document.activeElement as HTMLElement | null;

  readonly title = input.required<string>();
  readonly detail = input.required<string>();
  readonly confirmLabel = input.required<string>();
  readonly busy = input(false);
  readonly confirmed = output<void>();
  readonly dismissed = output<void>();

  constructor() {
    afterNextRender(() => this.titleRef().nativeElement.focus());
    inject(DestroyRef).onDestroy(() => {
      // Si quien abrió ya no existe (por ejemplo su botón se ocultó), el foco va al contenido principal.
      const target = this.opener && this.opener.isConnected ? this.opener : document.getElementById('main');
      target?.focus();
    });
  }

  onKeydown(event: KeyboardEvent): void {
    if (event.key === 'Escape' && !this.busy()) {
      event.stopPropagation();
      this.dismissed.emit();
    }
  }
}
