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
    case 'ELIGIBLE':
      return 'ok';
    case 'NOT_ELIGIBLE':
      return 'warn';
    case 'DISBURSEMENT_FAILED':
    case 'BLOCKED':
    case 'PAST_DUE':
      return 'err';
    default:
      return 'muted';
  }
}
