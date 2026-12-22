import { formatDate } from '@angular/common';
import { LOCALE_ID, Pipe, PipeTransform, inject } from '@angular/core';

/** Zona horaria del negocio (UTC-5). Los instantes del backend se muestran siempre en ella. */
const BUSINESS_OFFSET = '-0500';
const DATE_ONLY = /^\d{4}-\d{2}-\d{2}$/;

/**
 * Fechas para mostrar. Un instante ISO se muestra en hora de negocio ("2026-03-02 10:00:00"),
 * sin depender de la zona del navegador. Una fecha sin hora se devuelve tal cual.
 */
@Pipe({ name: 'businessDate' })
export class BusinessDatePipe implements PipeTransform {
  private readonly locale = inject(LOCALE_ID);

  transform(value: string | null | undefined, format = 'yyyy-MM-dd HH:mm:ss'): string {
    if (!value) return '';
    if (DATE_ONLY.test(value)) return value;
    if (Number.isNaN(Date.parse(value))) return value;
    return formatDate(value, format, this.locale, BUSINESS_OFFSET);
  }
}
