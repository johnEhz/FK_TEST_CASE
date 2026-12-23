import { Pipe, PipeTransform } from '@angular/core';

const TITLES: Record<string, string> = {
  invoices: 'Facturas',
  quote: 'Cotización',
  credit: 'Cupo',
  negotiations: 'Negociaciones',
};

/** Texto de la miga de pan a partir de la URL. Solo da formato; no calcula nada. */
@Pipe({ name: 'routeTitle' })
export class RouteTitlePipe implements PipeTransform {
  transform(url: string | null | undefined): string {
    const all = (url ?? '').split(/[?#]/)[0].split('/').filter(Boolean);
    // El primer tramo (provider u operation) indica el rol, no la pantalla.
    const segments = all[0] === 'provider' || all[0] === 'operation' ? all.slice(1) : all;
    const base = TITLES[segments[0] ?? ''] ?? '';
    return segments.length > 1 && segments[0] === 'negotiations' ? `${base} / Detalle` : base;
  }
}