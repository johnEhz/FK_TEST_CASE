import { InvoiceStatusPipe } from './invoice-status-pipe';

describe('InvoiceStatusPipe', () => {
  const pipe = new InvoiceStatusPipe();

  it('transform_EstadoConocido_DevuelveTextoEnEspanol', () => {
    expect(pipe.transform('AVAILABLE')).toBe('Disponible');
    expect(pipe.transform('NEGOTIATED')).toBe('Negociada');
  });

  it('transform_EstadoDesconocidoOVacio_NoFalla', () => {
    expect(pipe.transform('X')).toBe('X');
    expect(pipe.transform(undefined)).toBe('');
  });
});
