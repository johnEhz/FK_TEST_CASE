import { NegotiationStatus } from '../../../../core/api/models';

/** Estados finales: ya no cambian, el sondeo se detiene. */
export const FINAL_STATUSES: ReadonlySet<NegotiationStatus> = new Set(['CANCELLED', 'EXPIRED', 'DISBURSED', 'CLOSED']);
