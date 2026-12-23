import { RouteTitlePipe } from './route-title-pipe';

describe('RouteTitlePipe', () => {
  const pipe = new RouteTitlePipe();

  it('transform_RutaConocida_DevuelveTitulo', () => {
    expect(pipe.transform('/provider/invoices?x=1')).toBe('Facturas');
    expect(pipe.transform('/operation/credit')).toBe('Cupo');
  });

  it('transform_DetalleDeNegociacion_AgregaDetalle', () => {
    expect(pipe.transform('/provider/negotiations/abc')).toBe('Negociaciones / Detalle');
  });

  it('transform_RutaDesconocida_DevuelveVacio', () => {
    expect(pipe.transform('/login')).toBe('');
    expect(pipe.transform(null)).toBe('');
  });
});