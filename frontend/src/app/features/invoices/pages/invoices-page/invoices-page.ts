import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, OnInit, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { forkJoin } from 'rxjs';

import { DisplayError, toDisplayError } from '../../../../core/api/api-error';
import { CreditView, InvoiceList } from '../../../../core/api/models';
import { IdempotencyKeyStore } from '../../../../core/services/idempotency-key.store';
import { QuoteStore } from '../../../../core/services/quote.store';
import { CreditPanel } from '../../../../shared/components/credit-panel/credit-panel';
import { CreditStrip } from '../../../../shared/components/credit-strip/credit-strip';
import { ErrorAlert } from '../../../../shared/components/error-alert/error-alert';
import { Steps } from '../../../../shared/components/steps/steps';
import { CreditService } from '../../../credit/services/credit.service';
import { NegotiationsService } from '../../../negotiations/services/negotiations.service';
import { InvoiceTable } from '../../components/invoice-table/invoice-table';
import { InvoicesService } from '../../services/invoices.service';
import { MAX_SELECTION } from './max-selection';

/**
 * Facturas del proveedor con elegibilidad del backend (RF-F2) y cupo visible (RF-F6).
 * Solo las elegibles se pueden seleccionar; las demás muestran el motivo según el código del backend.
 */
@Component({
  selector: 'app-invoices-page',
  imports: [CreditPanel, CreditStrip, ErrorAlert, InvoiceTable, Steps],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './invoices-page.html',
  styleUrl: './invoices-page.css',
})
export class InvoicesPage implements OnInit {
  private readonly invoicesApi = inject(InvoicesService);
  private readonly credits = inject(CreditService);
  private readonly negotiations = inject(NegotiationsService);
  private readonly keys = inject(IdempotencyKeyStore);
  private readonly quotes = inject(QuoteStore);
  private readonly router = inject(Router);
  readonly simulating = signal(false);
  readonly simError = signal<DisplayError | null>(null);
  readonly max = MAX_SELECTION;
  readonly invoices = signal<InvoiceList | null>(null);
  readonly credit = signal<CreditView | null>(null);
  readonly loading = signal(false);
  readonly error = signal<DisplayError | null>(null);
  readonly selected = signal<ReadonlySet<string>>(new Set());
  readonly selectedCount = computed(() => this.selected().size);
  readonly limitReached = computed(() => this.selected().size >= MAX_SELECTION);
  readonly simulateLabel = computed(() => (this.simulating() ? 'Simulando…' : 'Simular'));

  ngOnInit(): void {
    this.load();
  }

  load(): void {
    this.loading.set(true);
    this.error.set(null);
    forkJoin({ invoices: this.invoicesApi.list(), credit: this.credits.get() }).subscribe({
      next: ({ invoices, credit }) => {
        this.invoices.set(invoices);
        this.credit.set(credit);
        // Conserva solo la selección que sigue siendo elegible según el backend.
        const eligible = new Set(invoices.items.filter((i) => i.eligible).map((i) => i.id));
        this.selected.update((s) => new Set([...s].filter((id) => eligible.has(id))));
        this.loading.set(false);
      },
      error: (err: unknown) => {
        this.error.set(toDisplayError(err));
        this.loading.set(false);
      },
    });
  }

  isSelected(id: string): boolean {
    return this.selected().has(id);
  }

  toggle(id: string): void {
    const inv = this.invoices()?.items.find((i) => i.id === id);
    if (!inv?.eligible) return;
    this.selected.update((s) => {
      const next = new Set(s);
      if (next.has(id)) next.delete(id);
      else if (next.size < MAX_SELECTION) next.add(id);
      return next;
    });
  }

  /** Envía solo los ids elegidos (RN-19). El backend calcula y valida todo (RF-F3). */
  simulate(): void {
    if (this.simulating() || this.selectedCount() === 0) return;
    const ids = [...this.selected()].sort();
    // Mismo lote tras una falla de red: misma clave. Con respuesta del servidor, el intento termina.
    const intent = 'simulate:' + ids.join(',');
    this.simulating.set(true);
    this.simError.set(null);
    this.negotiations.simulate(ids, intent).subscribe({
      next: (quote) => {
        this.keys.clear(intent);
        this.quotes.save(quote, Date.now());
        this.simulating.set(false);
        void this.router.navigate(['/quote']);
      },
      error: (err: unknown) => {
        if (!(err instanceof HttpErrorResponse) || err.status !== 0) this.keys.clear(intent);
        this.simError.set(toDisplayError(err));
        this.simulating.set(false);
      },
    });
  }
}
