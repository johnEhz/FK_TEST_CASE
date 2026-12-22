import { CurrencyPipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, OnInit, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { forkJoin } from 'rxjs';

import { IdempotencyKeyStore } from '../../core/http/idempotency-key.store';
import { QuoteStore } from '../../core/negotiation/quote.store';

import { DisplayError, toDisplayError } from '../../core/api/api-error';
import { ApiService } from '../../core/api/api.service';
import { CreditView, InvoiceList, InvoiceStatus } from '../../core/api/models';
import { CreditPanel } from '../../shared/credit-panel';
import { ErrorAlert } from '../../shared/error-alert';

/** Máximo de facturas por negociación (RN-09). El backend vuelve a validarlo. */
export const MAX_SELECTION = 50;

const STATUS_LABELS: Record<InvoiceStatus, string> = {
  AVAILABLE: 'Disponible',
  RESERVED: 'Reservada',
  NEGOTIATED: 'Negociada',
  BLOCKED: 'Bloqueada',
};

/**
 * Facturas del proveedor con elegibilidad del backend (RF-F2) y cupo visible (RF-F6).
 * Solo las elegibles se pueden seleccionar; las demás muestran el motivo tal como llega.
 */
@Component({
  selector: 'app-invoices-page',
  imports: [CurrencyPipe, CreditPanel, ErrorAlert],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="row-between page-head">
      <h1>Facturas</h1>
      <button type="button" class="btn btn-secondary" (click)="load()" [disabled]="loading()">Actualizar</button>
    </div>
    <!-- Solo una línea de estado y los errores se anuncian; las tablas quedan fuera (B-05). -->
    <div aria-live="polite" class="live">
      @if (loading()) {
        <p>Cargando facturas…</p>
      } @else if (error(); as e) {
        <app-error-alert [error]="e" retryLabel="Reintentar" (retry)="load()" />
      } @else if (invoices(); as list) {
        <p class="meta">{{ list.items.length }} facturas cargadas. Seleccionadas: {{ selectedCount() }} de {{ max }} como máximo.</p>
      }
      @if (limitReached()) {
        <p class="notice">Alcanzó el máximo de {{ max }} facturas por negociación.</p>
      }
    </div>

    <section class="card" aria-labelledby="credit-title">
      <h2 id="credit-title">Cupo</h2>
      @if (credit(); as c) {
        <app-credit-panel [credit]="c" />
      } @else if (!loading() && !error()) {
        <p>No hay datos de cupo.</p>
      }
    </section>

    <section class="card" aria-labelledby="inv-title" [attr.aria-busy]="loading()">
      <h2 id="inv-title">Sus facturas</h2>
      <div>
        @if (invoices(); as list) {
          @if (list.items.length === 0) {
            <p>No tiene facturas.</p>
          } @else {
            <p class="meta">Fecha valor: {{ list.valueDate }}.</p>
            <p class="meta">Fecha valor: {{ list.valueDate }}. Seleccionadas: {{ selectedCount() }} de {{ max }} como máximo.</p>
            @if (limitReached()) {
              <p class="notice">Alcanzó el máximo de {{ max }} facturas por negociación.</p>
            }
            <div class="table-wrap" role="region" tabindex="0" aria-label="Facturas (desplazable)">
              <table>
                <caption class="visually-hidden">Facturas del proveedor</caption>
                <thead>
                  <tr>
                    <th scope="col"><span class="visually-hidden">Seleccionar</span></th>
                    <th scope="col">Factura</th>
                    <th scope="col">Valor</th>
                    <th scope="col">Vencimiento</th>
                    <th scope="col">Plazo (días)</th>
                    <th scope="col">Estado</th>
                    <th scope="col">Elegibilidad</th>
                  </tr>
                </thead>
                <tbody>
                  @for (inv of list.items; track inv.id) {
                    <tr [class.row-disabled]="!inv.eligible" [class.row-selected]="isSelected(inv.id)">
                      <td>
                        <input type="checkbox" [id]="'sel-' + inv.id"
                               [checked]="isSelected(inv.id)"
                               [disabled]="!inv.eligible || (limitReached() && !isSelected(inv.id))"
                               [attr.aria-describedby]="inv.eligible ? null : 'why-' + inv.id"
                               (change)="toggle(inv.id)" />
                        <label class="visually-hidden" [for]="'sel-' + inv.id">Seleccionar {{ inv.id }}</label>
                      </td>
                      <th scope="row">{{ inv.id }}</th>
                      <td class="num">{{ inv.amount | currency: 'USD' }}</td>
                      <td>{{ inv.dueDate }}</td>
                      <td class="num">{{ inv.termDays ?? '-' }}</td>
                      <td>{{ statusLabel(inv.status) }}</td>
                      <td>
                        @if (inv.eligible) {
                          <span class="badge badge-ok">Elegible</span>
                        } @else {
                          <ul class="reasons" [id]="'why-' + inv.id">
                            @for (r of inv.ineligibleReasons; track r.code) {
                              <li>{{ r.message }}</li>
                            }
                          </ul>
                        }
                      </td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
            <div class="actions">
              <button type="button" class="btn btn-primary" (click)="simulate()"
                      [disabled]="simulating() || selectedCount() === 0" [attr.aria-busy]="simulating()">
                {{ simulating() ? 'Simulando…' : 'Simular' }}
              </button>
            </div>
          }
        }
      </div>
      <div aria-live="polite" class="live">
        @if (simError(); as e) {
          <app-error-alert [error]="e" />
        }
      </div>
    </section>
  `,
})
export class InvoicesPage implements OnInit {
  private readonly api = inject(ApiService);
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

  ngOnInit(): void {
    this.load();
  }

  load(): void {
    this.loading.set(true);
    this.error.set(null);
    forkJoin({ invoices: this.api.listInvoices(), credit: this.api.getCredit() }).subscribe({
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

  statusLabel(s: InvoiceStatus): string {
    return STATUS_LABELS[s] ?? s;
  }

  /** Envía solo los ids elegidos (RN-19). El backend calcula y valida todo (RF-F3). */
  simulate(): void {
    if (this.simulating() || this.selectedCount() === 0) return;
    const ids = [...this.selected()].sort();
    // Mismo lote tras una falla de red: misma clave. Con respuesta del servidor, el intento termina.
    const intent = 'simulate:' + ids.join(',');
    this.simulating.set(true);
    this.simError.set(null);
    this.api.simulate(ids, intent).subscribe({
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
