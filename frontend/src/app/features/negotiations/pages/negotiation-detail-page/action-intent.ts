import { NegotiationDetail } from '../../../../core/api/models';
import { NegotiationAction } from '../../components/negotiation-actions/negotiation-action';

/** Intento lógico de una acción. El reintento del operador lleva el ciclo: cada ciclo es un intento nuevo. */
export function actionIntent(action: NegotiationAction, n: Pick<NegotiationDetail, 'id' | 'disbursementCycle'>): string {
  return action === 'retry' ? `retry:${n.id}:${n.disbursementCycle}` : `${action}:${n.id}`;
}
