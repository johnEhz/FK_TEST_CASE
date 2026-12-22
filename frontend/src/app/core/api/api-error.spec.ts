import { HttpErrorResponse } from '@angular/common/http';

import { isDefinitiveRejection } from './api-error';

const http = (status: number, code?: string) =>
  new HttpErrorResponse({ status, error: code ? { code, message: 'm', correlationId: 'c' } : null });

describe('isDefinitiveRejection', () => {
  it('Rechazo4xxDeNegocio_CierraElIntento', () => {
    expect(isDefinitiveRejection(http(409, 'INSUFFICIENT_CREDIT'))).toBe(true);
    expect(isDefinitiveRejection(http(409, 'QUOTE_EXPIRED'))).toBe(true);
    expect(isDefinitiveRejection(http(422, 'INVOICES_NOT_ELIGIBLE'))).toBe(true);
    expect(isDefinitiveRejection(http(404, 'NOT_FOUND'))).toBe(true);
  });

  it('RedTimeout5xxEnProcesoYLimite_ConservanLaClave', () => {
    expect(isDefinitiveRejection(http(0))).toBe(false);
    expect(isDefinitiveRejection(http(500, 'INTERNAL_ERROR'))).toBe(false);
    expect(isDefinitiveRejection(http(503))).toBe(false);
    expect(isDefinitiveRejection(http(409, 'REQUEST_IN_PROGRESS'))).toBe(false);
    expect(isDefinitiveRejection(http(429, 'RATE_LIMITED'))).toBe(false);
    expect(isDefinitiveRejection(new Error('x'))).toBe(false);
  });
});
