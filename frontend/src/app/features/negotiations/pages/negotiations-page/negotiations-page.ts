import { ChangeDetectionStrategy, Component, OnInit, computed, inject, signal } from '@angular/core';

import { DisplayError, toDisplayError } from '../../../../core/api/api-error';
import { NegotiationPage, NegotiationStatus } from '../../../../core/api/models';
import { AuthService } from '../../../../core/auth/auth.service';
import { ErrorAlert } from '../../../../shared/components/error-alert/error-alert';
import { NegotiationsFilter } from '../../components/negotiations-filter/negotiations-filter';
import { NegotiationsTable } from '../../components/negotiations-table/negotiations-table';
import { NegotiationsService } from '../../services/negotiations.service';

export const PAGE_SIZE = 20;

const ALL_STATUSES: NegotiationStatus[] = [
  'QUOTED', 'CONFIRMED', 'DISBURSING', 'DISBURSED', 'DISBURSEMENT_FAILED', 'CANCELLED', 'EXPIRED', 'CLOSED',
];

/**
 * Lista de negociaciones (RF-05 del proveedor; RF-08 del operador: todas). El backend filtra por rol.
 * Para el operador destaca las DISBURSEMENT_FAILED, que se atienden desde el detalle.
 */
@Component({
  selector: 'app-negotiations-page',
  imports: [ErrorAlert, NegotiationsFilter, NegotiationsTable],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './negotiations-page.html',
  styleUrl: './negotiations-page.css',
})
export class NegotiationsPage implements OnInit {
  private readonly negotiations = inject(NegotiationsService);
  private readonly auth = inject(AuthService);

  readonly statuses = ALL_STATUSES;

  readonly isOperator = computed(() => this.auth.role() === 'OPERATOR');
  readonly data = signal<NegotiationPage | null>(null);
  readonly loading = signal(false);
  readonly error = signal<DisplayError | null>(null);
  readonly status = signal<NegotiationStatus | null>(null);
  readonly page = signal(1);
  readonly title = computed(() => (this.isOperator() ? 'Todas las negociaciones' : 'Mis negociaciones'));
  readonly emptyText = computed(() => (this.status() ? 'No hay negociaciones con ese estado.' : 'No hay negociaciones.'));

  ngOnInit(): void {
    this.load();
  }

  setStatus(value: string): void {
    this.status.set(value ? (value as NegotiationStatus) : null);
    this.page.set(1);
    this.load();
  }

  go(page: number): void {
    if (page < 1) return;
    this.page.set(page);
    this.load();
  }

  load(): void {
    this.loading.set(true);
    this.error.set(null);
    this.negotiations.list(this.page(), PAGE_SIZE, this.status()).subscribe({
      next: (p) => {
        this.data.set(p);
        this.loading.set(false);
      },
      error: (err: unknown) => {
        this.error.set(toDisplayError(err));
        this.loading.set(false);
      },
    });
  }
}
