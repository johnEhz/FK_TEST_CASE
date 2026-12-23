import { HttpErrorResponse } from '@angular/common/http';
import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  OnDestroy,
  OnInit,
  computed,
  inject,
  signal,
} from '@angular/core';
import { Router, RouterLink } from '@angular/router';

import { DisplayError, isDefinitiveRejection, toDisplayError } from '../../../../core/api/api-error';
import { CreditView } from '../../../../core/api/models';
import { hasShortfall } from '../../../../core/api/credit-shortfall';
import { DialogService } from '../../../../core/ui/dialog.service';
import { IdempotencyKeyStore } from '../../../../core/services/idempotency-key.store';
import { QuoteStore } from '../../../../core/services/quote.store';
import { StoredQuote } from '../../../../core/services/stored-quote';
import { Icon } from '../../../../shared/components/icon/icon';
import { CreditPanel } from '../../../../shared/components/credit-panel/credit-panel';
import { ErrorAlert } from '../../../../shared/components/error-alert/error-alert';
import { Steps } from '../../../../shared/components/steps/steps';
import { NegotiationStatusPipe } from '../../../../shared/pipes/negotiation-status-pipe';
import { CreditService } from '../../../credit/services/credit.service';
import { CreditImpactView } from '../../components/credit-impact/credit-impact';
import { QuoteActions } from '../../components/quote-actions/quote-actions';
import { QuoteHeader } from '../../components/quote-header/quote-header';
import { QuoteTotals } from '../../components/quote-totals/quote-totals';
import { ItemsTable } from '../../components/items-table/items-table';
import { NegotiationsService } from '../../services/negotiations.service';
import { confirmIntent } from './confirm-intent';
import { PROVIDER_HOME } from '../../../../core/auth/role-routes';

/** Códigos que significan que la cotización ya no sirve y hay que simular de nuevo. */
const RESIMULATE_CODES = new Set(['QUOTE_EXPIRED', 'INVOICES_NOT_ELIGIBLE', 'NOT_FOUND']);

/**
 * Cotización con el desglose del backend y su vigencia restante (RF-F3), y confirmación sin doble envío (RF-F4).
 * No calcula dinero: muestra los textos decimales del backend con CurrencyPipe USD.
 */
@Component({
  selector: 'app-quote-page',
  imports: [RouterLink, Icon, CreditImpactView, CreditPanel, ErrorAlert, ItemsTable, QuoteActions, QuoteHeader, QuoteTotals, Steps, NegotiationStatusPipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './quote-page.html',
  styleUrl: './quote-page.css',
})
export class QuotePage implements OnInit, OnDestroy {
  private readonly negotiations = inject(NegotiationsService);
  private readonly credits = inject(CreditService);
  private readonly quotes = inject(QuoteStore);
  private readonly keys = inject(IdempotencyKeyStore);
  private readonly router = inject(Router);
  private readonly dialogs = inject(DialogService);
  /** Ventana de confirmación abierta: evita abrir otra con un segundo clic. */
  private asking = false;

  readonly stored = signal<StoredQuote | null>(this.quotes.load());
  readonly now = signal(Date.now());
  readonly confirming = signal(false);
  readonly error = signal<DisplayError | null>(null);
  readonly credit = signal<CreditView | null>(null);

  readonly confirmed = computed(() => {
    const s = this.stored()?.quote.status;
    return s !== undefined && s !== 'QUOTED' && s !== 'EXPIRED';
  });
  readonly remainingMs = computed(() => Math.max(0, (this.stored()?.deadlineMs ?? 0) - this.now()));
  readonly expired = computed(
    () => this.stored()?.quote.status === 'EXPIRED' || (!this.confirmed() && this.remainingMs() === 0),
  );
  /** El backend dice que el cupo no alcanza: no se puede confirmar. */
  readonly insufficient = computed(() => {
    const ci = this.stored()?.quote.creditImpact;
    return !!ci && hasShortfall(ci);
  });
  readonly mustResimulate = computed(() => RESIMULATE_CODES.has(this.error()?.code ?? ''));
  readonly canRetry = computed(() => {
    const code = this.error()?.code;
    return code === 'NETWORK_ERROR' || code === 'REQUEST_IN_PROGRESS' || code === 'INTERNAL_ERROR';
  });

  constructor() {
    const timer = setInterval(() => this.now.set(Date.now()), 1000);
    inject(DestroyRef).onDestroy(() => clearInterval(timer));
  }

  ngOnInit(): void {
    this.loadCredit();
  }

  async confirm(): Promise<void> {
    const s = this.stored();
    if (!s || this.confirming() || this.asking || this.confirmed() || this.expired() || this.insufficient()) return;
    this.asking = true;
    const accepted = await this.dialogs.confirmNegotiation(s.quote);
    this.asking = false;
    if (!accepted) return;
    this.confirming.set(true);
    this.error.set(null);
    // La misma clave para este intento lógico en doble clic, recarga o reintento (RF-F4).
    this.negotiations.confirm(s.quote.id, confirmIntent(s.quote.id)).subscribe({
      next: (n) => {
        this.quotes.update(n);
        // El intento de confirmación terminó con respuesta definitiva: la clave ya no se necesita (B-07).
        this.keys.clear(confirmIntent(n.id));
        this.stored.set(this.quotes.load());
        this.confirming.set(false);
        this.dialogs.success('Negociación confirmada. El desembolso sigue en curso.');
        this.loadCredit();
      },
      error: (err: unknown) => {
        const shown = toDisplayError(err);
        // Rechazo definitivo (por ejemplo cupo insuficiente): el siguiente clic es un intento nuevo con clave nueva.
        if (isDefinitiveRejection(err)) this.keys.clear(confirmIntent(s.quote.id));
        this.error.set(shown);
        this.dialogs.error(shown);
        this.confirming.set(false);
        if (err instanceof HttpErrorResponse && err.status !== 0) this.loadCredit();
      },
    });
  }

  /** Al salir de la vista con la negociación ya confirmada, no queda la cotización en sessionStorage (B-07). */
  ngOnDestroy(): void {
    if (this.confirmed()) this.finish();
  }

  resimulate(): void {
    this.finish();
    void this.router.navigate([PROVIDER_HOME]);
  }

  /** Termina el intento lógico: la próxima cotización usará claves nuevas. */
  finish(): void {
    const s = this.stored();
    if (s) this.keys.clear(confirmIntent(s.quote.id));
    this.quotes.clear();
  }

  private loadCredit(): void {
    this.credits.get().subscribe({
      next: (c) => this.credit.set(c),
      error: () => undefined,
    });
  }
}
