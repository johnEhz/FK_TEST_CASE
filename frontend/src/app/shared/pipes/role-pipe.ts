import { Pipe, PipeTransform } from '@angular/core';

import { Role } from '../../core/api/models';

const LABELS: Record<Role, string> = {
  SUPPLIER: 'Proveedor',
  OPERATOR: 'Operador',
};

/** Rol del token a texto en español. Un rol desconocido se muestra tal cual. */
@Pipe({ name: 'role' })
export class RolePipe implements PipeTransform {
  transform(value: Role | string | null | undefined, fallback = ''): string {
    if (!value) return fallback;
    return LABELS[value as Role] ?? value;
  }
}
