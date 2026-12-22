import { ChangeDetectionStrategy, Component, ElementRef, inject, input, signal } from '@angular/core';

let nextId = 0;

/**
 * Tooltip con ícono de información. Abre con hover, foco o toque (clic); cierra con Escape, al salir y al tocar fuera.
 * El contenido va proyectado (`<ng-content>`) y se asocia al botón con aria-describedby. El panel se desplaza en
 * horizontal para no salirse de la pantalla (360 px). Presentación pura.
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
    '(document:click)': 'onDocumentClick($event)',
  },
})
export class Tooltip {
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);

  /** Nombre accesible del botón. */
  readonly label = input('Más información');
  /** Id del panel; la página puede referenciarlo con aria-describedby. */
  readonly tipId = input(`tip-${nextId++}`);

  readonly open = signal(false);
  /** true cuando ya hubo un clic con el panel abierto: el siguiente clic lo cierra. Mouseleave, blur y Escape tambien lo cierran. */
  private closesOnNextClick = false;
  /** Desplazamiento horizontal (px) que mantiene el panel dentro de la ventana. */
  readonly shift = signal(0);

  show(): void {
    if (this.open()) return;
    this.open.set(true);
    queueMicrotask(() => this.fit());
  }

  close(): void {
    this.open.set(false);
    this.closesOnNextClick = false;
    this.shift.set(0);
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

  onDocumentClick(ev: Event): void {
    if (this.open() && !this.host.nativeElement.contains(ev.target as Node)) this.close();
  }

  private fit(): void {
    const tip = this.host.nativeElement.querySelector<HTMLElement>('[role="tooltip"]');
    if (!tip) return;
    const margin = 8;
    const rect = tip.getBoundingClientRect();
    const vw = document.documentElement.clientWidth;
    const base = rect.left - this.shift();
    let dx = 0;
    if (base + rect.width > vw - margin) dx = vw - margin - (base + rect.width);
    if (base + dx < margin) dx = margin - base;
    this.shift.set(Math.round(dx));
  }
}
