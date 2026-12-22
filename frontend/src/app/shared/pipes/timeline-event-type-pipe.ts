import { Pipe, PipeTransform } from '@angular/core';

import { TimelineEventType } from '../../core/api/models';

const LABELS: Record<TimelineEventType, string> = {
  STATE_CHANGE: 'Cambio de estado',
  CREDIT_MOVEMENT: 'Movimiento de cupo',
  PAYMENT_ATTEMPT: 'Intento de pago',
  TREASURY_QUERY: 'Consulta a tesorería',
  AMBIGUITY_DETECTED: 'Resultado de pago desconocido',
  AMBIGUITY_RESOLVED: 'Resultado de pago aclarado',
  RESUMED_AFTER_RESTART: 'Retomado tras reinicio',
};

/** Tipo de evento de la línea de tiempo a texto en español. Un tipo desconocido se muestra tal cual. */
@Pipe({ name: 'timelineEventType' })
export class TimelineEventTypePipe implements PipeTransform {
  transform(value: TimelineEventType | string | null | undefined): string {
    if (!value) return '';
    return LABELS[value as TimelineEventType] ?? value;
  }
}
