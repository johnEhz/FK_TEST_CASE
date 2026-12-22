import { Pipe, PipeTransform } from '@angular/core';

import { Invoice } from '../../core/api/models';

export type BadgeTone = 'ok' | 'warn' | 'err' | 'muted';

export interface InvoiceBadge {
  label: string;
  tone: BadgeTone;
}

/**
 * Insignia principal de una factura: si se puede adelantar. Sale de lo que dice la API
 * (`eligible`, motivos y estado); no calcula elegibilidad.
 */
@Pipe({ name: 'invoiceBadge' })
export class InvoiceBadgePipe implements PipeTransform {
  transform(inv: Pick<Invoice, 'eligible' | 'status' | 'ineligibleReasons'>): InvoiceBadge {
    if (inv.eligible) return { label: 'Elegible', tone: 'ok' };
    if (inv.ineligibleReasons?.some((r) => r.code === 'INVOICE_PAST_DUE')) return { label: 'Vencida', tone: 'err' };
    if (inv.status === 'NEGOTIATED') return { label: 'Negociada', tone: 'muted' };
    if (inv.status === 'BLOCKED') return { label: 'Bloqueada', tone: 'err' };
    return { label: 'No elegible', tone: 'warn' };
  }
}
