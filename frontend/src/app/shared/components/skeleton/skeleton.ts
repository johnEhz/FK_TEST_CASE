import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

/**
 * Filas de esqueleto para tablas y tarjetas mientras carga. Decorativo: el contenedor padre lleva
 * aria-busy y la línea de estado en aria-live.
 */
@Component({
  selector: 'app-skeleton',
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './skeleton.html',
  styleUrl: './skeleton.css',
})
export class Skeleton {
  readonly rows = input(5);
  readonly cols = input(4);

  readonly rowList = computed(() => Array.from({ length: this.rows() }, (_, i) => i));
  readonly colList = computed(() => Array.from({ length: this.cols() }, (_, i) => i));
}
