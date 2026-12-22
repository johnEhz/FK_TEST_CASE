import { Pipe, PipeTransform } from '@angular/core';

/**
 * Plazo (termDays que da la API) a texto: "Vence en 45 días", "Vence hoy", "Venció hace 250 días".
 * Solo formatea; no calcula fechas. Sin plazo, devuelve cadena vacía.
 */
@Pipe({ name: 'term' })
export class TermPipe implements PipeTransform {
  transform(days: number | null | undefined): string {
    if (days === null || days === undefined || Number.isNaN(days)) return '';
    if (days === 0) return 'Vence hoy';
    const n = Math.abs(days);
    const unit = n === 1 ? 'día' : 'días';
    return days > 0 ? `Vence en ${n} ${unit}` : `Venció hace ${n} ${unit}`;
  }
}
