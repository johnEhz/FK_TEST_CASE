import { ChangeDetectionStrategy, Component, DestroyRef, OnInit, computed, inject, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';

import { DisplayError, toDisplayError } from '../../../../core/api/api-error';
import { NegotiationDetail, NegotiationStatus } from '../../../../core/api/models';
import { AuthService } from '../../../../core/auth/auth.service';
import { IdempotencyKeyStore } from '../../../../core/services/idempotency-key.store';
import { ErrorAlert } from '../../../../shared/components/error-alert/error-alert';
import { NegotiationStatusPipe } from '../../../../shared/pipes/negotiation-status-pipe';
import { ActionConfirm } from '../../components/action-confirm/action-confirm';
import { ItemsTable } from '../../components/items-table/items-table';
import { Timeline } from '../../components/timeline/timeline';
import { NegotiationsService } from '../../services/negotiations.service';

/** Intervalo del sondeo del detalle. */
export const POLL_INTERVAL_MS = 5000;

/** Estados finales: ya no cambian, el sondeo se detiene. */
export const FINAL_STATUSES: ReadonlySet<NegotiationStatus> = new Set(['CANCELLED', 'EXPIRED', 'DISBURSED', 'CLOSED']);

export type NegotiationAction = 'cancel' | 'retry' | 'close';

export const ACTION_TEXTS: Record<NegotiationAction, { title: string; detail: string; confirm: string; success: string }> = {
  cancel: {
    title: '¿Cancelar la negociación?',
    detail: 'Se libera el cupo y las facturas. Esta acción no se puede deshacer.',
    confirm: 'Sí, cancelar',
    success: 'Negociación cancelada.',
  },
  retry: {
    title: '¿Reintentar el desembolso?',
    detail: 'Se inicia un nuevo ciclo de intentos. Antes de pagar se consulta la referencia en tesorería.',
    confirm: 'Sí, reintentar',
    success: 'Reintento iniciado. El desembolso sigue en curso.',
  },
  close: {
    title: '¿Cerrar la negociación?',
    detail: 'Se libera el cupo y las facturas. Si el pago ya se aplicó o tesorería no responde, el backend rechaza el cierre.',
    confirm: 'Sí, cerrar',
    success: 'Negociación cerrada.',
  },
};

/** Intento lógico de una acción. El reintento del operador lleva el ciclo: cada ciclo es un intento nuevo. */
export function actionIntent(action: NegotiationAction, n: Pick<NegotiationDetail, 'id' | 'disbursementCycle'>): string {
  return action === 'retry' ? `retry:${n.id}:${n.disbursementCycle}` : `${action}:${n.id}`;
}

/**
 * Detalle de una negociación con su línea de tiempo (RF-F5), actualizado por sondeo, y las acciones
 * permitidas por estado y rol (cancelar, reintentar, cerrar). La visibilidad de botones es comodidad:
 * el backend decide. No calcula dinero: muestra los textos decimales del backend.
 */
@Component({
  selector: 'app-negotiation-detail-page',
  imports: [RouterLink, ErrorAlert, ItemsTable, Timeline, ActionConfirm, NegotiationStatusPipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './negotiation-detail-page.html',
  styleUrl: './negotiation-detail-page.css',
})
export class NegotiationDetailPage implements OnInit {
  /** Parámetro de ruta `:id` (withComponentInputBinding). */
  readonly id = input.required<string>();

  private readonly negotiations = inject(NegotiationsService);
  private readonly auth = inject(AuthService);
  private readonly keys = inject(IdempotencyKeyStore);

  protected readonly pollSeconds = POLL_INTERVAL_MS / 1000;
  protected readonly texts = ACTION_TEXTS;

  readonly detail = signal<NegotiationDetail | null>(null);
  readonly loading = signal(false);
  readonly loadError = signal<DisplayError | null>(null);
  readonly pending = signal<NegotiationAction | null>(null);
  readonly busy = signal(false);
  readonly actionError = signal<DisplayError | null>(null);
  readonly done = signal<string | null>(null);

  readonly isFinal = computed(() => {
    const d = this.detail();
    return d !== null && FINAL_STATUSES.has(d.status);
  });
  readonly canCancel = computed(() => this.auth.role() === 'SUPPLIER' && this.detail()?.status === 'CONFIRMED');
  readonly canOperate = computed(() => this.auth.role() === 'OPERATOR' && this.detail()?.status === 'DISBURSEMENT_FAILED');

  private timer: ReturnType<typeof setTimeout> | null = null;
  private destroyed = false;

  constructor() {
    // Al salir de la vista el sondeo se detiene.
    inject(DestroyRef).onDestroy(() => {
      this.destroyed = true;
      this.stopPolling();
    });
  }

  ngOnInit(): void {
    this.reload();
  }

  reload(): void {
    this.stopPolling();
    this.loading.set(true);
    this.fetch();
  }

  ask(action: NegotiationAction): void {
    if (this.busy()) return;
    this.actionError.set(null);
    this.done.set(null);
    this.pending.set(action);
  }

  dismiss(): void {
    if (!this.busy()) this.pending.set(null);
  }

  /** Ejecuta la acción confirmada, una sola vez por intento; la misma Idempotency-Key sirve al reintento. */
  run(): void {
    const action = this.pending();
    const d = this.detail();
    if (!action || !d || this.busy()) return;
    this.busy.set(true);
    this.actionError.set(null);
    const intent = actionIntent(action, d);
    this.negotiations[action](d.id, intent).subscribe({
      next: () => {
        this.keys.clear(intent);
        this.busy.set(false);
        this.pending.set(null);
        this.done.set(ACTION_TEXTS[action].success);
        this.reload();
      },
      error: (err: unknown) => {
        const e = toDisplayError(err);
        // Una respuesta definitiva cierra el intento; un fallo de red o "en proceso" conserva la clave.
        if (e.code !== 'NETWORK_ERROR' && e.code !== 'REQUEST_IN_PROGRESS') this.keys.clear(intent);
        this.actionError.set(e);
        this.busy.set(false);
        // Otro cambio pudo adelantarse (por ejemplo un estado distinto): se refresca el detalle.
        if (e.code !== 'NETWORK_ERROR') this.reload();
      },
    });
  }

  private fetch(): void {
    this.negotiations.get(this.id()).subscribe({
      next: (d) => {
        this.detail.set(d);
        this.loadError.set(null);
        this.loading.set(false);
        this.schedule(d.status);
      },
      error: (err: unknown) => {
        // Un error detiene el sondeo; "Reintentar" lo retoma.
        this.loadError.set(toDisplayError(err));
        this.loading.set(false);
      },
    });
  }

  private schedule(status: NegotiationStatus): void {
    this.stopPolling();
    if (this.destroyed || FINAL_STATUSES.has(status)) return;
    // Un solo sondeo en vuelo: el siguiente se programa cuando llega la respuesta.
    this.timer = setTimeout(() => this.fetch(), POLL_INTERVAL_MS);
  }

  private stopPolling(): void {
    if (this.timer !== null) clearTimeout(this.timer);
    this.timer = null;
  }
}
