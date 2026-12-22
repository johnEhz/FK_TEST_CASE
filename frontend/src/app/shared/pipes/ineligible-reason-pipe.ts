import { Pipe, PipeTransform } from '@angular/core';

import { InvoiceReason, InvoiceReasonCode } from '../../core/api/models';

const LABELS: Record<InvoiceReasonCode, string> = {
  NOT_FOUND: 'La factura no existe.',
  INVOICE_NOT_AVAILABLE: 'La factura no está disponible.',
  IN_ACTIVE_NEGOTIATION: 'La factura está en otra negociación activa.',
  TERM_TOO_SHORT: 'El plazo es menor a 10 días.',
  TERM_TOO_LONG: 'El plazo es mayor a 120 días.',
  AMOUNT_BELOW_MINIMUM: 'El valor es menor a 100,00.',
  INVOICE_PAST_DUE: 'La factura ya venció.',
  DUPLICATE_IN_BATCH: 'La factura está repetida en la selección.',
};

/**
 * Motivo de no elegibilidad a texto en español según el código del backend.
 * Con un código que no conoce, muestra el mensaje que envió el backend.
 */
@Pipe({ name: 'ineligibleReason' })
export class IneligibleReasonPipe implements PipeTransform {
  transform(reason: InvoiceReason | null | undefined): string {
    if (!reason) return '';
    return LABELS[reason.code] ?? reason.message;
  }
}
