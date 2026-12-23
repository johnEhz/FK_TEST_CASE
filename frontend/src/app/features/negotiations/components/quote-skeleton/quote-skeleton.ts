import { ChangeDetectionStrategy, Component } from '@angular/core';

/**
 * Esqueleto de la cotización mientras el backend la genera: título, subtítulo, filas con la forma de la tabla y totales.
 * Decorativo (aria-hidden); la página que lo usa anuncia el estado en su región aria-live.
 */
@Component({
  selector: 'app-quote-skeleton',
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './quote-skeleton.html',
  styleUrl: './quote-skeleton.css',
})
export class QuoteSkeleton {
  readonly rows = [0, 1, 2];
}
