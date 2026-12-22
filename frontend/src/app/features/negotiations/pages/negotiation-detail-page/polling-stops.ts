import { NegotiationStatus } from '../../../../core/api/models';
import { FINAL_STATUSES } from './final-statuses';

/**
 * El sondeo se detiene en los estados finales y en DISBURSEMENT_FAILED, que espera al operador.
 * Tras una acción (por ejemplo el reintento) la página recarga y el sondeo se retoma si el estado lo pide.
 */
export function stopsPolling(status: NegotiationStatus): boolean {
  return FINAL_STATUSES.has(status) || status === 'DISBURSEMENT_FAILED';
}
