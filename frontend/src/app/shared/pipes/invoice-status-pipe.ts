import { Pipe, PipeTransform } from '@angular/core';

import { InvoiceStatus } from '../../core/api/models';

const LABELS: Record<InvoiceStatus, string> = {
  AVAILABLE: 'Disponible',
  RESERVED: 'Reservada',
  NEGOTIATED: 'Negociada',
  BLOCKED: 'Bloqueada',
};

/** Estado de la factura a texto en español. Un estado desconocido se muestra tal cual. */
@Pipe({ name: 'invoiceStatus' })
export class InvoiceStatusPipe implements PipeTransform {
  transform(value: InvoiceStatus | string | null | undefined): string {
    if (!value) return '';
    return LABELS[value as InvoiceStatus] ?? value;
  }
}
