import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, OnInit, computed, effect, inject, signal, untracked } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { BehaviorSubject, Subscription, firstValueFrom } from 'rxjs';

import { DisplayError, toDisplayError } from '../../../../core/api/api-error';
import { CreditView, Invoice, InvoiceDisplayStatus, InvoiceList, InvoiceSelectionSummary } from '../../../../core/api/models';
import { DialogService } from '../../../../core/ui/dialog.service';
import { SummaryState } from '../../../../core/ui/dialog-content';
import { IdempotencyKeyStore } from '../../../../core/services/idempotency-key.store';
import { QuoteStore } from '../../../../core/services/quote.store';
import { CreditPanel } from '../../../../shared/components/credit-panel/credit-panel';
import { CreditStrip } from '../../../../shared/components/credit-strip/credit-strip';
import { ErrorAlert } from '../../../../shared/components/error-alert/error-alert';
import { Icon } from '../../../../shared/components/icon/icon';
import { Paginator } from '../../../../shared/components/paginator/paginator';
import { Skeleton } from '../../../../shared/components/skeleton/skeleton';
import { Spinner } from '../../../../shared/components/spinner/spinner';
import { Steps } from '../../../../shared/components/steps/steps';
import { enumParam, intParam, listQuery } from '../../../../shared/utils/list-query';
import { CreditService } from '../../../credit/services/credit.service';
import { NegotiationsService } from '../../../negotiations/services/negotiations.service';
import { INVOICE_STATUSES, InvoicesFilter } from '../../components/invoices-filter/invoices-filter';
import { InvoiceTable } from '../../components/invoice-table/invoice-table';
import { SelectionPanel } from '../../components/selection-panel/selection-panel';
import { InvoicesService } from '../../services/invoices.service';
import { SelectionSummaryService } from '../../services/selection-summary.service';
import { MAX_SELECTION } from './max-selection';
import { PROVIDER_QUOTE } from '../../../../core/auth/role-routes';

export const PAGE_SIZE = 20;

/**
 * Facturas del proveedor con elegibilidad del backend (RF-F2) y cupo visible (RF-F6).
 * Solo las elegibles se pueden seleccionar; las demás muestran el motivo según el código del backend.
 */
@Component({
  selector: 'app-invoices-page',
  imports: [CreditPanel, CreditStrip, ErrorAlert, Icon, InvoicesFilter, InvoiceTable, Paginator, SelectionPanel, Skeleton, Spinner, Steps],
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
  private readonly dialogs = inject(DialogService);
  private readonly route = inject(ActivatedRoute);
  readonly simulating = signal(false);
  /** La ventana de confirmación está abierta: evita abrir otra con un segundo clic. */
  private asking = false;
  readonly simError = signal<DisplayError | null>(null);
  readonly max = MAX_SELECTION;
  readonly invoices = signal<InvoiceList | null>(null);
  readonly credit = signal<CreditView | null>(null);
  readonly loading = signal(false);
  readonly error = signal<DisplayError | null>(null);
  readonly status = signal<InvoiceDisplayStatus | null>(null);
  readonly page = signal(1);
  readonly pageSize = signal(PAGE_SIZE);
  readonly emptyText = computed(() => {
    if (this.status()) return 'No hay facturas con ese estado.';
    return 'No tiene facturas.';
  });
  readonly selected = signal<ReadonlySet<string>>(new Set());
  readonly selectedCount = computed(() => this.selected().size);
  readonly limitReached = computed(() => this.selected().size >= MAX_SELECTION);
  /** Facturas vistas en cualquier página, tal como las dio la API. Permite listar las elegidas aunque cambie la página o el filtro. */
  private readonly known = signal<ReadonlyMap<string, Invoice>>(new Map());
  /** Facturas elegidas con sus datos de la API, ordenadas por id. No suma montos. */
  readonly picked = computed<Invoice[]>(() =>
    [...this.selected()].sort().flatMap((id) => {
      const inv = this.known().get(id);
      return inv ? [inv] : [];
    }),
  );

  private readonly summaries = inject(SelectionSummaryService);
  private summarySub: Subscription | null = null;
  /** Estado del resumen de la selección ACTUAL (valor total y cupo del backend). Nulo si no hay selección. */
  readonly summaryState = signal<SummaryState | null>(null);
  /** Mismo estado como flujo, para que el modal "¿Simular?" lo siga mientras está abierto. */
  private readonly state$ = new BehaviorSubject<SummaryState>({ status: 'loading' });
  private readonly summaryTick = signal(0);
  /** Resumen listo; nulo mientras llega o si falló. */
  readonly summary = computed<InvoiceSelectionSummary | null>(() => {
    const s = this.summaryState();
    return s?.status === 'ready' ? s.summary : null;
  });
  /** El resumen de la selección actual aún no llegó: "Simular" espera. */
  readonly summaryLoading = computed(() => this.summaryState()?.status === 'loading');

  constructor() {
    effect(() => {
      const ids = [...this.selected()].sort();
      this.summaryTick();
      untracked(() => {
        // Al cambiar la selección se cancela la petición anterior: una respuesta vieja nunca pisa a la actual.
        this.summarySub?.unsubscribe();
        if (ids.length === 0) {
          this.setState(null);
          return;
        }
        this.setState({ status: 'loading' });
        this.summarySub = this.summaries.get(ids).subscribe({
          next: (s) => this.setState({ status: 'ready', summary: s }),
          error: (err: unknown) => {
            const e = toDisplayError(err);
            this.setState({ status: 'error', error: { message: e.message, correlationId: e.correlationId } });
          },
        });
      });
    });
  }

  private setState(s: SummaryState | null): void {
    this.summaryState.set(s);
    if (s) this.state$.next(s);
  }

  /** Vuelve a pedir el resumen de la selección actual. */
  retrySummary(): void {
    this.summaryTick.update((n) => n + 1);
  }

  ngOnInit(): void {
    const q = this.route.snapshot.queryParamMap;
    this.status.set(enumParam(q, 'status', INVOICE_STATUSES));
    this.page.set(intParam(q, 'page', 1, 1, 100000));
    this.pageSize.set(intParam(q, 'pageSize', PAGE_SIZE, 1, 100));
    this.load();
  }

  /** Recarga la lista y el cupo (Actualizar, reintento). */
  load(): void {
    this.loadCredit();
    this.loadInvoices();
  }

  setStatus(value: string): void {
    this.status.set(value ? (value as InvoiceDisplayStatus) : null);
    this.page.set(1);
    this.loadInvoices();
  }

  go(page: number): void {
    if (page < 1) return;
    this.page.set(page);
    this.loadInvoices();
  }

  setPageSize(size: number): void {
    this.pageSize.set(size);
    this.page.set(1);
    this.loadInvoices();
  }

  private loadCredit(): void {
    this.credits.get().subscribe({
      next: (credit) => this.credit.set(credit),
      error: (err: unknown) => this.error.set(toDisplayError(err)),
    });
  }

  private loadInvoices(): void {
    this.loading.set(true);
    this.error.set(null);
    this.syncUrl();
    const query = { status: this.status(), page: this.page(), pageSize: this.pageSize() };
    this.invoicesApi.list(query).subscribe({
      next: (invoices) => {
        // Página más allá de la última (p. ej. URL vieja): se vuelve a la última que existe.
        if (invoices.items.length === 0 && invoices.totalPages > 0 && this.page() > invoices.totalPages) {
          this.page.set(invoices.totalPages);
          this.loadInvoices();
          return;
        }
        this.invoices.set(invoices);
        this.known.update((m) => new Map([...m, ...invoices.items.map((i): [string, Invoice] => [i.id, i])]));
        // La selección sobrevive al cambio de página. Solo se quita lo visible que dejó de ser elegible.
        const ineligibleHere = new Set(invoices.items.filter((i) => i.displayStatus !== 'ELIGIBLE').map((i) => i.id));
        this.selected.update((s) => new Set([...s].filter((id) => !ineligibleHere.has(id))));
        this.loading.set(false);
      },
      error: (err: unknown) => {
        this.error.set(toDisplayError(err));
        this.loading.set(false);
      },
    });
  }

  private syncUrl(): void {
    const queryParams = listQuery(
      { status: this.status(), page: this.page(), pageSize: this.pageSize() },
      PAGE_SIZE,
    );
    void this.router.navigate([], { relativeTo: this.route, queryParams: { ...queryParams, eligible: null }, queryParamsHandling: 'merge', replaceUrl: true });
  }
  isSelected(id: string): boolean {
    return this.selected().has(id);
  }

  toggle(id: string): void {
    const inv = this.invoices()?.items.find((i) => i.id === id);
    if (inv?.displayStatus !== 'ELIGIBLE') return;
    this.selected.update((s) => {
      const next = new Set(s);
      if (next.has(id)) next.delete(id);
      else if (next.size < MAX_SELECTION) next.add(id);
      return next;
    });
  }

  /** Quita una factura de la selección desde la bandeja. */
  deselect(id: string): void {
    this.selected.update((s) => new Set([...s].filter((x) => x !== id)));
  }

  /** Vacía la selección. */
  clearSelection(): void {
    this.selected.set(new Set());
  }

  /** Marca (hasta el máximo) o desmarca las facturas elegibles de la página visible. Solo maneja ids. */
  selectVisible(checked: boolean): void {
    const ids = (this.invoices()?.items ?? []).filter((i) => i.displayStatus === 'ELIGIBLE').map((i) => i.id);
    this.selected.update((s) => {
      const next = new Set(s);
      for (const id of ids) {
        if (!checked) next.delete(id);
        else if (next.size < MAX_SELECTION) next.add(id);
      }
      return next;
    });
  }

  /** Envía solo los ids elegidos (RN-19). El backend calcula y valida todo (RF-F3). */
  async simulate(): Promise<void> {
    if (this.simulating() || this.asking || this.selectedCount() === 0) return;
    const ids = [...this.selected()].sort();
    this.asking = true;
    // Mismo lote tras una falla de red: misma clave. Con respuesta del servidor, el intento termina.
    const intent = 'simulate:' + ids.join(',');
    this.simError.set(null);
    // El modal queda abierto con el botón cargando hasta que llega la cotización. Si falla, muestra el error y deja reintentar.
    const run = async (): Promise<void> => {
      this.simulating.set(true);
      try {
        const quote = await firstValueFrom(this.negotiations.simulate(ids, intent));
        this.keys.clear(intent);
        this.quotes.save(quote, Date.now());
      } catch (err: unknown) {
        if (!(err instanceof HttpErrorResponse) || err.status !== 0) this.keys.clear(intent);
        throw toDisplayError(err);
      } finally {
        this.simulating.set(false);
      }
    };
    const accepted = await this.dialogs.confirmSimulation(ids.length, this.state$, () => this.retrySummary(), run);
    this.asking = false;
    if (accepted) void this.router.navigate([PROVIDER_QUOTE]);
  }
}
