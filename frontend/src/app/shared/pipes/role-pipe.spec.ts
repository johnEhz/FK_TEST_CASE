import { RolePipe } from './role-pipe';

describe('RolePipe', () => {
  const pipe = new RolePipe();

  it('transform_RolConocido_DevuelveTextoEnEspanol', () => {
    expect(pipe.transform('SUPPLIER')).toBe('Proveedor');
    expect(pipe.transform('OPERATOR')).toBe('Operador');
  });

  it('transform_VacioODesconocido_DevuelveFallbackOValor', () => {
    expect(pipe.transform(null, '-')).toBe('-');
    expect(pipe.transform('X')).toBe('X');
  });
});
