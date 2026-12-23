import { ChangeDetectionStrategy, Component, OnInit, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';

import { DisplayError, toDisplayError } from '../../../../core/api/api-error';
import { NegotiationPage, NegotiationStatus } from '../../../../core/api/models';
import { AuthService } from '../../../../core/auth/auth.service';
import { PdfDownloadButton } from '../../components/pdf-download-button/pdf-download-button';
import { Icon } from '../../../../shared/components/icon/icon';
import { ErrorAlert } from '../../../../shared/components/error-alert/error-alert';
import { Paginator } from '../../../../shared/components/paginator/paginator';
import { Skeleton } from '../../../../shared/components/skeleton/skeleton';
import { Spinner } from '../../../../shared/components/spinner/spinner';
import { enumParam, intParam, listQuery } from '../../../../shared/utils/list-query';
import { NegotiationsFilter } from '../../components/negotiations-filter/negotiations-filter';
import { NegotiationsTable } from '../../components/negotiations-table/negotiations-table';
import { NegotiationsService } from '../../services/negotiations.service';

export const PAGE_SIZE = 20;

const ALL_STATUSES: NegotiationStatus[] = [
  'QUOTED', 'CONFIRMED', 'DISBURSING', 'DISBURSED', 'DISBURSEMENT_FAILED', 'CANCELLED', 'EXPIRED', 'CLOSED',
];

/**
 * Lista de negociaciones (RF-05 del proveedor; RF-08 del operador: todas). El backend filtra por rol.
 * Estado, página y tamaño viven en la URL (?status=&page=&pageSize=), así que recargar conserva la vista.
 * Para el operador destaca las DISBURSEMENT_FAILED, que se atienden desde el detalle.
 */
@Component({
  selector: 'app-negotiations-page',
  imports: [ErrorAlert, Icon, PdfDownloadButton, NegotiationsFilter, NegotiationsTable, Paginator, Skeleton, Spinner],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './negotiations-page.html',
  styleUrl: './negotiations-page.css',
})
export class NegotiationsPage implements OnInit {
  private readonly negotiations = inject(NegotiationsService);
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);

  readonly statuses = ALL_STATUSES;

  readonly isOperator = computed(() => this.auth.role() === 'OPERATOR');
  readonly data = signal<NegotiationPage | null>(null);
  readonly loading = signal(false);
  readonly error = signal<DisplayError | null>(null);
  readonly status = signal<NegotiationStatus | null>(null);
  readonly page = signal(1);
  readonly pageSize = signal(PAGE_SIZE);
  readonly title = computed(() => (this.isOperator() ? 'Todas las negociaciones' : 'Mis negociaciones'));
  readonly emptyText = computed(() => (this.status() ? 'No hay negociaciones con ese estado.' : 'No hay negociaciones.'));

  ngOnInit(): void {
    const q = this.route.snapshot.queryParamMap;
    this.status.set(enumParam(q, 'status', ALL_STATUSES));
    this.page.set(intParam(q, 'page', 1, 1, 100000));
    this.pageSize.set(intParam(q, 'pageSize', PAGE_SIZE, 1, 100));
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

  setPageSize(size: number): void {
    this.pageSize.set(size);
    this.page.set(1);
    this.load();
  }

  load(): void {
    this.loading.set(true);
    this.error.set(null);
    this.syncUrl();
    this.negotiations.list(this.page(), this.pageSize(), this.status()).subscribe({
      next: (p) => {
        // Página más allá de la última (p. ej. URL vieja): se vuelve a la última que existe.
        if (p.items.length === 0 && p.totalPages > 0 && this.page() > p.totalPages) {
          this.page.set(p.totalPages);
          this.load();
          return;
        }
        this.data.set(p);
        this.loading.set(false);
      },
      error: (err: unknown) => {
        this.error.set(toDisplayError(err));
        this.loading.set(false);
      },
    });
  }

  private syncUrl(): void {
    const queryParams = listQuery({ status: this.status(), page: this.page(), pageSize: this.pageSize() }, PAGE_SIZE);
    void this.router.navigate([], { relativeTo: this.route, queryParams, queryParamsHandling: 'merge', replaceUrl: true });
  }
}
