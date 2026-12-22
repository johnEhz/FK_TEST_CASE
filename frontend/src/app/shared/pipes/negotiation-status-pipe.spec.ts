import { NegotiationStatusPipe } from './negotiation-status-pipe';

describe('NegotiationStatusPipe', () => {
  const pipe = new NegotiationStatusPipe();

  it('transform_EstadoConocido_DevuelveTextoEnEspanol', () => {
    expect(pipe.transform('DISBURSEMENT_FAILED')).toBe('Desembolso fallido');
    expect(pipe.transform('CONFIRMED')).toBe('Confirmada');
  });

  it('transform_EstadoDesconocidoOVacio_NoFalla', () => {
    expect(pipe.transform('OTRO')).toBe('OTRO');
    expect(pipe.transform(null)).toBe('');
    expect(pipe.transform(null, '—')).toBe('—');
  });
});
