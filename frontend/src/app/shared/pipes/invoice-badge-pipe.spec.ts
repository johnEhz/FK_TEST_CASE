import { InvoiceDisplayStatus } from '../../core/api/models';
import { InvoiceBadgePipe, displayStatusLabel } from './invoice-badge-pipe';

describe('InvoiceBadgePipe', () => {
  const pipe = new InvoiceBadgePipe();

  it.each<[InvoiceDisplayStatus, string, string]>([
    ['NEGOTIATED', 'Negociada', 'muted'],
    ['RESERVED', 'Reservada', 'muted'],
    ['BLOCKED', 'Bloqueada', 'err'],
    ['PAST_DUE', 'Vencida', 'err'],
    ['ELIGIBLE', 'Elegible', 'ok'],
    ['NOT_ELIGIBLE', 'No elegible', 'warn'],
  ])('%s muestra %s', (displayStatus, label, tone) => {
    expect(pipe.transform({ displayStatus })).toEqual({ label, tone });
  });

  it('solo usa displayStatus: una negociada nunca sale como vencida', () => {
    const inv = { displayStatus: 'NEGOTIATED', status: 'NEGOTIATED', eligible: false, ineligibleReasons: [{ code: 'INVOICE_PAST_DUE' }] };
    expect(pipe.transform(inv as never).label).toBe('Negociada');
  });

  it('un valor desconocido se muestra tal cual', () => {
    expect(pipe.transform({ displayStatus: 'NUEVO' as never })).toEqual({ label: 'NUEVO', tone: 'muted' });
    expect(displayStatusLabel('ELIGIBLE')).toBe('Elegible');
  });
});
