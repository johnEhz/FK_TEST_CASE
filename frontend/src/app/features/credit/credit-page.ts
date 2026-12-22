import { ChangeDetectionStrategy, Component, OnInit, inject, signal } from '@angular/core';

import { DisplayError, toDisplayError } from '../../core/api/api-error';
import { ApiService } from '../../core/api/api.service';
import { CreditView } from '../../core/api/models';
import { CreditPanel } from '../../shared/credit-panel';
import { ErrorAlert } from '../../shared/error-alert';

/** Vista del cupo para el operador (RF-07, RF-F6): pagador completo y todos los proveedores. */
@Component({
  selector: 'app-credit-page',
  imports: [CreditPanel, ErrorAlert],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="card" aria-labelledby="credit-title" [attr.aria-busy]="loading()">
      <div class="row-between">
        <h1 id="credit-title">Cupo</h1>
        <button type="button" class="btn btn-secondary" (click)="load()" [disabled]="loading()">Actualizar</button>
      </div>
      <!-- Solo una línea de estado y el error se anuncian; la tabla queda fuera (B-05). -->
      <div aria-live="polite" class="live">
        @if (loading()) {
          <p>Cargando cupo…</p>
        } @else if (error(); as e) {
          <app-error-alert [error]="e" retryLabel="Reintentar" (retry)="load()" />
        } @else if (credit()) {
          <p class="visually-hidden">Cupo actualizado.</p>
        } @else {
          <p>No hay datos de cupo.</p>
        }
      </div>
      @if (credit(); as c) {
        <app-credit-panel [credit]="c" />
      }
    </section>
  `,
})
export class CreditPage implements OnInit {
  private readonly api = inject(ApiService);
  readonly credit = signal<CreditView | null>(null);
  readonly loading = signal(false);
  readonly error = signal<DisplayError | null>(null);

  ngOnInit(): void {
    this.load();
  }

  load(): void {
    this.loading.set(true);
    this.error.set(null);
    this.api.getCredit().subscribe({
      next: (c) => {
        this.credit.set(c);
        this.loading.set(false);
      },
      error: (err: unknown) => {
        this.error.set(toDisplayError(err));
        this.loading.set(false);
      },
    });
  }
}
