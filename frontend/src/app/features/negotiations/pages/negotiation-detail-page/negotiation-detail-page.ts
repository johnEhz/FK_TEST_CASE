import { ChangeDetectionStrategy, Component, DestroyRef, OnInit, computed, effect, inject, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';

import { DisplayError, toDisplayError } from '../../../../core/api/api-error';
import { NegotiationDetail, NegotiationStatus } from '../../../../core/api/models';
import { AuthService } from '../../../../core/auth/auth.service';
import { IdempotencyKeyStore } from '../../../../core/services/idempotency-key.store';
import { ErrorAlert } from '../../../../shared/components/error-alert/error-alert';
import { NegotiationStatusPipe } from '../../../../shared/pipes/negotiation-status-pipe';
import { ActionConfirm } from '../../components/action-confirm/action-confirm';
import { NegotiationActions } from '../../components/negotiation-actions/negotiation-actions';
import { NegotiationSummary } from '../../components/negotiation-summary/negotiation-summary';
import { ItemsTable } from '../../components/items-table/items-table';
import { Timeline } from '../../components/timeline/timeline';
import { NegotiationsService } from '../../services/negotiations.service';
import { ACTION_TEXTS } from './action-texts';
import { actionIntent } from './action-intent';
import { FINAL_STATUSES } from './final-statuses';
import { NegotiationAction } from '../../components/negotiation-actions/negotiation-action';
import { POLL_INTERVAL_MS } from './poll-interval';
import { stopsPolling } from './polling-stops';

/**
 * Detalle de una negociación con su línea de tiempo (RF-F5), actualizado por sondeo, y las acciones
 * permitidas por estado y rol (cancelar, reintentar, cerrar). La visibilidad de botones es comodidad:
 * el backend decide. No calcula dinero: muestra los textos decimales del backend.
 */
@Component({
  selector: 'app-negotiation-detail-page',
  imports: [RouterLink, ErrorAlert, ItemsTable, Timeline, ActionConfirm, NegotiationActions, NegotiationSummary, NegotiationStatusPipe],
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

  /** El estado detiene el sondeo (no la pestaña oculta): la vista ofrece actualizar a mano. */
  readonly pollingStopped = computed(() => {
    const d = this.detail();
    return d !== null && stopsPolling(d.status);
  });

  private timer: ReturnType<typeof setTimeout> | null = null;
  private destroyed = false;
  /** Un sondeo quedó pendiente porque la pestaña está oculta; se retoma al volver a verla. */
  private resumeOnVisible = false;

  constructor() {
    // Al salir de la vista el sondeo se detiene.
    const onVisibility = (): void => {
      if (!document.hidden && this.resumeOnVisible && !this.destroyed) {
        this.resumeOnVisible = false;
        this.fetch();
      }
    };
    document.addEventListener('visibilitychange', onVisibility);
    inject(DestroyRef).onDestroy(() => {
      this.destroyed = true;
      this.stopPolling();
      document.removeEventListener('visibilitychange', onVisibility);
    });

    // Si el estado cambia con el diálogo abierto y la acción ya no aplica, se descarta (B-03).
    effect(() => {
      const action = this.pending();
      if (!action || this.busy()) return;
      if (!(action === 'cancel' ? this.canCancel() : this.canOperate())) this.pending.set(null);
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
    this.resumeOnVisible = false;
    if (this.destroyed || stopsPolling(status)) return;
    // Un solo sondeo en vuelo: el siguiente se programa cuando llega la respuesta.
    this.timer = setTimeout(() => {
      this.timer = null;
      // Con la pestaña oculta no se consulta; visibilitychange lo retoma.
      if (document.hidden) this.resumeOnVisible = true;
      else this.fetch();
    }, POLL_INTERVAL_MS);
  }

  private stopPolling(): void {
    if (this.timer !== null) clearTimeout(this.timer);
    this.timer = null;
  }
}
