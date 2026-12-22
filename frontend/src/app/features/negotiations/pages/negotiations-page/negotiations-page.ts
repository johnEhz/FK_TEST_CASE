import { CurrencyPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, OnInit, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';

import { DisplayError, toDisplayError } from '../../../../core/api/api-error';
import { NegotiationPage, NegotiationStatus } from '../../../../core/api/models';
import { AuthService } from '../../../../core/auth/auth.service';
import { ErrorAlert } from '../../../../shared/components/error-alert/error-alert';
import { BusinessDatePipe } from '../../../../shared/pipes/business-date-pipe';
import { NegotiationStatusPipe } from '../../../../shared/pipes/negotiation-status-pipe';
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
  imports: [CurrencyPipe, RouterLink, ErrorAlert, BusinessDatePipe, NegotiationStatusPipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './negotiations-page.html',
  styleUrl: './negotiations-page.css',
})
export class NegotiationsPage implements OnInit {
  private readonly negotiations = inject(NegotiationsService);
  private readonly auth = inject(AuthService);

  protected readonly statuses = ALL_STATUSES;

  readonly isOperator = computed(() => this.auth.role() === 'OPERATOR');
  readonly data = signal<NegotiationPage | null>(null);
  readonly loading = signal(false);
  readonly error = signal<DisplayError | null>(null);
  readonly status = signal<NegotiationStatus | null>(null);
  readonly page = signal(1);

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
