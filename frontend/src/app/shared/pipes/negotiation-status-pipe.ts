import { Pipe, PipeTransform } from '@angular/core';

import { NegotiationStatus } from '../../core/api/models';

const LABELS: Record<NegotiationStatus, string> = {
  QUOTED: 'Cotizada',
  CONFIRMED: 'Confirmada',
  CANCELLED: 'Cancelada',
  EXPIRED: 'Vencida',
  DISBURSING: 'Desembolsando',
  DISBURSED: 'Desembolsada',
  DISBURSEMENT_FAILED: 'Desembolso fallido',
  CLOSED: 'Cerrada',
};

/** Estado de la negociación a texto en español. Un estado desconocido se muestra tal cual. */
@Pipe({ name: 'negotiationStatus' })
export class NegotiationStatusPipe implements PipeTransform {
  transform(value: NegotiationStatus | string | null | undefined, fallback = ''): string {
    if (!value) return fallback;
    return LABELS[value as NegotiationStatus] ?? value;
  }
}
