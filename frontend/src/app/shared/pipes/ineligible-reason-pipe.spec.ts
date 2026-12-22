import { InvoiceReason } from '../../core/api/models';
import { IneligibleReasonPipe } from './ineligible-reason-pipe';

describe('IneligibleReasonPipe', () => {
  const pipe = new IneligibleReasonPipe();

  it('transform_CodigoConocido_DevuelveTextoEnEspanol', () => {
    expect(pipe.transform({ code: 'TERM_TOO_SHORT', message: 'x' })).toBe('El plazo es menor a 10 días.');
  });

  it('transform_FacturaVencida_DiceQueYaVencio', () => {
    expect(pipe.transform({ code: 'INVOICE_PAST_DUE', message: 'x' })).toBe('La factura ya venció.');
  });

  it('transform_CodigoDesconocido_UsaElMensajeDelBackend', () => {
    const reason = { code: 'NUEVO', message: 'Motivo nuevo del backend.' } as unknown as InvoiceReason;
    expect(pipe.transform(reason)).toBe('Motivo nuevo del backend.');
    expect(pipe.transform(null)).toBe('');
  });
});
