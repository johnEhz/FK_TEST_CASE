import { NegotiationAction } from '../../components/negotiation-actions/negotiation-action';

export const ACTION_TEXTS: Record<NegotiationAction, { title: string; detail: string; confirm: string; success: string }> = {
  cancel: {
    title: '¿Cancelar la negociación?',
    detail: 'Se libera el cupo y las facturas. Esta acción no se puede deshacer.',
    confirm: 'Sí, cancelar',
    success: 'Negociación cancelada.',
  },
  retry: {
    title: '¿Reintentar el desembolso?',
    detail: 'Se inicia un nuevo ciclo de intentos. Antes de pagar se consulta la referencia en tesorería.',
    confirm: 'Sí, reintentar',
    success: 'Reintento iniciado. El desembolso sigue en curso.',
  },
  close: {
    title: '¿Cerrar la negociación?',
    detail: 'Se libera el cupo y las facturas. Si el pago ya se aplicó o tesorería no responde, el backend rechaza el cierre.',
    confirm: 'Sí, cerrar',
    success: 'Negociación cerrada.',
  },
};
