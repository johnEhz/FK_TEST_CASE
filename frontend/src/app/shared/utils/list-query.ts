import { ParamMap } from '@angular/router';

/** Entero de un query param dentro de [min, max]; si falta o es inválido, `fallback`. */
export function intParam(map: ParamMap, name: string, fallback: number, min: number, max: number): number {
  const raw = map.get(name);
  if (raw === null || !/^\d+$/.test(raw)) return fallback;
  const n = Number(raw);
  return n >= min && n <= max ? n : fallback;
}

/** Valor de un query param solo si está en la lista permitida; si no, null. */
export function enumParam<T extends string>(map: ParamMap, name: string, allowed: readonly T[]): T | null {
  const raw = map.get(name);
  return raw !== null && (allowed as readonly string[]).includes(raw) ? (raw as T) : null;
}

/** Parámetros de ruta de una lista: omite lo que está por defecto, para URLs limpias. */
export function listQuery(state: { status: string | null; page: number; pageSize: number; eligibleOnly?: boolean }, defaultSize: number) {
  return {
    status: state.status || null,
    eligible: state.eligibleOnly ? 'true' : null,
    page: state.page > 1 ? state.page : null,
    pageSize: state.pageSize !== defaultSize ? state.pageSize : null,
  };
}
