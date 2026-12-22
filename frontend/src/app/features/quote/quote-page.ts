import { CurrencyPipe, PercentPipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  OnInit,
  computed,
  inject,
  signal,
} from '@angular/core';
import { Router, RouterLink } from '@angular/router';

import { DisplayError, toDisplayError } from '../../core/api/api-error';
import { ApiService } from '../../core/api/api.service';
import { CreditView } from '../../core/api/models';
import { IdempotencyKeyStore } from '../../core/http/idempotency-key.store';
import { QuoteStore, StoredQuote } from '../../core/negotiation/quote.store';
import { CreditPanel } from '../../shared/credit-panel';
import { ErrorAlert } from '../../shared/error-alert';

export function confirmIntent(negotiationId: string): string {
  return `confirm:${negotiationId}`;
}

/** Códigos que significan que la cotización ya no sirve y hay que simular de nuevo. */
const RESIMULATE_CODES = new Set(['QUOTE_EXPIRED', 'INVOICES_NOT_ELIGIBLE', 'NOT_FOUND']);

/**
 * Cotización con el desglose del backend y su vigencia restante (RF-F3), y confirmación sin doble envío (RF-F4).
 * No calcula dinero: muestra los textos decimales del backend con CurrencyPipe USD.
 */
@Component({
  selector: 'app-quote-page',
  imports: [CurrencyPipe, PercentPipe, RouterLink, CreditPanel, ErrorAlert],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (stored(); as s) {
      @let q = s.quote;
      <section class="card" aria-labelledby="quote-title">
        <div class="row-between">
          <h1 id="quote-title">{{ confirmed() ? 'Negociación confirmada' : 'Cotización' }}</h1>
          @if (!confirmed()) {
            <p class="countdown" [class.expired]="expired()">
              @if (expired()) {
                Cotización vencida
              } @else {
                Vence en <strong>{{ remainingLabel() }}</strong>
              }
            </p>
          }
        </div>
        <p class="meta">Fecha valor: {{ q.valueDate }}. Estado: {{ q.status }}.
          @if (q.paymentReference) { Referencia de pago: <code>{{ q.paymentReference }}</code>. }
        </p>

        <div class="table-wrap" role="region" tabindex="0" aria-label="Desglose por factura (desplazable)">
          <table>
            <caption class="visually-hidden">Desglose por factura</caption>
            <thead>
              <tr>
                <th scope="col">Factura</th>
                <th scope="col">Valor</th>
                <th scope="col">Plazo (días)</th>
                <th scope="col">Tasa anual</th>
                <th scope="col">Descuento</th>
                <th scope="col">Comisión</th>
                <th scope="col">Neto</th>
              </tr>
            </thead>
            <tbody>
              @for (it of q.items; track it.invoiceId) {
                <tr>
                  <th scope="row">{{ it.invoiceId }}</th>
                  <td class="num">{{ it.amount | currency: 'USD' }}</td>
                  <td class="num">{{ it.termDays }}</td>
                  <td class="num">{{ it.annualRate | percent: '1.2-2' }}</td>
                  <td class="num">{{ it.discount | currency: 'USD' }}</td>
                  <td class="num">{{ it.commission | currency: 'USD' }}</td>
                  <td class="num">{{ it.net | currency: 'USD' }}</td>
                </tr>
              }
            </tbody>
            <tfoot>
              <tr>
                <th scope="row">Totales</th>
                <td class="num">{{ q.totals.amount | currency: 'USD' }}</td>
                <td></td>
                <td></td>
                <td class="num">{{ q.totals.discount | currency: 'USD' }}</td>
                <td class="num">{{ q.totals.commission | currency: 'USD' }}</td>
                <td class="num strong">{{ q.totals.net | currency: 'USD' }}</td>
              </tr>
            </tfoot>
          </table>
        </div>

        <div class="actions">
          @if (!confirmed()) {
            @if (expired() || mustResimulate()) {
              <p class="notice">La cotización ya no es válida. Simule de nuevo para obtener valores vigentes.</p>
              <button type="button" class="btn btn-primary" (click)="resimulate()">Simular de nuevo</button>
            } @else {
              <button type="button" class="btn btn-primary" (click)="confirm()" [disabled]="confirming()"
                      [attr.aria-busy]="confirming()">
                {{ confirming() ? 'Confirmando…' : 'Confirmar negociación' }}
              </button>
              <a routerLink="/invoices" class="btn btn-secondary">Volver a facturas</a>
            }
          } @else {
            <a routerLink="/invoices" class="btn btn-secondary" (click)="finish()">Volver a facturas</a>
          }
        </div>

        <div aria-live="polite" class="live">
          @if (confirmed()) {
            <p class="success">Negociación confirmada. El desembolso sigue en curso.</p>
          }
          @if (error(); as e) {
            <app-error-alert [error]="e" [retryLabel]="canRetry() ? 'Reintentar' : null" (retry)="confirm()" />
          }
        </div>
      </section>

      @if (credit(); as c) {
        <section class="card" aria-labelledby="quote-credit-title">
          <h2 id="quote-credit-title">Cupo</h2>
          <app-credit-panel [credit]="c" />
        </section>
      }
    } @else {
      <section class="card">
        <h1>Cotización</h1>
        <p>No hay una cotización en curso.</p>
        <a routerLink="/invoices" class="btn btn-secondary">Ir a facturas</a>
      </section>
    }
  `,
})
export class QuotePage implements OnInit {
  private readonly api = inject(ApiService);
  private readonly quotes = inject(QuoteStore);
  private readonly keys = inject(IdempotencyKeyStore);
  private readonly router = inject(Router);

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
  readonly mustResimulate = computed(() => RESIMULATE_CODES.has(this.error()?.code ?? ''));
  readonly canRetry = computed(() => {
    const code = this.error()?.code;
    return code === 'NETWORK_ERROR' || code === 'REQUEST_IN_PROGRESS' || code === 'INTERNAL_ERROR';
  });
  readonly remainingLabel = computed(() => {
    const total = Math.ceil(this.remainingMs() / 1000);
    const m = Math.floor(total / 60);
    const s = total % 60;
    return `${m}:${s.toString().padStart(2, '0')}`;
  });

  constructor() {
    const timer = setInterval(() => this.now.set(Date.now()), 1000);
    inject(DestroyRef).onDestroy(() => clearInterval(timer));
  }

  ngOnInit(): void {
    this.loadCredit();
  }

  confirm(): void {
    const s = this.stored();
    if (!s || this.confirming() || this.confirmed() || this.expired()) return;
    this.confirming.set(true);
    this.error.set(null);
    // La misma clave para este intento lógico en doble clic, recarga o reintento (RF-F4).
    this.api.confirm(s.quote.id, confirmIntent(s.quote.id)).subscribe({
      next: (n) => {
        this.quotes.update(n);
        this.stored.set(this.quotes.load());
        this.confirming.set(false);
        this.loadCredit();
      },
      error: (err: unknown) => {
        this.error.set(toDisplayError(err));
        this.confirming.set(false);
        if (err instanceof HttpErrorResponse && err.status !== 0) this.loadCredit();
      },
    });
  }

  resimulate(): void {
    this.finish();
    void this.router.navigate(['/invoices']);
  }

  /** Termina el intento lógico: la próxima cotización usará claves nuevas. */
  finish(): void {
    const s = this.stored();
    if (s) this.keys.clear(confirmIntent(s.quote.id));
    this.quotes.clear();
  }

  private loadCredit(): void {
    this.api.getCredit().subscribe({
      next: (c) => this.credit.set(c),
      error: () => undefined,
    });
  }
}
