import { ChangeDetectionStrategy, Component, ElementRef, inject, input, signal } from '@angular/core';

let nextId = 0;

/**
 * Tooltip con ícono de información. Abre con hover, foco o toque (clic); cierra con Escape, al salir y al tocar fuera.
 * El contenido va proyectado (`<ng-content>`) y se asocia al botón con aria-describedby. El panel se abre en el flujo,
 * bajo el icono, y empuja el contenido: nunca tapa texto. Presentación pura.
 */
@Component({
  selector: 'app-tooltip',
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './tooltip.html',
  styleUrl: './tooltip.css',
  host: {
    '(keydown.escape)': 'close()',
    '(mouseenter)': 'show()',
    '(mouseleave)': 'close()',
    '[class.is-open]': 'open()',
    '[class.overlay]': "placement() === 'overlay'",
    '[class.up]': 'flipUp()',
    '[style.--tip-room.px]': 'room()',
    '(document:click)': 'onDocumentClick($event)',
  },
})
export class Tooltip {
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);

  /** Nombre accesible del botón. */
  readonly label = input('Más información');
  /** Id del panel; la página puede referenciarlo con aria-describedby. */
  readonly tipId = input(`tip-${nextId++}`);

  /**
   * `inline` (por defecto): el panel va en el flujo, bajo el icono (lista de facturas, no tapa el vencimiento).
   * `overlay`: el panel flota sobre el contenido, sin mover nada (cotizacion).
   */
  readonly placement = input<'inline' | 'overlay'>('inline');

  /**
   * Solo en `overlay`: selector del ancestro cuyo borde derecho limita el ancho del panel (p. ej. la celda de estado,
   * para no tapar la columna de vencimiento). Sin valor, solo limita la ventana.
   */
  readonly boundary = input('');

  readonly open = signal(false);
  /** Overlay: abre hacia arriba cuando abajo no cabe (ultima fila visible). */
  readonly flipUp = signal(false);
  /** Overlay: ancho maximo disponible en px (0 = sin limite propio). */
  readonly room = signal(0);
  /** true cuando ya hubo un clic con el panel abierto: el siguiente clic lo cierra. Mouseleave, blur y Escape tambien lo cierran. */
  private closesOnNextClick = false;

  show(): void {
    if (this.open()) return;
    this.measure();
    this.open.set(true);
  }

  close(): void {
    this.open.set(false);
    this.closesOnNextClick = false;
  }

  /**
   * Clic o toque. Si el panel ya se abrio por hover o foco, el primer clic no lo cierra;
   * el siguiente clic lo cierra. Asi el toque en pantallas tactiles (foco y luego clic) no lo cierra al instante.
   */
  toggle(): void {
    if (!this.open()) {
      this.show();
      this.closesOnNextClick = true;
    } else if (!this.closesOnNextClick) {
      this.closesOnNextClick = true;
    } else {
      this.close();
    }
  }

  /** Overlay: decide hacia donde abre y cuanto ancho tiene. Solo lee medidas del DOM. */
  private measure(): void {
    if (this.placement() !== 'overlay') return;
    const rect = this.host.nativeElement.getBoundingClientRect();
    const vh = window.innerHeight || document.documentElement.clientHeight;
    const vw = window.innerWidth || document.documentElement.clientWidth;
    this.flipUp.set(vh - rect.bottom < 140 && rect.top > 140);
    let right = vw - 12;
    const sel = this.boundary();
    const limit = sel ? this.host.nativeElement.closest(sel) : null;
    if (limit) right = Math.min(right, limit.getBoundingClientRect().right);
    this.room.set(Math.max(140, Math.floor(right - rect.left)));
  }

  onDocumentClick(ev: Event): void {
    if (this.open() && !this.host.nativeElement.contains(ev.target as Node)) this.close();
  }
}
