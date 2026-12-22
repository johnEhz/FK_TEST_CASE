import { RouteTitlePipe } from './route-title-pipe';

describe('RouteTitlePipe', () => {
  const pipe = new RouteTitlePipe();

  it('transform_RutaConocida_DevuelveTitulo', () => {
    expect(pipe.transform('/invoices?x=1')).toBe('Facturas');
    expect(pipe.transform('/credit')).toBe('Cupo');
  });

  it('transform_DetalleDeNegociacion_AgregaDetalle', () => {
    expect(pipe.transform('/negotiations/abc')).toBe('Negociaciones / Detalle');
  });

  it('transform_RutaDesconocida_DevuelveVacio', () => {
    expect(pipe.transform('/login')).toBe('');
    expect(pipe.transform(null)).toBe('');
  });
});