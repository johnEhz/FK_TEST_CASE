import { SelectTone } from '../components/select-field/select-field';

/** Color del punto por estado, el mismo que usa la insignia de las tablas. */
export function statusTone(status: string): SelectTone {
  switch (status) {
    case 'QUOTED':
      return 'warn';
    case 'CONFIRMED':
    case 'DISBURSING':
      return 'info';
    case 'DISBURSED':
    case 'AVAILABLE':
      return 'ok';
    case 'DISBURSEMENT_FAILED':
    case 'BLOCKED':
      return 'err';
    default:
      return 'muted';
  }
}
