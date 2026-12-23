import { CreditImpact, CreditProjection } from './models';

/** El backend dice que el cupo no alcanza (ADR-028). Solo compara; no calcula. */
export function hasShortfall(ci: Pick<CreditImpact, 'sufficient' | 'shortfall'>): boolean {
  return !ci.sufficient || Number(ci.shortfall) > 0;
}

/** Cupo que limita: el del proveedor si su faltante es el que informa el backend; si no, el del pagador. */
export function limitingProjection(ci: CreditImpact): CreditProjection {
  return ci.supplier && ci.supplier.shortfall === ci.shortfall && ci.payer.shortfall !== ci.shortfall ? ci.supplier : ci.payer;
}
