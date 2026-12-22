import { InvoiceBadgePipe } from './invoice-badge-pipe';

describe('InvoiceBadgePipe', () => {
  const pipe = new InvoiceBadgePipe();
  const code = (c: string) => [{ code: c, message: 'm' }] as never;

  it('transform_Elegible_VerdeElegible', () => {
    expect(pipe.transform({ eligible: true, status: 'AVAILABLE', ineligibleReasons: [] })).toEqual({ label: 'Elegible', tone: 'ok' });
  });

  it('transform_NoElegibleConMotivoDeVencida_Vencida', () => {
    expect(pipe.transform({ eligible: false, status: 'AVAILABLE', ineligibleReasons: code('INVOICE_PAST_DUE') }).label).toBe('Vencida');
  });

  it('transform_NegociadaYBloqueada_SuPropioTexto', () => {
    expect(pipe.transform({ eligible: false, status: 'NEGOTIATED', ineligibleReasons: code('INVOICE_NOT_AVAILABLE') }).label).toBe('Negociada');
    expect(pipe.transform({ eligible: false, status: 'BLOCKED', ineligibleReasons: code('INVOICE_NOT_AVAILABLE') }).label).toBe('Bloqueada');
  });

  it('transform_OtroMotivo_NoElegibleAmbar', () => {
    expect(pipe.transform({ eligible: false, status: 'AVAILABLE', ineligibleReasons: code('TERM_TOO_SHORT') })).toEqual({ label: 'No elegible', tone: 'warn' });
  });
});
