import { Pipe, PipeTransform } from '@angular/core';

import { Invoice, InvoiceDisplayStatus } from '../../core/api/models';

export type BadgeTone = 'ok' | 'warn' | 'err' | 'muted';

export interface InvoiceBadge {
  label: string;
  tone: BadgeTone;
}

const BADGES: Record<InvoiceDisplayStatus, InvoiceBadge> = {
  NEGOTIATED: { label: 'Negociada', tone: 'muted' },
  RESERVED: { label: 'Reservada', tone: 'muted' },
  BLOCKED: { label: 'Bloqueada', tone: 'err' },
  PAST_DUE: { label: 'Vencida', tone: 'err' },
  ELIGIBLE: { label: 'Elegible', tone: 'ok' },
  NOT_ELIGIBLE: { label: 'No elegible', tone: 'warn' },
};

/** Texto de cada `displayStatus` (ADR-024), para la insignia y el filtro. */
export function displayStatusLabel(status: InvoiceDisplayStatus): string {
  return BADGES[status]?.label ?? status;
}

/**
 * Insignia principal de una factura. Solo traduce `displayStatus`, que calcula el backend:
 * no combina estado, vencimiento ni elegibilidad (una factura negociada nunca sale como vencida).
 */
@Pipe({ name: 'invoiceBadge' })
export class InvoiceBadgePipe implements PipeTransform {
  transform(inv: Pick<Invoice, 'displayStatus'>): InvoiceBadge {
    return BADGES[inv.displayStatus] ?? { label: String(inv.displayStatus), tone: 'muted' };
  }
}
