import { CurrencyPipe, formatPercent } from '@angular/common';
import { Injectable, LOCALE_ID, inject } from '@angular/core';
import Swal from 'sweetalert2/dist/sweetalert2.esm.all.js';
import type { SweetAlertOptions } from 'sweetalert2';

import type { Observable, Subscription } from 'rxjs';

import { Negotiation, Role } from '../api/models';
import { DisplayError } from '../api/api-error';
import { Formatters, SummaryState, chosenRole, confirmationContent, plural, roleChoiceContent, simulationContent } from './dialog-content';

/** Clase del contenedor: en styles.css fija los colores de SweetAlert2 con las variables del tema. */
const SKIN = 'pp-swal';

/**
 * Ventanas y avisos de la aplicación. Único punto de acceso a SweetAlert2: las páginas no lo importan.
 * Todo el contenido es de solo lectura y sale del backend; el usuario no elige tasa ni pagador (ADR-024).
 */
@Injectable({ providedIn: 'root' })
export class DialogService {
  private readonly locale = inject(LOCALE_ID);
  private readonly currency = new CurrencyPipe(this.locale);

  private readonly formats: Formatters = {
    money: (v) => this.currency.transform(v, 'USD') ?? v,
    rate: (v) => (Number.isFinite(Number(v)) ? formatPercent(Number(v), this.locale, '1.2-2') : v),
  };

  /** Antes de simular. Devuelve true si la persona acepta. */
  async confirmSimulation(
    count: number,
    state$: Observable<SummaryState>,
    retry: () => void,
    run: () => Promise<void>,
  ): Promise<boolean> {
    let sub: Subscription | undefined;
    const r = await Swal.fire(
      this.base({
        title: `¿Simular ${plural(count, 'factura', 'facturas')}?`,
        html: simulationContent(count, { status: 'loading' }, this.formats),
        confirmButtonText: 'Simular',
        showCancelButton: true,
        cancelButtonText: 'Cancelar',
        focusCancel: false,
        // Mientras se genera la cotización la ventana no se cierra sola.
        allowOutsideClick: () => !Swal.isLoading(),
        allowEscapeKey: () => !Swal.isLoading(),
        didOpen: () => {
          // Las cifras salen del resumen de la selección actual; sin él, "Simular" queda deshabilitado.
          sub = state$.subscribe((s) => {
            if (Swal.isLoading()) return;
            Swal.getHtmlContainer()?.replaceChildren(simulationContent(count, s, this.formats, retry));
            const ok = Swal.getConfirmButton();
            if (ok) ok.disabled = s.status !== 'ready';
          });
        },
        willClose: () => sub?.unsubscribe(),
        // Swal muestra el spinner y deshabilita ambos botones hasta que la promesa termina.
        preConfirm: async () => {
          try {
            await run();
            return true;
          } catch (e) {
            const err = e as Partial<DisplayError>;
            Swal.showValidationMessage(`${err.message ?? 'No se pudo simular.'}${err.correlationId ? ` (Referencia: ${err.correlationId})` : ''}`);
            return false;
          }
        },
      }),
    );
    return r.isConfirmed;
  }

  /** Antes de confirmar: totales, tasa e impacto en el cupo, todo calculado por el backend. */
  async confirmNegotiation(quote: Negotiation): Promise<boolean> {
    const r = await Swal.fire(
      this.base({
        title: '¿Confirmar la negociación?',
        html: confirmationContent(quote, this.formats),
        confirmButtonText: 'Confirmar y reservar cupo',
        showCancelButton: true,
        cancelButtonText: 'Volver',
        focusCancel: true,
      }),
    );
    return r.isConfirmed;
  }

  /** Elección del rol al ingresar con varios roles. Devuelve el rol elegido o null si la persona cancela, cierra o pulsa Escape: sin sesión, se queda en el ingreso. */
  async chooseRole(roles: readonly Role[], active: Role): Promise<Role | null> {
    const r = await Swal.fire(
      this.base({
        title: '¿Con qué rol quiere entrar?',
        html: roleChoiceContent(roles, active),
        confirmButtonText: 'Continuar',
        showCancelButton: true,
        cancelButtonText: 'Cancelar',
        showCloseButton: true,
        allowEscapeKey: true,
        allowOutsideClick: false,
        preConfirm: () => chosenRole(Swal.getHtmlContainer()) ?? active,
      }),
    );
    return r.isConfirmed ? ((r.value as Role | undefined) ?? active) : null;
  }

  /** Aviso de éxito. */
  success(message: string): void {
    void this.toast('success', message, null);
  }

  /** Aviso de error con el mensaje del backend y su correlationId. */
  error(error: Pick<DisplayError, 'message' | 'correlationId'>): void {
    void this.toast('error', error.message, error.correlationId);
  }

  private toast(icon: 'success' | 'error', message: string, correlationId: string | null): Promise<unknown> {
    const box = document.createElement('div');
    box.append(Object.assign(document.createElement('span'), { textContent: message }));
    if (correlationId) {
      box.append(Object.assign(document.createElement('small'), { className: 'pp-toast-id', textContent: `Referencia: ${correlationId}` }));
    }
    return Swal.fire({
      toast: true,
      position: 'top-end',
      icon,
      html: box,
      showConfirmButton: false,
      showCloseButton: true,
      closeButtonHtml: '&times;',
      timer: icon === 'error' ? 10000 : 5000,
      timerProgressBar: true,
      customClass: { container: SKIN },
      didOpen: (t) => {
        t.addEventListener('mouseenter', Swal.stopTimer);
        t.addEventListener('mouseleave', Swal.resumeTimer);
      },
    });
  }

  private base(options: SweetAlertOptions): SweetAlertOptions {
    return {
      reverseButtons: true,
      buttonsStyling: true,
      returnFocus: true,
      ...options,
      customClass: { container: SKIN, ...(options.customClass as object | undefined) },
    };
  }
}
