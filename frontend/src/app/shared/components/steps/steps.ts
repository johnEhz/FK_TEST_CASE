import { ChangeDetectionStrategy, Component, input } from '@angular/core';

/** Nombres de los tres pasos del flujo (diseño I). Solo presentación: la página dice en cuál está. */
const STEP_LABELS = ['Elegir facturas', 'Revisar cotización', 'Confirmar'];

/** Indicador de pasos: tres segmentos en escritorio, "Paso N de 3" con barra de progreso en móvil. */
@Component({
  selector: 'app-steps',
  templateUrl: './steps.html',
  styleUrl: './steps.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Steps {
  /** Paso actual, de 1 a 3. */
  readonly current = input.required<1 | 2 | 3>();
  readonly labels = STEP_LABELS;
}
